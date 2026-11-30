using GDPRScanner.Api.Hubs;
using GDPRScanner.Api.Notifications;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Cookies;
using GDPRScanner.Application.Abstractions.Network;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Abstractions.ThirdParties;
using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Application.Rules.PrivacyPolicy;
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Application.Services.Scanning; 
using GDPRScanner.Application.Services.ThirdParties;
using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Abstractions.Forms;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Scanning.Forms;
using GDPRScanner.Infrastructure.Storage.Consent;
using GDPRScanner.Infrastructure.Storage.Cookies;
using GDPRScanner.Infrastructure.Storage.Findings;
using GDPRScanner.Infrastructure.Storage.Network;
using GDPRScanner.Infrastructure.Storage.PrivacyPolicy;
using GDPRScanner.Infrastructure.Storage.Forms; 
using GDPRScanner.Infrastructure.Storage.Scanning;
using GDPRScanner.Infrastructure.Storage.ThirdParties;
using GDPRScanner.Infrastructure.Workers;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddAzureWebAppDiagnostics();

builder.Logging.AddFilter<
    Microsoft.Extensions.Logging.AzureAppServices.FileLoggerProvider>(
    "GDPRScanner.Infrastructure.Workers.ScanWorker",
    LogLevel.Information);

// ===== Dependency injection =====

