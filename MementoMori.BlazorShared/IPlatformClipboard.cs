namespace MementoMori.BlazorShared;

public interface IPlatformClipboard
{
    Task<bool> TryCopyTextAsync(string text);
}
