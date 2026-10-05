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


var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
