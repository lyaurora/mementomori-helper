using System.Globalization;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using MementoMori.Common.Localization;
using MementoMori.Maui.Services;

namespace MementoMori.Maui;

/// <summary>
/// 前台保活服务：在后台和锁屏状态下维持定时任务与网络连接不被系统轻易回收，
/// 常驻通知提供“停止”按钮用于优雅关闭调度器并彻底退出进程。
/// </summary>
[Register("io.github.lyaurora.mementomorihelper.KeepAliveService")]
public sealed class KeepAliveService : Service
{
    private const int NotificationId = 1001;
    private const string ChannelId = "mementomori_helper_keepalive";
    private const string ActionStop = "io.github.lyaurora.mementomorihelper.action.STOP";
    private static KeepAliveService? _activeInstance;
    private static long _sessionGeneration;
    private static int _stopping;

    public override IBinder? OnBind(Intent? intent) => null;

    internal static void BeginNewSession()
    {
        Interlocked.Increment(ref _sessionGeneration);
        Interlocked.Exchange(ref _stopping, 0);
    }

    internal static bool RefreshActiveNotification()
    {
        var instance = Volatile.Read(ref _activeInstance);
        if (instance == null) return false;

        try
        {
            var looper = Looper.MainLooper;
            if (looper != null)
            {
                new Handler(looper).Post(instance.UpdateNotification);
            }
            else
            {
                instance.UpdateNotification();
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == ActionStop)
        {
            var stopGeneration = Volatile.Read(ref _sessionGeneration);
            Interlocked.CompareExchange(ref _activeInstance, null, this);
            StopForeground(StopForegroundFlags.Remove);
            StopSelf();
            MainActivity.FinishCurrentTask();

            if (Interlocked.Exchange(ref _stopping, 1) == 0)
            {
                _ = Task.Run(async () =>
                {
                    var killed = false;
                    try
                    {
                        var startup = IPlatformApplication.Current?.Services.GetService<AppStartupService>();
                        // Pause Quartz first so if the user relaunches during teardown we can resume cleanly
                        // instead of leaving a permanently shut-down scheduler in the surviving process.
                        if (startup != null)
                        {
                            await startup.StandbySchedulerAsync(TimeSpan.FromSeconds(1));
                        }

                        await Task.Delay(150);

                        if (Volatile.Read(ref _sessionGeneration) != stopGeneration)
                        {
                            if (startup != null)
                            {
                                await startup.ResumeSchedulerIfNeededAsync();
                            }
                            return;
                        }

                        var didShutdown = false;
                        if (startup != null)
                        {
                            didShutdown = await startup.ShutdownSchedulerAsync(
                                TimeSpan.FromSeconds(1.5),
                                () => Volatile.Read(ref _sessionGeneration) == stopGeneration);
                        }

                        if (didShutdown || Volatile.Read(ref _sessionGeneration) == stopGeneration)
                        {
                            killed = true;
                            Android.OS.Process.KillProcess(Android.OS.Process.MyPid());
                        }
                        else if (startup != null)
                        {
                            await startup.ResumeSchedulerIfNeededAsync();
                        }
                    }
                    catch (Exception)
                    {
                        if (!killed && Volatile.Read(ref _sessionGeneration) == stopGeneration)
                        {
                            killed = true;
                            Android.OS.Process.KillProcess(Android.OS.Process.MyPid());
                        }
                    }
                    finally
                    {
                        if (!killed && Volatile.Read(ref _sessionGeneration) == stopGeneration)
                        {
                            Interlocked.Exchange(ref _stopping, 0);
                        }
                    }
                });
            }

            return StartCommandResult.NotSticky;
        }

        BeginNewSession();
        Volatile.Write(ref _activeInstance, this);
        var manager = GetSystemService(NotificationService) as NotificationManager;
        var notification = BuildNotification(manager);

        if (OperatingSystem.IsAndroidVersionAtLeast(34))
            StartForeground(NotificationId, notification, ForegroundService.TypeSpecialUse);
        else
            StartForeground(NotificationId, notification);

        // Use NotSticky: if the OS OOM-kills the whole process, do not silently respawn an uninitialized
        // background service without Master tables or accounts loaded.
        return StartCommandResult.NotSticky;
    }

    public override void OnDestroy()
    {
        Interlocked.CompareExchange(ref _activeInstance, null, this);
        base.OnDestroy();
    }

    private void UpdateNotification()
    {
        if (!ReferenceEquals(Volatile.Read(ref _activeInstance), this) || Handle == IntPtr.Zero) return;
        try
        {
            var manager = GetSystemService(NotificationService) as NotificationManager;
            var notification = BuildNotification(manager);
            if (!ReferenceEquals(Volatile.Read(ref _activeInstance), this) || Handle == IntPtr.Zero) return;
            manager?.Notify(NotificationId, notification);
        }
        catch (Exception)
        {
            // Ignore transient notification update failures during teardown.
        }
    }

    private Notification BuildNotification(NotificationManager? manager)
    {
        var culture = ResolveNotificationCulture();
        string L(string key) => ResourceStrings.ResourceManager.GetString(key, culture) ?? key;

        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            var channel = new NotificationChannel(ChannelId, L(nameof(ResourceStrings.GameAssistant)), NotificationImportance.Low);
            manager?.CreateNotificationChannel(channel);
        }

        var openIntent = new Intent(this, typeof(MainActivity))
            .SetAction(Intent.ActionMain)
            .AddCategory(Intent.CategoryLauncher);
        openIntent.AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var openPending = PendingIntent.GetActivity(this, 0, openIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        var stopIntent = new Intent(this, typeof(KeepAliveService)).SetAction(ActionStop);
        var stopPending = PendingIntent.GetService(this, 1, stopIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

#pragma warning disable CA1422, CS0618
        var builder = OperatingSystem.IsAndroidVersionAtLeast(26)
            ? new Notification.Builder(this, ChannelId)
            : new Notification.Builder(this);
#pragma warning restore CA1422, CS0618

        return builder
            .SetContentTitle(L(nameof(ResourceStrings.AndroidKeepAliveTitle)))
            .SetContentText(L(nameof(ResourceStrings.AndroidKeepAliveText)))
            .SetSmallIcon(Resource.Drawable.ic_stat_keepalive)
            .SetContentIntent(openPending)
            .SetOngoing(true)
            .AddAction(new Notification.Action.Builder(null, L(nameof(ResourceStrings.AndroidKeepAliveStop)), stopPending).Build())
            .Build();
    }

    private static CultureInfo ResolveNotificationCulture()
    {
        try
        {
            var services = IPlatformApplication.Current?.Services;
            var startup = services?.GetService<AppStartupService>();
            var accountManager = services?.GetService<AccountManager>();
            if (accountManager != null)
            {
                return startup?.IsInitialized == true
                    ? accountManager.CurrentCulture
                    : accountManager.ResolveStartupCulture();
            }
        }
        catch (Exception)
        {
            // Fall back to system UI culture if DI is unavailable.
        }

        return AccountManager.NormalizeSupportedCulture(CultureInfo.CurrentUICulture);
    }
}
