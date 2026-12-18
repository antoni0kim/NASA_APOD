using ApodApi.Endpoints;
using ApodApi.Errors;
using ApodApi.Logging;
using ApodApi.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Serilog;

const string LogTemplate =
    "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] [{Instance}] {Message:lj}{NewLine}{Exception}";

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

var instanceName = config["INSTANCE_NAME"] ?? Environment.MachineName;
var logDirectory = config["LOG_DIRECTORY"] ?? Path.Combine(builder.Environment.ContentRootPath, "logs");

// ---------- Logging: console + daily rolling text file per backend instance ----------
builder.Services.AddSerilog((_, logger) => logger
    .ReadFrom.Configuration(config)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Instance", instanceName)
    .WriteTo.Console(outputTemplate: LogTemplate)
    .WriteTo.File(
        Path.Combine(logDirectory, $"apod-{instanceName}-.txt"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14,
        shared: true,
        outputTemplate: LogTemplate));

// ---------- Services ----------
builder.Services.AddSingleton(new InstanceInfo(instanceName));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApodExceptionHandler>();

builder.Services.Configure<NasaOptions>(options =>
{
    options.ApiKey = config["NASA_API_KEY"] is { Length: > 0 } key ? key : "DEMO_KEY";
    options.BaseUrl = config["NASA_BASE_URL"] ?? NasaOptions.DefaultBaseUrl;
});
builder.Services.AddHttpClient<INasaApodClient, NasaApodClient>(NasaApodClient.HttpClientName, (sp, http) =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<NasaOptions>>().Value;
    http.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
    http.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<IApodService, ApodService>();

// NGINX forwards the real client IP; trust it (backends are only reachable inside the Docker network)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

if (config["NASA_API_KEY"] is not { Length: > 0 })
{
    app.Logger.LogWarning("NASA_API_KEY is not set; falling back to the rate-limited DEMO_KEY");
}

// ---------- Pipeline ----------
app.UseForwardedHeaders();
app.Use((context, next) =>
{
    context.Response.Headers["X-Apod-Instance"] = instanceName;
    return next(context);
});
app.UseSerilogRequestLogging(options =>
{
    // who (ClientIp, UserAgent), when (Timestamp), what (method, path, query, status, duration)
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath}{QueryString} from {ClientIp} ({UserAgent}) responded {StatusCode} in {Elapsed:0.0} ms";
    options.EnrichDiagnosticContext = RequestLogEnricher.Enrich;
});
app.UseExceptionHandler();

app.MapApodEndpoints();

app.Run();

public partial class Program;
