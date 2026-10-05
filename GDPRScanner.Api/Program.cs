using GDPRScanner.Application.Abstractions;
using GDPRScanner.Infrastructure.Queues;
using GDPRScanner.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

// ===== Dependency injection =====

// Register shared in-memory storage for scan states.
builder.Services.AddSingleton<IScanStateStore, InMemoryScanStateStore>();

// Register a shared queue for pending scan jobs.
builder.Services.AddSingleton<IScanQueue, InMemoryScanQueue>();

// ===== API configuration =====

builder.Services.AddControllers();
builder.Services.AddOpenApi();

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
