using System.Globalization;
using MementoMori.BlazorShared.UI;
using MementoMori.Common.Localization;
using MementoMori.Maui.Services;
using Microsoft.AspNetCore.Components.WebView.Maui;

namespace MementoMori.Maui
{
    public partial class MainPage : ContentPage
    {
        private const int MaxStartupLogs = 40;
        private static readonly TimeSpan UiReadyTimeout = TimeSpan.FromSeconds(8);
        private static readonly Color PageBackgroundLight = Color.FromArgb("#F3EEE7");
        private static readonly Color PageBackgroundDark = Color.FromArgb("#131312");

        private readonly List<string> _logs = new();
        private readonly CancellationTokenSource _detachCts = new();
        private AppStartupService? _startup;
        private PlatformThemeSync? _themeSync;
        private CultureInfo _startupCulture = AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
        private bool _isLogExpanded;
        private bool _isDark;
        private int _initializing;
        private int _detached;
        private BlazorWebView? _blazorWebView;

        public MainPage()
        {
            InitializeComponent();
            Unloaded += OnPageUnloaded;
            HandlerChanging += OnPageHandlerChanging;
            if (Application.Current != null)
            {
                Application.Current.RequestedThemeChanged += OnSystemRequestedThemeChanged;
            }

            _startup = TryGetService<AppStartupService>();
            _themeSync = TryGetService<PlatformThemeSync>();
            if (_themeSync != null)
            {
                _themeSync.ThemeChanged += OnThemeChanged;
            }
            if (_startup != null)
            {
                _startup.CultureResolved += OnStartupCultureResolved;
                _startup.StageChanged += OnStartupStageChanged;
                _startup.LogAppended += OnStartupLogAppended;
            }

            ApplyStartupTheme(ResolveInitialIsDark());
            ApplyInitialLocalization();
            HydrateInFlightSnapshot();
            _ = InitializeMementoAsync();
        }

        private static T? TryGetService<T>() where T : class
        {
            try
            {
                return Common.Services.Get<T>();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private bool IsDetached => Volatile.Read(ref _detached) != 0;

        private void OnPageUnloaded(object? sender, EventArgs e) => Detach();

        private void OnPageHandlerChanging(object? sender, HandlerChangingEventArgs e)
        {
            if (e.NewHandler == null) Detach();
        }

        private void Detach()
        {
            if (Interlocked.Exchange(ref _detached, 1) != 0) return;

            if (Application.Current != null)
            {
                Application.Current.RequestedThemeChanged -= OnSystemRequestedThemeChanged;
            }
            if (_themeSync != null) _themeSync.ThemeChanged -= OnThemeChanged;
            if (_startup != null)
            {
                _startup.CultureResolved -= OnStartupCultureResolved;
                _startup.StageChanged -= OnStartupStageChanged;
                _startup.LogAppended -= OnStartupLogAppended;
            }

            try
            {
                _detachCts.Cancel();
            }
            catch (ObjectDisposedException) { }
        }

        private bool ResolveInitialIsDark()
        {
            var mode = _themeSync?.IsDark is not null ? _themeSync.Mode : App.ReadSavedThemeMode();
            return mode switch
            {
                "dark" => true,
                "light" => false,
                _ => Application.Current?.RequestedTheme == AppTheme.Dark
            };
        }

        private void OnSystemRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
        {
            if (IsDetached || _themeSync?.Mode is not (null or "system")) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (IsDetached || _themeSync?.Mode is not (null or "system")) return;
                ApplyStartupTheme(e.RequestedTheme == AppTheme.Dark);
            });
        }

