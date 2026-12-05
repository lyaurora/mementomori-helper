using Injectio.Attributes;
using MementoMori.BlazorShared;

namespace MementoMori.Maui.Services;

[RegisterSingleton]
public sealed class PlatformClipboard : IPlatformClipboard
{
    public async Task<bool> TryCopyTextAsync(string text)
    {
        try
        {
            await MainThread.InvokeOnMainThreadAsync(() => Clipboard.Default.SetTextAsync(text));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
