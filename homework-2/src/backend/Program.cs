using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using SupportTickets.Api.Middleware;
using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Services;
using SupportTickets.Api.Services.Importers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var details = context.ModelState
            .Where(kvp => kvp.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => string.IsNullOrEmpty(kvp.Key) ? "request" : kvp.Key,
                kvp => kvp.Value!.Errors.Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid JSON payload." : e.ErrorMessage).ToList());

        return new BadRequestObjectResult(new ApiErrorResponse
        {
            Error = "Invalid request payload.",
            Details = details
        });
    };
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders("X-Idempotent-Replay", "Location");
    });
});

builder.Services.Configure<ImportIdempotencyOptions>(builder.Configuration.GetSection("ImportIdempotency"));
builder.Services.Configure<ImportLimitsOptions>(builder.Configuration.GetSection("ImportLimits"));
builder.Services.AddSingleton<ITicketRepository, InMemoryTicketRepository>();
builder.Services.AddSingleton<IImportIdempotencyStore, InMemoryImportIdempotencyStore>();
builder.Services.AddSingleton<IAutoClassificationService, AutoClassificationService>();
builder.Services.AddSingleton<ITicketService, TicketService>();
builder.Services.AddSingleton<ITicketParser, CsvTicketParser>();
builder.Services.AddSingleton<ITicketParser, JsonTicketParser>();
builder.Services.AddSingleton<ITicketParser, XmlTicketParser>();
builder.Services.AddSingleton<IBulkImportService, BulkImportService>();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("FrontendPolicy");
app.MapControllers();

app.Run();

public partial class Program { }