        private void OnThemeChanged(bool isDark)
        {
            if (IsDetached) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (IsDetached) return;
                ApplyStartupTheme(isDark);
            });
        }

        private void ApplyStartupTheme(bool isDark)
        {
            _isDark = isDark;
            var appResources = Application.Current?.Resources;
            if (appResources != null)
            {
                string suffix = isDark ? "Dark" : "Light";
                SetDynamicResource("StartupPageBackground", appResources, $"PageBackground{suffix}");
                SetDynamicResource("StartupSurface", appResources, $"Surface{suffix}");
                SetDynamicResource("StartupSurfaceMuted", appResources, $"SurfaceMuted{suffix}");
                SetDynamicResource("StartupDivider", appResources, $"Divider{suffix}");
                SetDynamicResource("StartupCardBorderBrush", appResources, $"CardBorder{suffix}Brush");
                SetDynamicResource("StartupAccent", appResources, $"Accent{suffix}");
                SetDynamicResource("StartupAccentSoft", appResources, $"AccentSoft{suffix}");
                SetDynamicResource("StartupAccentContrast", appResources, $"AccentContrast{suffix}");
                SetDynamicResource("StartupTextPrimary", appResources, $"TextPrimary{suffix}");
                SetDynamicResource("StartupTextSecondary", appResources, $"TextSecondary{suffix}");
                SetDynamicResource("StartupTextMuted", appResources, $"TextMuted{suffix}");
                SetDynamicResource("StartupError", appResources, $"Error{suffix}");
                SetDynamicResource("StartupErrorBrush", appResources, $"Error{suffix}Brush");
                SetDynamicResource("StartupErrorSoft", appResources, $"ErrorSoft{suffix}");
            }

            if (_blazorWebView != null)
            {
                _blazorWebView.BackgroundColor = isDark ? PageBackgroundDark : PageBackgroundLight;
            }
        }

        private void SetDynamicResource(string targetKey, ResourceDictionary source, string sourceKey)
        {
            if (source.TryGetValue(sourceKey, out var value))
            {
                Resources[targetKey] = value;
            }
        }

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (IsDetached || StartupOverlay == null || !StartupOverlay.IsVisible || width <= 0 || LaunchCard == null) return;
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
            if (_startup != null)
            {
                _startupCulture = _startup.IsInitialized
                    ? _startup.StartupCulture
                    : _startup.ResolveInitialCulture();
            }
            else
            {
                _startupCulture = AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
            }

            RefreshLocalizedChrome();
            StatusLabel.Text = L(nameof(ResourceStrings.StartupInitializing));
        }

        private void HydrateInFlightSnapshot()
        {
            if (_startup == null || _startup.IsInitialized) return;
            var snapshot = _startup.GetSnapshot();
            _startupCulture = snapshot.Culture;
            RefreshLocalizedChrome();
            if (!string.IsNullOrEmpty(snapshot.Status))
            {
                ApplyStageUi(snapshot.Status, snapshot.Detail, snapshot.Progress);
            }
            if (snapshot.Logs.Count > 0)
            {
                _logs.Clear();
                _logs.AddRange(snapshot.Logs);
                LogTextLabel.Text = string.Join('\n', _logs);
            }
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

        private void OnStartupCultureResolved(CultureInfo culture)
        {
            if (IsDetached) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (IsDetached) return;
                _startupCulture = culture;
                RefreshLocalizedChrome();
            });
        }

        private void OnStartupStageChanged(string status, string? detail, double? progress)
        {
            SetStage(status, detail, progress);
        }

        private void OnStartupLogAppended(string formattedLine)
        {
            if (IsDetached || string.IsNullOrWhiteSpace(formattedLine)) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (IsDetached) return;
                _logs.Add(formattedLine);
                if (_logs.Count > MaxStartupLogs) _logs.RemoveAt(0);
                LogTextLabel.Text = string.Join('\n', _logs);
            });
        }

        private void SetStage(string status, string? detail = null, double? progress = null)
        {
            if (IsDetached) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (IsDetached) return;
                ApplyStageUi(status, detail, progress);
            });
        }

        private void ApplyStageUi(string status, string? detail, double? progress)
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
        }

        private void ShowStartupError(string errorMessage)
        {
            if (IsDetached) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (IsDetached) return;
                // AppStartupService already logs Master/network errors; only append if not yet recorded.
                if (!string.IsNullOrWhiteSpace(errorMessage)
                    && (_logs.Count == 0 || !_logs[^1].Contains(errorMessage, StringComparison.Ordinal)))
                {
                    _logs.Add($"[{DateTime.Now:HH:mm:ss}] {errorMessage.Trim()}");
                    if (_logs.Count > MaxStartupLogs) _logs.RemoveAt(0);
                    LogTextLabel.Text = string.Join('\n', _logs);
                }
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
            if (IsDetached || Interlocked.Exchange(ref _initializing, 1) != 0) return;

            var completed = false;
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    if (IsDetached) return;
                    ErrorPanel.IsVisible = false;
                    ProgressPanel.IsVisible = true;
                });

                if (IsDetached) return;

                var startup = _startup ?? Common.Services.Get<AppStartupService>();
                var themeSync = _themeSync ?? Common.Services.Get<PlatformThemeSync>();

                await startup.InitializeAsync();
                if (IsDetached) return;

                SetStage(L(nameof(ResourceStrings.StartupOpeningUi)));
                await MountBlazorWebViewAsync(themeSync, _detachCts.Token);
                completed = !IsDetached;
            }
            catch (OperationCanceledException) when (IsDetached)
            {
                // Page detached during Activity recreation.
            }
            catch (Exception e)
            {
                if (!IsDetached)
                {
                    ShowStartupError(e.Message);
                }
            }
            finally
            {
                if (!completed)
                {
                    Interlocked.Exchange(ref _initializing, 0);
                }
            }
        }

        private async Task MountBlazorWebViewAsync(PlatformThemeSync themeSync, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            var createdWebView = false;
            var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnUiReady() => readyTcs.TrySetResult();

            themeSync.UiReady += OnUiReady;
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    if (ct.IsCancellationRequested || _blazorWebView != null) return;
                    themeSync.ResetUiReady();
                    _blazorWebView = new BlazorWebView
                    {
                        HostPage = "wwwroot/index.html",
                        BackgroundColor = _isDark ? PageBackgroundDark : PageBackgroundLight
                    };
                    _blazorWebView.RootComponents.Add(new RootComponent
                    {
                        Selector = "#app",
                        ComponentType = typeof(Routes)
                    });
                    RootGrid.Children.Insert(0, _blazorWebView);
                    createdWebView = true;
                });

                ct.ThrowIfCancellationRequested();

                if (createdWebView)
                {
                    if (themeSync.IsUiReady)
                    {
                        readyTcs.TrySetResult();
                    }
                    else
                    {
                        using var delayCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        var delayTask = Task.Delay(UiReadyTimeout, delayCts.Token);
                        await Task.WhenAny(readyTcs.Task, delayTask);
                        delayCts.Cancel();
                        ct.ThrowIfCancellationRequested();
                    }
                }

                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    if (ct.IsCancellationRequested || StartupOverlay == null || !StartupOverlay.IsVisible) return;
                    await StartupOverlay.FadeToAsync(0, 180, Easing.CubicOut);
                    if (ct.IsCancellationRequested) return;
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

