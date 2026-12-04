using System.Threading;
using Injectio.Attributes;

namespace MementoMori.BlazorShared.UI;

/// <summary>
/// 将前端实际生效的明暗主题与首帧就绪状态通知给宿主平台（如 Android 状态栏与启动遮罩同步）。
/// </summary>
[RegisterSingleton]
public sealed class PlatformThemeSync
{
    private string _mode = "system";
    private int _isDark = -1; // -1: unknown, 0: light, 1: dark
    private volatile bool _isUiReady;

    public string Mode => Volatile.Read(ref _mode);

    public bool? IsDark => Volatile.Read(ref _isDark) switch
    {
        0 => false,
        1 => true,
        _ => null
    };

    public bool IsUiReady => _isUiReady;

    public event Action<bool>? ThemeChanged;
    public event Action? UiReady;

    public void NotifyTheme(string mode, bool isDark)
    {
        var normalizedMode = mode is "light" or "dark" ? mode : "system";
        var modeChanged = !string.Equals(Interlocked.Exchange(ref _mode, normalizedMode), normalizedMode, StringComparison.Ordinal);
        var encoded = isDark ? 1 : 0;
        var darkChanged = Interlocked.Exchange(ref _isDark, encoded) != encoded;
        if (!modeChanged && !darkChanged) return;
        ThemeChanged?.Invoke(isDark);
    }

    /// <summary>
    /// 系统明暗模式变化时同步当前已知状态，避免跟随系统模式下缓存过期导致后续手动切主题被误判为无变化。
    /// </summary>
    public void SyncSystemDarkMode(bool isDark)
    {
        if (Volatile.Read(ref _mode) != "system") return;
        Volatile.Write(ref _isDark, isDark ? 1 : 0);
    }

    public void ResetUiReady() => _isUiReady = false;

    public void NotifyUiReady()
    {
        _isUiReady = true;
        UiReady?.Invoke();
    }
}
