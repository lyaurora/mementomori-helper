#nullable enable

using System.Globalization;
using System.Reflection;
using MementoMori;
using MementoMori.Common;
using MementoMori.Jobs;
using MementoMori.Option;
using MudBlazor.Services;
using MementoMori.WebUI.Extensions;
using Quartz;
using ReactiveUI;
using MementoMori.WebUI;
using MementoMori.WebUI.UI;
using MementoMori.WebUI.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Index = MementoMori.BlazorShared.Pages.Index;
using Ortega.Common.Manager;
using MudBlazor;
using MagicOnion;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

internal class Program
{
    public static void Main(string[] args)
    {
        if (args is ["--version" or "-v"])
        {
            var version = typeof(Program).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(Program).Assembly.GetName().Version?.ToString()
                ?? "0.0.0";
            Console.WriteLine(version.Split('+')[0]);
            return;
        }
        if (args is ["--healthcheck", var healthUrl])
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            try
            {
                using var response = client.GetAsync(healthUrl).GetAwaiter().GetResult();
                Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
            }
            catch (HttpRequestException) { Environment.ExitCode = 1; }
            catch (OperationCanceledException) { Environment.ExitCode = 1; }
            return;
        }
        var baseDirectory = AppContext.BaseDirectory;
        var currentDirectory = Directory.GetCurrentDirectory();
        var useBaseDirectoryAsContentRoot = !Directory.Exists(Path.Combine(currentDirectory, "wwwroot"))
            && Directory.Exists(Path.Combine(baseDirectory, "wwwroot"))
            && File.Exists(Path.Combine(baseDirectory, "MementoMori.WebUI.staticwebassets.endpoints.json"));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = useBaseDirectoryAsContentRoot ? baseDirectory : null
        });

        var configDirectory = Path.GetFullPath(builder.Configuration["ConfigDirectory"] ?? Directory.GetCurrentDirectory());
        Directory.CreateDirectory(configDirectory);
        IFileProvider physicalProvider = new PhysicalFileProvider(configDirectory);
        builder.Services.AddSingleton(physicalProvider);
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(Directory.CreateDirectory(Path.Combine(configDirectory, "DataProtection-Keys")));

        builder.Configuration.AddJsonFile(physicalProvider, "appsettings.other.json", true, true);
        builder.Configuration.AddJsonFile(physicalProvider, "appsettings.user.json", true, true);

        builder.Services.AddMudServices(config =>
        {
            // Keep the MudBlazor 7 popover behaviour: clicks outside an open menu/select only close it, and lists flip only when opened.
            config.PopoverOptions.ModalOverlay = true;
            config.PopoverOptions.OverflowBehavior = OverflowBehavior.FlipOnOpen;
        });

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents(o =>
            {
                // Every reload/language switch leaves a disconnected circuit (~8 MiB); defaults keep up to 100 for 3 min.
                o.DisconnectedCircuitRetentionPeriod = TimeSpan.FromSeconds(30);
                o.DisconnectedCircuitMaxRetained = 10;
            });

        builder.Services.AddMementoMori();
        builder.Services.AddMementoMoriBlazorShared();
        builder.Services.AddMementoMoriWebUI();
        builder.Services.AddHttpClient();

        builder.Services.AddOptions();
        builder.Services.ConfigureWritable<AuthOption>(builder.Configuration.GetSection("AuthOption"), "appsettings.user.json");
        builder.Services.ConfigureWritable<GameConfig>(builder.Configuration.GetSection("GameConfig"), "appsettings.user.json");
        builder.Services.ConfigureWritable<PlayersOption>(builder.Configuration.GetSection("PlayersOption"), "appsettings.user.json");
        builder.Services.Configure<StaticFileOptions>(opt =>
        {
            opt.HttpsCompression = HttpsCompressionMode.Compress;
            opt.OnPrepareResponse = ctx =>
            {
                var typedHeaders = ctx.Context.Response.GetTypedHeaders();
                typedHeaders.CacheControl = new CacheControlHeaderValue()
                {
                    Public = true,
                    MaxAge = TimeSpan.FromDays(1)
                };
            };
        });

        builder.Services.AddQuartz(q =>
        {
            var key = new JobKey(nameof(AutoLoginJob));
            q.AddJob<AutoLoginJob>(j => j.WithIdentity(key));
            q.AddTrigger(t => t.ForJob(key).WithIdentity(nameof(AutoLoginJob))
                .StartNow().WithSimpleSchedule(s => s.WithIntervalInMinutes(1).RepeatForever()));
        });
        builder.Services.AddQuartzHostedService(q => q.WaitForJobsToComplete = true);
        var app = builder.Build();
        Services.Setup(app.Services);

        // Configure the HTTP request pipeline.
        app.UseForwardedHeaders(new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        });
        var pathBase = NormalizePathBase(builder.Configuration["PathBase"]);
        if (!string.IsNullOrEmpty(pathBase)) app.UsePathBase(pathBase);

        if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error");

        app.UseStaticFiles();
        app.MapStaticAssets();
        app.UseAntiforgery();
        app.Use(async (context, next) =>
        {
            if (IsHtmlPageRequest(context.Request))
            {
                var accountManager = context.RequestServices.GetRequiredService<AccountManager>();
                if (!accountManager.HasExplicitLanguage
                    && context.Request.Headers.TryGetValue("Accept-Language", out var acceptLanguage))
                {
                    accountManager.TryApplyPreferredLanguage(acceptLanguage.ToString());
                }

                // Ensure SSR prerendering on this request sees the active culture even if a host pinned ExecutionContext culture.
                var activeCulture = accountManager.CurrentCulture;
                if (!string.Equals(CultureInfo.CurrentCulture.Name, activeCulture.Name, StringComparison.OrdinalIgnoreCase))
                    CultureInfo.CurrentCulture = activeCulture;
                if (!string.Equals(CultureInfo.CurrentUICulture.Name, activeCulture.Name, StringComparison.OrdinalIgnoreCase))
                    CultureInfo.CurrentUICulture = activeCulture;
            }

            await next();
        });
        app.MapAssetCache(configDirectory, pathBase);
        app.MapGet("/healthz", () => Results.Ok(new { status = "ready" }));
        app.MapRazorComponents<App>()
            .AddAdditionalAssemblies(typeof(Index).Assembly)
            .AddInteractiveServerRenderMode();
        //app.UseRouting();

        //app.MapBlazorHub();
        //app.MapFallbackToPage("/_Host");

        InitializeAsync(app.Services).ConfigureAwait(false).GetAwaiter().GetResult();
        app.Run();
    }

    internal static bool IsHtmlPageRequest(HttpRequest request) =>
        HttpMethods.IsGet(request.Method)
        && !request.Path.StartsWithSegments("/healthz")
        && !request.Path.StartsWithSegments("/asset-cache")
        && !request.Path.StartsWithSegments("/_blazor")
        && !request.Path.StartsWithSegments("/_framework")
        && request.Headers.Accept.Any(v => v?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true);

    internal static string NormalizePathBase(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var trimmed = raw.Trim().Trim('/');
        return string.IsNullOrEmpty(trimmed) ? "" : "/" + trimmed;
    }

    private static async Task InitializeAsync(IServiceProvider sp)
    {
        var accountManager = sp.GetRequiredService<AccountManager>();
        var logger = sp.GetRequiredService<ILogger<Program>>();
        var networkManager = sp.GetRequiredService<MementoNetworkManager>();
        var startupCulture = accountManager.ResolveStartupCulture();
        accountManager.CurrentCulture = startupCulture;
        accountManager.MigrateToAccountArray();
        try
        {
            await networkManager.Initialize();
            await networkManager.DownloadMasterCatalog();
        }
        catch (Exception e) when (MementoNetworkManager.HasUsableMasterData())
        {
            logger.LogWarning(e, "Failed to update master data; using existing files");
        }
        networkManager.SetCultureInfo(startupCulture);
    }
}