#if ANDROID
        internal void HandleAndroidBackPressed(Action onFallbackToBackground)
        {
            if (IsDetached
                || StartupOverlay?.IsVisible == true
                || _blazorWebView?.Handler?.PlatformView is not Android.Webkit.WebView webView
                || webView.Handle == IntPtr.Zero)
            {
                onFallbackToBackground();
                return;
            }

            JsValueCallback? callback = null;
            try
            {
                callback = new JsValueCallback(result =>
                {
                    if (IsDetached) return;
                    if (string.Equals(result, "\"handled\"", StringComparison.Ordinal)) return;
                    if (webView.Handle != IntPtr.Zero && webView.CanGoBack())
                    {
                        webView.GoBack();
                        return;
                    }
                    onFallbackToBackground();
                });

                webView.EvaluateJavascript(
                    "window.mementoTryHandleBack ? window.mementoTryHandleBack() : 'none'",
                    callback);
            }
            catch (Exception)
            {
                callback?.Dispose();
                onFallbackToBackground();
            }
        }

        private sealed class JsValueCallback(Action<string?> onResult) : Java.Lang.Object, Android.Webkit.IValueCallback
        {
            public void OnReceiveValue(Java.Lang.Object? value)
            {
                try
                {
                    onResult(value?.ToString());
                }
                catch (Exception)
                {
                    // Never let managed exceptions cross the Android JNI callback boundary.
                }
                finally
                {
                    Dispose();
                }
            }
        }
#endif
    }
}
