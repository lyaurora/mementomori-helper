using System.Globalization;
using MementoMori.BlazorShared.UI;
using MementoMori.Common.Localization;
using Microsoft.AspNetCore.Components.WebView.Maui;

namespace MementoMori.Maui
{
    public partial class MainPage : ContentPage
    {
        private const int MaxStartupLogs = 40;
        private readonly List<string> _logs = new();
        private CultureInfo _startupCulture = AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
        private bool _isLogExpanded;
        private int _initializing;
        private MementoNetworkManager? _networkManager;
        private BlazorWebView? _blazorWebView;

        public MainPage()
        {
            InitializeComponent();
            ApplyInitialLocalization();
            _ = InitializeMementoAsync();
        }

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (StartupOverlay == null || !StartupOverlay.IsVisible || width <= 0 || LaunchCard == null) return;
            var available = Math.Max(0, width - 48);
            LaunchCard.WidthRequest = Math.Min(available, 400);
        }

        // Look up startup UI copy with _startupCulture directly rather than assigning
        // CultureInfo.Current(UI)Culture on the Android MainThread — pinning thread culture
        // would shadow DefaultThreadCurrent(UI)Culture when the user switches language later in Blazor.
        private string L(string key) =>
            ResourceStrings.ResourceManager.GetString(key, _startupCulture) ?? key;

        private void ApplyInitialLocalization()
        {
            try
            {
                var accountManager = Common.Services.Get<AccountManager>();
                _startupCulture = accountManager.ResolveStartupCulture();
            }
            catch (Exception)
            {
                _startupCulture = AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
            }

            RefreshLocalizedChrome();
            StatusLabel.Text = L(nameof(ResourceStrings.StartupInitializing));
        }

        private void RefreshLocalizedChrome()
        {
            AppTitleLabel.Text = L(nameof(ResourceStrings.AppName));
            RetryButton.Text = L(nameof(ResourceStrings.StartupRetry));
            ToggleLogButton.Text = _isLogExpanded
                ? L(nameof(ResourceStrings.StartupHideDetails))
                : L(nameof(ResourceStrings.StartupShowDetails));
        }

        private void OnToggleLogClicked(object? sender, EventArgs e)
        {
            SetLogDrawerExpanded(!_isLogExpanded);
        }

        private void OnRetryClicked(object? sender, EventArgs e)
        {
            _ = InitializeMementoAsync();
        }

        private void SetLogDrawerExpanded(bool expanded)
        {
            _isLogExpanded = expanded;
            LogDrawer.IsVisible = expanded;
            ToggleLogButton.Text = expanded
                ? L(nameof(ResourceStrings.StartupHideDetails))
                : L(nameof(ResourceStrings.StartupShowDetails));
        }

        private void AppendLog(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            var line = $"[{DateTime.Now:HH:mm:ss}] {message.Trim()}";
            MainThread.BeginInvokeOnMainThread(() =>
            {
                _logs.Add(line);
                if (_logs.Count > MaxStartupLogs) _logs.RemoveAt(0);
                LogTextLabel.Text = string.Join('\n', _logs);
            });
        }

