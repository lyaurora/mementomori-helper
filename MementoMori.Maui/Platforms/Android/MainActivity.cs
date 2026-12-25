using System.ComponentModel;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Runtime;
using Android.Views;
using AndroidX.Activity;
using AndroidX.Core.View;
using MementoMori.BlazorShared.UI;
using AndroidColor = Android.Graphics.Color;
using AndroidView = Android.Views.View;

namespace MementoMori.Maui;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity, AndroidView.IOnApplyWindowInsetsListener
{
    private const int RequestPostNotifications = 1002;
    private static readonly AndroidColor LightBgColor = AndroidColor.Rgb(0xF3, 0xEE, 0xE7);
    private static readonly AndroidColor DarkBgColor = AndroidColor.Rgb(0x2D, 0x2A, 0x27);
    private static WeakReference<MainActivity>? _currentActivity;

    private AndroidView? _contentRoot;
    private PlatformThemeSync? _themeSync;
    private AccountManager? _accountManager;
    private BackPressedCallback? _backCallback;
    private bool _notificationPermissionGranted;

    internal static void FinishCurrentTask()
    {
        if (Volatile.Read(ref _currentActivity) is not { } weak || !weak.TryGetTarget(out var activity)) return;
        if (activity.IsFinishing || activity.IsDestroyed) return;

        activity.RunOnUiThread(() =>
        {
            if (activity.IsFinishing || activity.IsDestroyed) return;
            activity.FinishAndRemoveTask();
        });
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Volatile.Write(ref _currentActivity, new WeakReference<MainActivity>(this));
        KeepAliveService.BeginNewSession();

        _backCallback = new BackPressedCallback(this);
        OnBackPressedDispatcher.AddCallback(this, _backCallback);

        _contentRoot = FindViewById(Android.Resource.Id.Content);
        if (_contentRoot != null)
        {
            // Android 15+ (API 35+) 强制 edge-to-edge：把系统栏避让加在外层内容容器而非 WebView 本身，
            // 避免 Chromium 忽略 WebView padding 导致的点击坐标偏移，并消费 Insets 防止 MAUI 子布局二次避让。
            _contentRoot.SetOnApplyWindowInsetsListener(this);
            _contentRoot.RequestApplyInsets();
        }

        var savedMode = App.ReadSavedThemeMode();
        _themeSync = IPlatformApplication.Current?.Services.GetService<PlatformThemeSync>();
        if (_themeSync != null)
        {
            if (_themeSync.IsDark is null)
            {
                _themeSync.NotifyTheme(savedMode, ResolveIsDark(savedMode));
            }
            else if (_themeSync.Mode == "system")
            {
                _themeSync.SyncSystemDarkMode(IsSystemDarkMode());
            }
            _themeSync.ThemeChanged += OnThemeChanged;
            ApplySystemBarTheme(ResolveIsDark(_themeSync.Mode));
        }
        else
        {
            ApplySystemBarTheme(ResolveIsDark(savedMode));
        }

        _accountManager = IPlatformApplication.Current?.Services.GetService<AccountManager>();
        if (_accountManager != null)
        {
            _accountManager.PropertyChanged += OnAccountManagerPropertyChanged;
        }

        _notificationPermissionGranted = HasNotificationPermission();
        EnsureNotificationPermission();
        StartKeepAliveService();
    }

    protected override void OnResume()
    {
        base.OnResume();
        var grantedNow = HasNotificationPermission();
        var wasGranted = _notificationPermissionGranted;
        _notificationPermissionGranted = grantedNow;
        if (grantedNow && !wasGranted)
        {
            if (!KeepAliveService.RefreshActiveNotification())
            {
                StartKeepAliveService();
            }
        }
    }

    protected override void OnDestroy()
    {
        if (_themeSync != null) _themeSync.ThemeChanged -= OnThemeChanged;
        if (_accountManager != null) _accountManager.PropertyChanged -= OnAccountManagerPropertyChanged;
        if (Volatile.Read(ref _currentActivity) is { } weak
            && weak.TryGetTarget(out var current)
            && ReferenceEquals(current, this))
        {
            Volatile.Write(ref _currentActivity, null);
        }
        base.OnDestroy();
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        if (_themeSync?.Mode is null or "system")
        {
            var isDark = (newConfig.UiMode & UiMode.NightMask) == UiMode.NightYes;
            _themeSync?.SyncSystemDarkMode(isDark);
            ApplySystemBarTheme(isDark);
        }
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == RequestPostNotifications
            && grantResults.Length > 0
            && grantResults[0] == Permission.Granted)
        {
            _notificationPermissionGranted = true;
            if (!KeepAliveService.RefreshActiveNotification())
            {
                StartKeepAliveService();
            }
        }
    }

    public WindowInsets OnApplyWindowInsets(AndroidView v, WindowInsets insets)
    {
        int left, top, right, bottom;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var i = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout() | WindowInsets.Type.Ime());
            (left, top, right, bottom) = (i.Left, i.Top, i.Right, i.Bottom);
            if (v.PaddingLeft != left || v.PaddingTop != top || v.PaddingRight != right || v.PaddingBottom != bottom)
                v.SetPadding(left, top, right, bottom);
            return WindowInsets.Consumed;
        }

