using System.Globalization;
using Injectio.Attributes;
using MementoMori.Common.Localization;
using Microsoft.Extensions.DependencyInjection;
using Quartz;

namespace MementoMori.Maui.Services;

/// <summary>
/// Process-wide MAUI startup coordinator: coalesces startup into a single in-flight run,
/// broadcasts live stage/log snapshots to the active MainPage across Activity recreations,
/// and manages Quartz scheduler lifecycle explicitly (MAUI does not host IHostedService).
/// </summary>
[RegisterSingleton]
public sealed class AppStartupService
{
    private const int MaxStartupLogs = 40;

    private readonly AccountManager _accountManager;
    private readonly ISchedulerFactory _schedulerFactory;
    private readonly IServiceProvider _serviceProvider;
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _schedulerGate = new(1, 1);
    private readonly List<string> _logs = new();

    private MementoNetworkManager? _networkManager;
    private IScheduler? _scheduler;
    private Task? _inFlightTask;
    private volatile bool _isInitialized;
    private volatile bool _shutdownRequested;
    private volatile CultureInfo _startupCulture = AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
    private string _lastStatus = string.Empty;
    private string? _lastDetail;
    private double? _lastProgress;

    public AppStartupService(
        AccountManager accountManager,
        ISchedulerFactory schedulerFactory,
        IServiceProvider serviceProvider)
    {
        _accountManager = accountManager;
        _schedulerFactory = schedulerFactory;
        _serviceProvider = serviceProvider;
    }

    public readonly record struct StartupSnapshot(
        CultureInfo Culture,
        string Status,
        string? Detail,
        double? Progress,
        IReadOnlyList<string> Logs);

    public event Action<CultureInfo>? CultureResolved;
    public event Action<string, string?, double?>? StageChanged;
    public event Action<string>? LogAppended;

    public bool IsInitialized => _isInitialized;

    public CultureInfo StartupCulture => _isInitialized ? _accountManager.CurrentCulture : _startupCulture;

    public CultureInfo ResolveInitialCulture()
    {
        try
        {
            _startupCulture = _accountManager.ResolveStartupCulture();
        }
        catch (Exception)
        {
            _startupCulture = AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
        }

        return _startupCulture;
    }

    public StartupSnapshot GetSnapshot()
    {
        lock (_stateLock)
        {
            return new StartupSnapshot(
                StartupCulture,
                _lastStatus,
                _lastDetail,
                _lastProgress,
                _logs.ToArray());
        }
    }

    public Task InitializeAsync()
    {
        _shutdownRequested = false;
        if (_isInitialized)
        {
            return ResumeSchedulerIfNeededAsync();
        }

        lock (_stateLock)
        {
            if (_isInitialized)
            {
                return ResumeSchedulerIfNeededAsync();
            }

            if (_inFlightTask == null || _inFlightTask.IsCompleted)
            {
                _inFlightTask = RunInitializationCoreAsync();
            }

            return _inFlightTask;
        }
    }

    private async Task RunInitializationCoreAsync()
    {
        try
        {
            _shutdownRequested = false;
            string L(string key) => ResourceStrings.ResourceManager.GetString(key, _startupCulture) ?? key;

            // Reuse a single startup MementoNetworkManager across retries (never dispose it: its CTS drives the static auto-update loop).
            var networkManager = _networkManager ??= _serviceProvider.GetRequiredService<MementoNetworkManager>();

            ReportStage(L(nameof(ResourceStrings.StartupInitializing)), null, null);
            var startupCulture = await Task.Run(() =>
            {
                var culture = _accountManager.ResolveStartupCulture();
                _accountManager.CurrentCulture = culture;
                _accountManager.MigrateToAccountArray();
                return culture;
            });

            _startupCulture = startupCulture;
            CultureResolved?.Invoke(startupCulture);
#if ANDROID
            KeepAliveService.RefreshActiveNotification();
#endif

            try
            {
                var connectingText = L(nameof(ResourceStrings.StartupConnecting));
                ReportStage(connectingText, null, null);
                ReportLog(connectingText);
                await Task.Run(() => networkManager.Initialize(ReportLog));

                ReportStage(L(nameof(ResourceStrings.StartupCheckingMaster)), null, null);
                var updateFormat = L(nameof(ResourceStrings.StartupUpdatingMasterFormat));
                await Task.Run(() => networkManager.DownloadMasterCatalog(
                    ReportLog,
                    progress: (done, total, currentName) =>
                    {
                        if (total <= 0) return;
                        var stageText = string.Format(_startupCulture, updateFormat, done, total);
                        ReportStage(stageText, currentName, (double)done / total);
                    }));
            }
            catch (Exception e)
            {
                ReportLog(e.Message);
                var hasCachedMaster = await Task.Run(MementoNetworkManager.HasUsableMasterData);
                if (!hasCachedMaster)
                {
                    throw;
                }

                // Match WebUI startup behaviour: keep cached master files when offline or upstream fails.
                ReportStage(L(nameof(ResourceStrings.StartupUsingCachedMaster)), null, null);
                await Task.Delay(500);
            }

            var loadingText = L(nameof(ResourceStrings.StartupLoadingMaster));
            ReportStage(loadingText, null, null);
            ReportLog(loadingText);
            await Task.Run(() => networkManager.SetCultureInfo(startupCulture));

            // .NET MAUI does not host IHostedService, so start Quartz explicitly once master data is loaded.
            // AutoLoginJob is configured with StartNow() + 1-minute repeat and runs on Quartz's background pool.
            await StartSchedulerAsync();

            _isInitialized = true;
            lock (_stateLock)
            {
                _logs.Clear();
            }
        }
        finally
        {
            if (!_isInitialized)
            {
                lock (_stateLock)
                {
                    _inFlightTask = null;
                }
            }
        }
    }