// --------------------------------------------------------------
// PLAYWRIGHT
// --------------------------------------------------------------
// Keep Playwright's normal browser location during local development.
if (!builder.Environment.IsDevelopment())
{
    Environment.SetEnvironmentVariable(
        "PLAYWRIGHT_BROWSERS_PATH",
        Path.Combine(AppContext.BaseDirectory, "ms-playwright"));
}
// --------------------------------------------------------------
// GENERIC MEMORY STORAGE
// --------------------------------------------------------------
// Register shared in-memory storage for scan states.
builder.Services.AddSingleton<IScanStateStore, InMemoryScanStateStore>();
// Register a shared queue for pending scan jobs.
builder.Services.AddSingleton<IScanQueue, InMemoryScanQueue>();
// The API and worker must use the same cancellation registry.
builder.Services.AddSingleton<ScanCancellationService>();
// Share progress within one job, including its policy retrieval, without mixing concurrent scan IDs.
builder.Services.AddScoped<IScanProgressReporter, GDPRScanner.Infrastructure.Diagnostics.ScanProgressReporter>();
// Resolve a scanner inside the worker's separate scope for each scan job.
// Share one consent detector within the scan's dependency-injection scope.
// The page-based interface stays in Infrastructure because it uses Playwright.
builder.Services.AddScoped<IWebsiteScanner, WebsiteScanner>();
// Build a fresh third-party summary in the worker's per-scan scope.
// The curated registry is read-only and can be shared between scans.
builder.Services.AddSingleton<IKnownThirdPartyServiceRegistry, KnownThirdPartyServiceRegistry>();
builder.Services.AddScoped<IThirdPartyDomainAggregator, ThirdPartyDomainAggregator>();
builder.Services.AddSingleton<IThirdPartyDomainStore, InMemoryThirdPartyDomainStore>();
builder.Services.AddScoped<ThirdPartyResultService>();
// Finding store as a singleton
builder.Services.AddSingleton<IFindingStore, InMemoryFindingStore>();
// --------------------------------------------------------------
// CONSENT BEHAVIOURS/SCENARIOS
// --------------------------------------------------------------
// Scanner dedicated consent behaviours 
builder.Services.AddScoped<ConsentScanner>();
// Upstream and downstream dependencies
builder.Services.AddScoped<IConsentScanner>(services => services.GetRequiredService<ConsentScanner>());
builder.Services.AddScoped<IConsentPageScanner>(services => services.GetRequiredService<ConsentScanner>());
// Worker and result requests share the same consent observations for this process.
builder.Services.AddSingleton<IConsentObservationStore, InMemoryConsentObservationStore>();
builder.Services.AddSingleton<IConsentComparisonResultStore, InMemoryConsentComparisonResultStore>();
// Read consent evidence from the shared store without running another scan.
builder.Services.AddScoped<ConsentResultService>();
// Retrieve saved Reject status, observations and comparison without repeating the click.
builder.Services.AddScoped<RejectResultService>();
builder.Services.AddScoped<RejectComparisonService>();
// Services to perform Accept scenario and store the results for later comparison
builder.Services.AddScoped<AcceptResultService>(); 
builder.Services.AddScoped<AcceptComparisonService>();
// Share Reject evidence with later result requests; compare within each worker scope.
builder.Services.AddSingleton<IRejectResultStore, InMemoryRejectResultStore>();
builder.Services.AddScoped<IRejectPageScanner, RejectPageScanner>();
// Share Accept evidence with later result requests; compare within each worker scope
builder.Services.AddSingleton<IAcceptResultStore, InMemoryAcceptResultStore>();
builder.Services.AddScoped<IAcceptPageScanner, AcceptPageScanner>();
// --------------------------------------------------------------
// CONSENT SCENARIO COMPARISONS
// --------------------------------------------------------------
// Analyser service to compare the results of the Accept and Reject scenarios
builder.Services.AddScoped<ConsentAnalyzer>();
// Rules for the consent analysis engine are registered in the worker's per-scan scope
builder.Services.AddScoped<IConsentAnalysisRule, CookiesWithoutSecureRule>();
builder.Services.AddScoped<IConsentAnalysisRule, CookiesRemainingAfterRejectRule>();
builder.Services.AddScoped<IConsentAnalysisRule, RequestsRemainingAfterRejectRule>();
builder.Services.AddScoped<IConsentAnalysisRule, ThirdPartyRequestsBeforeConsentRule>();
builder.Services.AddScoped<IConsentAnalysisRule, PassiveConsentWordingRule>();
builder.Services.AddScoped<IConsentAnalysisRule, CookiesObservedOnlyAfterAcceptRule>();
builder.Services.AddScoped<IConsentAnalysisRule, RequestsObservedOnlyAfterAcceptRule>();
// --------------------------------------------------------------
// PRIVACY POLICY DETECTION AND RETRIEVAL
// --------------------------------------------------------------
// Locator service to FIND the privacy-policy URL in the page's HTML
builder.Services.AddScoped<IPrivacyPolicyLocator, PrivacyPolicyLocator>();
// Fetcher service to RETRIEVE the privacy-policy content from the located URL
builder.Services.AddScoped<IPrivacyPolicyFetcher, PrivacyPolicyFetcher>();
// Share retrieved policy content between the worker and API requests.
builder.Services.AddSingleton<IPrivacyPolicyStore, InMemoryPrivacyPolicyStore>();
// Service to retrieve stored privacy-policy results without repeating the scan
builder.Services.AddScoped<PrivacyPolicyService>();
// Service 
builder.Services.AddScoped<PrivacyPolicyResultService>();
// Rules engine for privacy-policy findings is registered in the worker's per-scan scope
builder.Services.AddScoped<PrivacyPolicyRulesEngine>();
// Rules in the worker's per-scan scope
builder.Services.AddScoped<IAnalysisRule, PrivacyPolicyFoundRule>();
builder.Services.AddScoped<IAnalysisRule, PrivacyPolicyNotFoundRule>();
builder.Services.AddScoped<IAnalysisRule, PrivacyPolicyCouldNotCheckRule>();
builder.Services.AddScoped<IAnalysisRule, PrivacyPolicyRetrievalFailedRule>();
// Analyzer service to apply the rules and generate findings for the privacy-policy scan
builder.Services.AddScoped<IPrivacyPolicyAnalyzer, PrivacyPolicyAnalyzer>();
// --------------------------------------------------------------
// COOKIES AND NETWORK REQUEST OBSERVATIONS 
// --------------------------------------------------------------
// Register in-memory stores as singletons
builder.Services.AddSingleton<
    ICookieObservationStore,
    InMemoryCookieObservationStore>();
builder.Services.AddSingleton<
    INetworkObservationStore,
    InMemoryNetworkObservationStore>();
// Register cookie and network result services
// Cookie and network classifiers share one domain comparison and the same offline suffix rules.
builder.Services.AddSingleton<GDPRScanner.Application.Abstractions.Domains.IRegistrableDomainResolver,
    GDPRScanner.Infrastructure.Domains.PublicSuffixDomainResolver>();
builder.Services.AddSingleton<GDPRScanner.Application.Abstractions.Domains.IDomainPartyClassifier,
    GDPRScanner.Application.Services.Domains.DomainPartyClassifier>();
builder.Services.AddSingleton<ICookiePartyClassifier, CookiePartyClassifier>();
builder.Services.AddSingleton<GDPRScanner.Application.Abstractions.Network.INetworkPartyClassifier,
    GDPRScanner.Application.Services.Network.NetworkPartyClassifier>();
