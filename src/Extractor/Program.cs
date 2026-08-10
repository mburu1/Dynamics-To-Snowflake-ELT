using Extractor.Configuration;
using Extractor.Data;
using Extractor.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Exceptions;

// Anchor all relative paths (appsettings.json, Serilog's "logs/" file sink) to a fixed directory
// rather than whatever the process was launched from - otherwise running the built .exe directly,
// via an IDE debugger, or as an ADF Custom Activity (all of which can use a different working
// directory than `dotnet run` does) silently writes logs to the wrong place.
Directory.SetCurrentDirectory(ResolveLogsAnchorDirectory());

// In a local dev build the compiled binary lives under <project>/bin/<config>/<tfm>/ - walk up
// looking for the .csproj so logs/appsettings stay visible next to the source instead of buried
// in build output. A published/deployed binary has no .csproj alongside it, so this correctly
// falls back to anchoring at the binary's own directory - the only sensible choice once deployed,
// since there is no "project source folder" once ADF invokes a published binary.
static string ResolveLogsAnchorDirectory()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    for (var i = 0; i < 5 && directory is not null; i++, directory = directory.Parent)
    {
        if (directory.GetFiles("*.csproj").Length > 0)
        {
            return directory.FullName;
        }
    }

    return AppContext.BaseDirectory;
}

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Extractor starting up");

    var builder = Host.CreateApplicationBuilder(args);

    builder.Services.AddSerilog((services, loggerConfiguration) => loggerConfiguration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithThreadId()
        .Enrich.WithProcessId()
        .Enrich.WithExceptionDetails());

    builder.Services.Configure<DynamicsApiSettings>(builder.Configuration.GetSection(DynamicsApiSettings.SectionName));
    builder.Services.Configure<AdlsStorageSettings>(builder.Configuration.GetSection(AdlsStorageSettings.SectionName));
    builder.Services.Configure<WatermarkDbSettings>(builder.Configuration.GetSection(WatermarkDbSettings.SectionName));

    builder.Services.AddHttpClient<IDynamicsService, DynamicsService>(client =>
    {
        var baseUrl = builder.Configuration[$"{DynamicsApiSettings.SectionName}:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
        }
    });

    builder.Services.AddSingleton<IDynamicsAuthTokenProvider, DynamicsAuthTokenProvider>();
    builder.Services.AddSingleton<IParquetSerializer, ParquetSerializer>();
    builder.Services.AddSingleton<IStorageService, StorageService>();
    builder.Services.AddScoped<IWatermarkService, WatermarkService>();
    builder.Services.AddScoped<IExtractionOrchestrator, ExtractionOrchestrator>();

    builder.Services.AddDbContext<WatermarkDbContext>(options =>
        options.UseSqlServer(builder.Configuration[$"{WatermarkDbSettings.SectionName}:ConnectionString"]));

    // Only wire up Application Insights when a real connection string is configured. The SDK's
    // TelemetryClient requires one just to function correctly - constructing it without one
    // leaves it in a broken state that throws NullReferenceException on every Track* call - so
    // registering it unconditionally would guarantee that failure on every single run rather than
    // just skipping telemetry cleanly when there's no App Insights resource to send it to.
    var appInsightsConnectionString = builder.Configuration["ApplicationInsights:ConnectionString"];
    if (!string.IsNullOrWhiteSpace(appInsightsConnectionString))
    {
        builder.Services.AddApplicationInsightsTelemetryWorkerService();
    }

    using var host = builder.Build();

    using var scope = host.Services.CreateScope();
    var orchestrator = scope.ServiceProvider.GetRequiredService<IExtractionOrchestrator>();

    await orchestrator.RunAsync();

    Log.Information("Extractor run completed successfully");
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "Extractor run terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