    private void ReportStage(string status, string? detail, double? progress)
    {
        lock (_stateLock)
        {
            _lastStatus = status;
            _lastDetail = detail;
            _lastProgress = progress;
        }

        StageChanged?.Invoke(status, detail, progress);
    }

    private void ReportLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var line = $"[{DateTime.Now:HH:mm:ss}] {message.Trim()}";
        lock (_stateLock)
        {
            _logs.Add(line);
            if (_logs.Count > MaxStartupLogs) _logs.RemoveAt(0);
        }

        LogAppended?.Invoke(line);
    }

    private async Task StartSchedulerAsync()
    {
        await _schedulerGate.WaitAsync();
        try
        {
            if (_shutdownRequested) return;

            var scheduler = _scheduler ??= await _schedulerFactory.GetScheduler();
            if (_shutdownRequested || scheduler.IsShutdown) return;

            if (!scheduler.IsStarted || scheduler.InStandbyMode)
            {
                await scheduler.Start();
            }
        }
        catch (Exception e)
        {
            ReportLog($"Scheduler start failed: {e.Message}");
        }
        finally
        {
            _schedulerGate.Release();
        }
    }

    public async Task StandbySchedulerAsync(TimeSpan timeout)
    {
        _shutdownRequested = true;
        if (!await _schedulerGate.WaitAsync(timeout)) return;
        try
        {
            var scheduler = _scheduler;
            if (scheduler is { IsStarted: true, IsShutdown: false, InStandbyMode: false })
            {
                await scheduler.Standby().WaitAsync(timeout);
            }
        }
        catch (Exception)
        {
            // Best-effort pause before final teardown check.
        }
        finally
        {
            _schedulerGate.Release();
        }
    }

    public async Task ResumeSchedulerIfNeededAsync()
    {
        _shutdownRequested = false;
        await _schedulerGate.WaitAsync();
        try
        {
            if (_shutdownRequested || !_isInitialized) return;
            var scheduler = _scheduler ??= await _schedulerFactory.GetScheduler();
            if (_shutdownRequested || scheduler.IsShutdown) return;
            if (!scheduler.IsStarted || scheduler.InStandbyMode)
            {
                await scheduler.Start();
            }
        }
        catch (Exception)
        {
            // Ignore transient resume failure.
        }
        finally
        {
            _schedulerGate.Release();
        }
    }

    public async Task<bool> ShutdownSchedulerAsync(TimeSpan timeout, Func<bool> shouldProceed)
    {
        _shutdownRequested = true;
        if (!await _schedulerGate.WaitAsync(timeout)) return false;
        try
        {
            if (!shouldProceed())
            {
                _shutdownRequested = false;
                return false;
            }

            var scheduler = _scheduler;
            if (scheduler is { IsShutdown: false })
            {
                await scheduler.Shutdown(waitForJobsToComplete: false).WaitAsync(timeout);
                return true;
            }

            return false;
        }
        catch (Exception)
        {
            // Best-effort shutdown on explicit Stop action.
            return _scheduler?.IsShutdown == true;
        }
        finally
        {
            _schedulerGate.Release();
        }
    }
}