builder.Services.AddScoped<CookieResultService>();
builder.Services.AddScoped<NetworkResultService>();
// --------------------------------------------------------------
// FORM AND FORM FIELD OBSERVATIONS 
// --------------------------------------------------------------
// Classification service for form fields observed during a scan
builder.Services.AddScoped<IFormFieldClassifier, FormFieldClassifier>();
// Rule engine for forms
builder.Services.AddScoped<FormRulesEngine>();
// Memory management
builder.Services.AddSingleton<IFormObservationStore, InMemoryFormObservationStore>();
builder.Services.AddSingleton<IBookingObservationStore, InMemoryBookingObservationStore>();
// Rules
builder.Services.AddScoped<IFormAnalysisRule, FormDetectedRule>();
builder.Services.AddScoped<IFormAnalysisRule, UnclearPrivacyInformationRule>();
builder.Services.AddScoped<IFormAnalysisRule, FormWithoutPrivacyInformationRule>();
builder.Services.AddScoped<IFormAnalysisRule, FormFieldObviousCategoryRule>();
builder.Services.AddScoped<IFormAnalysisRule, FormFieldUnclassifiedCategoryRule>();
// The form infrastrucutre scanner
builder.Services.AddScoped<IPlaywrightFormScanner, PlaywrightFormScanner>();
// --------------------------------------------------------------
// THE SCAN WORKER
// --------------------------------------------------------------
// Bound the total scan duration while allowing time for multi-page form scanning.
builder.Services.AddOptions<ScanWorkerOptions>()
    .BindConfiguration(ScanWorkerOptions.SectionName)
    .Validate(options => options.TimeoutSeconds is >= 30 and <= 300,
        "Scanning:TimeoutSeconds must be between 30 and 300 seconds.")
    .Validate(options => options.FormTimeoutSeconds is >= 5 and <= 60,
        "Scanning:FormTimeoutSeconds must be between 5 and 60 seconds.")
    .ValidateOnStart();
// Start the background worker that processes queued scans.
builder.Services.AddHostedService<ScanWorker>();
// --------------------------------------------------------------
// ===== API configuration =====
// --------------------------------------------------------------
// Serialize enum values as names, such as "Queued" and "Running".
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();

// Register the application service for each HTTP request.
builder.Services.AddScoped<ScanService>();

// Register SignalR and serialize enum values as text.
builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });

// Send scan status notifications through SignalR.
builder.Services.AddSingleton<IScanStatusNotifier, SignalRScanStatusNotifier>();

//------------------------------------
// CORS React/Vte
//------------------------------------
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173",
            "https://gdpr-frontend-f7e5abavf2h6bkfq.germanywestcentral-01.azurewebsites.net")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();


// Configure API documentation tools for local development.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Display Swagger UI using the generated OpenAPI document.
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "GDPR Scanner API");
    });
}
// Log request-abort context to help correlate unexpected client disconnects.
// Polling endpoints may be canceled by design, so keep those as Debug noise.
app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    var path = context.Request.Path.Value;
    var traceId = context.TraceIdentifier;
    var connectionId = context.Connection.Id;
    var remoteIp = context.Connection.RemoteIpAddress?.ToString();
    var origin = context.Request.Headers["Origin"].ToString();
    var userAgent = context.Request.Headers["User-Agent"].ToString();

    var isExpectedPollingAbort = HttpMethods.IsGet(method)
        && path is not null
        && path.StartsWith("/api/scans/", StringComparison.OrdinalIgnoreCase);

    using var abortRegistration = context.RequestAborted.Register(() =>
    {
        if (isExpectedPollingAbort)
        {
            app.Logger.LogDebug(
                "HTTP request aborted. Method={Method} Path={Path} TraceId={TraceId} " +
                "ConnectionId={ConnectionId} RemoteIp={RemoteIp} Origin={Origin} UserAgent={UserAgent}",
                method,
                path,
                traceId,
                connectionId,
                remoteIp,
                origin,
                userAgent);
            return;
        }

        app.Logger.LogWarning(
            "HTTP request aborted. Method={Method} Path={Path} TraceId={TraceId} " +
            "ConnectionId={ConnectionId} RemoteIp={RemoteIp} Origin={Origin} UserAgent={UserAgent}",
            method,
            path,
            traceId,
            connectionId,
            remoteIp,
            origin,
            userAgent);
    });

    await next(context);
});

app.UseHttpsRedirection();

// Use CORS
app.UseCors("AllowReactApp");

app.UseAuthorization();

app.MapControllers();

// Expose the SignalR hub for scan status subscriptions.
app.MapHub<ScanHub>("/hubs/scans");

app.Run();

// Make the API entry point accessible to integration tests.
public partial class Program
{
}