#pragma warning disable CA1422, CS0618
        (left, top, right, bottom) = (insets.SystemWindowInsetLeft, insets.SystemWindowInsetTop, insets.SystemWindowInsetRight, insets.SystemWindowInsetBottom);
        if (OperatingSystem.IsAndroidVersionAtLeast(28) && insets.DisplayCutout is { } cutout)
        {
            left = Math.Max(left, cutout.SafeInsetLeft);
            top = Math.Max(top, cutout.SafeInsetTop);
            right = Math.Max(right, cutout.SafeInsetRight);
            bottom = Math.Max(bottom, cutout.SafeInsetBottom);
        }
        if (v.PaddingLeft != left || v.PaddingTop != top || v.PaddingRight != right || v.PaddingBottom != bottom)
            v.SetPadding(left, top, right, bottom);
        var consumed = insets.ConsumeSystemWindowInsets();
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
            consumed = consumed.ConsumeDisplayCutout();
        return consumed;
#pragma warning restore CA1422, CS0618
    }

    private void OnAccountManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AccountManager.CurrentCulture))
        {
            KeepAliveService.RefreshActiveNotification();
        }
    }

    private void OnThemeChanged(bool isDark)
    {
        App.PersistThemeMode(_themeSync?.Mode);
        RunOnUiThread(() => ApplySystemBarTheme(isDark));
    }

    private bool ResolveIsDark(string mode) => mode switch
    {
        "dark" => true,
        "light" => false,
        _ => IsSystemDarkMode()
    };

    private bool IsSystemDarkMode() => (Resources?.Configuration?.UiMode & UiMode.NightMask) == UiMode.NightYes;

    private void ApplySystemBarTheme(bool isDark)
    {
        // Note: Intentionally do NOT mutate Application.Current.UserAppTheme / AppCompatDelegate.DefaultNightMode,
        // because changing DefaultNightMode synchronously re-enters OnConfigurationChanged and overrides Activity UiMode
        // (poisoning WebView CSS prefers-color-scheme when switching back to "system").
        var color = isDark ? DarkBgColor : LightBgColor;
        _contentRoot?.SetBackgroundColor(color);

        if (Window == null) return;

        // Android 15 (API 35) 起强制 edge-to-edge 并弃用系统栏底色；API 24-34 仍需显式同步状态栏/导航栏底色。
        if (!OperatingSystem.IsAndroidVersionAtLeast(35))
        {
#pragma warning disable CA1422, CS0618
            Window.SetStatusBarColor(color);
            // API 24-25 不支持深色导航栏图标（LightNavigationBar 需 API 26+），浅色模式下保持默认深底避免白图标不可见。
            if (isDark || OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                Window.SetNavigationBarColor(color);
            }
#pragma warning restore CA1422, CS0618
        }

        // WindowInsetsControllerCompat preserves existing SystemUiVisibility layout flags across supported Android versions.
        var controller = WindowCompat.GetInsetsController(Window, Window.DecorView);
        if (controller != null)
        {
            controller.AppearanceLightStatusBars = !isDark;
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                controller.AppearanceLightNavigationBars = !isDark;
            }
        }
    }

    private bool HasNotificationPermission() =>
        !OperatingSystem.IsAndroidVersionAtLeast(33)
        || CheckSelfPermission(Android.Manifest.Permission.PostNotifications) == Permission.Granted;

    private void EnsureNotificationPermission()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33)) return;
        if (CheckSelfPermission(Android.Manifest.Permission.PostNotifications) == Permission.Granted) return;
        RequestPermissions([Android.Manifest.Permission.PostNotifications], RequestPostNotifications);
    }

    private void StartKeepAliveService()
    {
        try
        {
            var intent = new Intent(this, typeof(KeepAliveService));
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
                StartForegroundService(intent);
            else
                StartService(intent);
        }
        catch (Exception)
        {
            // 部分机型限制后台拉起前台服务时不阻塞界面启动
        }
    }

    private sealed class BackPressedCallback(MainActivity activity) : OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed()
        {
            if (activity.IsFinishing || activity.IsDestroyed) return;

            void MoveToBackground()
            {
                if (activity.IsFinishing || activity.IsDestroyed) return;
                activity.MoveTaskToBack(true);
            }

            if (Microsoft.Maui.Controls.Application.Current?.Windows.LastOrDefault()?.Page is MainPage mainPage)
            {
                mainPage.HandleAndroidBackPressed(MoveToBackground);
                return;
            }

            // 返回键在无弹层且处于根页面时切到后台而不是销毁进程，保持前台保活服务与定时任务继续运行
            MoveToBackground();
        }
    }
}
