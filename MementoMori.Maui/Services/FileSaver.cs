using Injectio.Attributes;
using MementoMori.BlazorShared;

namespace MementoMori.Maui.Services;

[RegisterSingleton]
public class FileSaver : IFileSaver
{
    private static readonly TimeSpan ExportRetention = TimeSpan.FromHours(24);

    public async Task SaveFile(string content, string filename)
    {
        var normalized = (filename ?? string.Empty).Replace('\\', '/');
        var safeName = Path.GetFileName(normalized).Trim();
        if (string.IsNullOrWhiteSpace(safeName) || safeName is "." or "..")
            safeName = "export.json";

        var exportDir = Path.Combine(FileSystem.CacheDirectory, "exports");
        Directory.CreateDirectory(exportDir);
        PruneExpiredExports(exportDir);

        var tempPath = Path.Combine(exportDir, safeName);
        await File.WriteAllTextAsync(tempPath, content);
        await MainThread.InvokeOnMainThreadAsync(() =>
            Share.Default.RequestAsync(new ShareFileRequest { File = new ShareFile(tempPath) }));
    }

    private static void PruneExpiredExports(string exportDir)
    {
        try
        {
            var cutoff = DateTime.UtcNow - ExportRetention;
            foreach (var file in Directory.EnumerateFiles(exportDir))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoff)
                        File.Delete(file);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
