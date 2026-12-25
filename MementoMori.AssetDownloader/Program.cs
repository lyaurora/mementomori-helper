using MementoMori;
using MementoMori.Option;

namespace ConsoleApp1;

internal class Program
{
    private static void Main(string[] args)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

        builder.Services.AddLogging(log => log.ClearProviders().AddSimpleConsole(c =>
        {
            c.SingleLine = true;
            c.TimestampFormat = "[yyyy-MM-dd HH:mm:ss] ";
        }));
        builder.Services.AddOptions();
        builder.Services.AddOptions<DownloaderOption>()
            .Bind(builder.Configuration)
            .Validate(option => option.SkipDownloadFromBoi || !string.IsNullOrWhiteSpace(option.GameOs),
                "Downloader configuration 'GameOs' is required when 'SkipDownloadFromBoi' is false.")
            .Validate(option => !string.IsNullOrWhiteSpace(option.AssetStutioCliPath),
                "Downloader configuration 'AssetStutioCliPath' is required.")
            .Validate(option => !string.IsNullOrWhiteSpace(option.WorkingDir),
                "Downloader configuration 'WorkingDir' is required.")
            .Validate(option => Uri.TryCreate(option.AListUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https",
                "Downloader configuration 'AListUrl' must be an absolute HTTP or HTTPS URL.")
            .Validate(option => !string.IsNullOrWhiteSpace(option.AlistUsername),
                "Downloader configuration 'AlistUsername' is required.")
            .Validate(option => option.AlistPassword != null,
                "Downloader configuration 'AlistPassword' is required.")
            .Validate(option => !string.IsNullOrWhiteSpace(option.AListTargetPath),
                "Downloader configuration 'AListTargetPath' is required.")
            .Validate(option => !string.IsNullOrWhiteSpace(option.ApkVersionFile),
                "Downloader configuration 'ApkVersionFile' is required.")
            .ValidateOnStart();
        // WritableOptions resolves IFileProvider via GetRequiredService; same CWD root as its null fallback
        builder.Services.AddSingleton<Microsoft.Extensions.FileProviders.IFileProvider>(new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Directory.GetCurrentDirectory()));
        builder.Services.ConfigureWritable<AuthOption>(builder.Configuration.GetSection("Auth"));
        builder.Services.ConfigureWritable<GameConfig>(builder.Configuration.GetSection("GameConfig"));
        builder.Services.AddSingleton<TimeManager>();
        builder.Services.AddSingleton<MementoNetworkManager>();
        builder.Services.AddHostedService<AssetDownloader>();

        builder.Build().Run();
    }
}

internal class DownloaderOption
{
    public required string GameOs { get; set; }
    public required string AssetStutioCliPath { get; set; }
    public required string WorkingDir { get; set; }
    public required string AListUrl { get; set; }
    public required string AlistUsername { get; set; }
    public required string AlistPassword { get; set; }
    public required string AListTargetPath { get; set; }
    public required string ApkVersionFile { get; set; }
    public string ExportAssetType { get; set; } = "tex2d,audio,video,textAsset,sprite";
    
    public bool SkipDownloadFromBoi { get; set; }
    public string[] ForceUploadFiles { get; set; } = [];
}