        private void SetStage(string status, string? detail = null, double? progress = null)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                StatusLabel.Text = status;
                DetailLabel.Text = detail ?? string.Empty;
                DetailLabel.IsVisible = !string.IsNullOrEmpty(detail);
                if (progress is { } p)
                {
                    BusyIndicator.IsRunning = false;
                    BusyIndicator.IsVisible = false;
                    DownloadProgressBar.IsVisible = true;
                    DownloadProgressBar.Progress = Math.Clamp(p, 0, 1);
                }
                else
                {
                    DownloadProgressBar.IsVisible = false;
                    BusyIndicator.IsVisible = true;
                    BusyIndicator.IsRunning = true;
                }
            });
        }

        private void ShowStartupError(string errorMessage)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                StatusLabel.Text = L(nameof(ResourceStrings.StartupFailed));
                ProgressPanel.IsVisible = false;
                BusyIndicator.IsRunning = false;
                ErrorMessageLabel.Text = errorMessage;
                ErrorPanel.IsVisible = true;
                SetLogDrawerExpanded(true);
            });
        }

        private async Task InitializeMementoAsync()
        {
            if (Interlocked.Exchange(ref _initializing, 1) != 0) return;

            var completed = false;
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    ErrorPanel.IsVisible = false;
                    ProgressPanel.IsVisible = true;
                });

                var accountManager = Common.Services.Get<AccountManager>();
                // Reuse a single startup MementoNetworkManager across retries (never dispose it: its CTS drives the static auto-update loop).
                var networkManager = _networkManager ??= Common.Services.Get<MementoNetworkManager>();
                var themeSync = Common.Services.Get<PlatformThemeSync>();

                SetStage(L(nameof(ResourceStrings.StartupInitializing)));
                var startupCulture = await Task.Run(() =>
                {
                    var culture = accountManager.ResolveStartupCulture();
                    accountManager.CurrentCulture = culture;
                    accountManager.MigrateToAccountArray();
                    return culture;
                });

                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    _startupCulture = startupCulture;
                    RefreshLocalizedChrome();
                });

                try
                {
                    var connectingText = L(nameof(ResourceStrings.StartupConnecting));
                    SetStage(connectingText);
                    AppendLog(connectingText);
                    await Task.Run(() => networkManager.Initialize(AppendLog));

                    SetStage(L(nameof(ResourceStrings.StartupCheckingMaster)));
                    var updateFormat = L(nameof(ResourceStrings.StartupUpdatingMasterFormat));
                    await Task.Run(() => networkManager.DownloadMasterCatalog(
                        AppendLog,
                        progress: (done, total, currentName) =>
                        {
                            if (total <= 0) return;
                            var stageText = string.Format(_startupCulture, updateFormat, done, total);
                            SetStage(stageText, currentName, (double)done / total);
                        }));
                }
                catch (Exception e)
                {
                    AppendLog(e.Message);
                    var hasCachedMaster = await Task.Run(MementoNetworkManager.HasUsableMasterData);
                    if (!hasCachedMaster)
                    {
                        ShowStartupError(e.Message);
                        return;
                    }

                    // Match WebUI startup behaviour: keep cached master files when offline or upstream fails.
                    SetStage(L(nameof(ResourceStrings.StartupUsingCachedMaster)));
                    await Task.Delay(500);
                }

                var loadingText = L(nameof(ResourceStrings.StartupLoadingMaster));
                SetStage(loadingText);
                AppendLog(loadingText);
                await Task.Run(() => networkManager.SetCultureInfo(startupCulture));

                // Run AutoLogin in the background so entering the main UI is never blocked by slow logins.
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await accountManager.AutoLogin();
                    }
                    catch (Exception)
                    {
                        // AccountManager logs per-account errors and exposes LastLoginError in UI.
                    }
                });

                SetStage(L(nameof(ResourceStrings.StartupOpeningUi)));
                await MountBlazorWebViewAsync(themeSync);
                completed = true;
            }
            catch (Exception e)
            {
                AppendLog(e.Message);
                ShowStartupError(e.Message);
            }
            finally
            {
                if (!completed)
                {
                    Interlocked.Exchange(ref _initializing, 0);
                }
            }
        }

        private async Task MountBlazorWebViewAsync(PlatformThemeSync themeSync)
        {
            var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnUiReady() => readyTcs.TrySetResult();

            themeSync.ResetUiReady();
            themeSync.UiReady += OnUiReady;
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    if (_blazorWebView != null) return;
                    _blazorWebView = new BlazorWebView
                    {
                        HostPage = "wwwroot/index.html"
                    };
                    _blazorWebView.SetAppThemeColor(
                        VisualElement.BackgroundColorProperty,
                        Color.FromArgb("#F3EEE7"),
                        Color.FromArgb("#131312"));
                    _blazorWebView.RootComponents.Add(new RootComponent
                    {
                        Selector = "#app",
                        ComponentType = typeof(Routes)
                    });
                    RootGrid.Children.Insert(0, _blazorWebView);
                });

                if (themeSync.IsUiReady) readyTcs.TrySetResult();
                await Task.WhenAny(readyTcs.Task, Task.Delay(3000));

                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    await StartupOverlay.FadeToAsync(0, 180, Easing.CubicOut);
                    StartupOverlay.IsVisible = false;
                    RootGrid.Children.Remove(StartupOverlay);
                    _logs.Clear();
                    _blazorWebView?.Focus();
                });
            }
            finally
            {
                themeSync.UiReady -= OnUiReady;
            }
        }
    }
}
