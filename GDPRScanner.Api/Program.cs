using GDPRScanner.Application.Abstractions;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage;
using GDPRScanner.Application.Services;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// ===== Dependency injection =====

// Register shared in-memory storage for scan states.
builder.Services.AddSingleton<IScanStateStore, InMemoryScanStateStore>();

// Register a shared queue for pending scan jobs.
builder.Services.AddSingleton<IScanQueue, InMemoryScanQueue>();

// ===== API configuration =====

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

// CORS policies
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp", policy =>
    {
        policy.WithOrigins("http://localhost:5173") // Standard port for Vite
              .AllowAnyHeader()
              .AllowAnyMethod();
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

app.UseHttpsRedirection();

// Use CORS
app.UseCors("AllowReactApp");

app.UseAuthorization();

app.MapControllers();

app.Run();

app.Run();

// Make the API entry point accessible to integration tests.
public partial class Program
{
}
