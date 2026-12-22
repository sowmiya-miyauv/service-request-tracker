using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.Json;
using ServiceRequestTracker.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Reject integer and numeric-string JSON enum values; serialize enums canonically as readable strings.
        options.JsonSerializerOptions.Converters.Add(new StrictStringEnumConverterFactory());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

            var hasFieldErrors = context.ModelState.Keys.Any(k => k.StartsWith("$.", StringComparison.Ordinal));

            foreach (var (rawKey, entry) in context.ModelState)
            {
                if (entry.Errors.Count == 0)
                {
                    continue;
                }

                // Skip the top-level wrapper parameter error when field-level JSON errors exist.
                if (hasFieldErrors && rawKey is "dto" or "request")
                {
                    continue;
                }

                var key = NormalizeFieldKey(rawKey);
                var messages = entry.Errors
                    .Select(e => NormalizeErrorMessage(key, e.ErrorMessage))
                    .Distinct()
                    .ToArray();

                errors[key] = errors.TryGetValue(key, out var existing)
                    ? existing.Concat(messages).Distinct().ToArray()
                    : messages;
            }

            var problemDetails = new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
            };

            return new BadRequestObjectResult(problemDetails)
            {
                ContentTypes = { "application/problem+json" }
            };
        };
    });

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string 'DefaultConnection' is not configured. " +
        "Set it via environment variable ConnectionStrings__DefaultConnection or dotnet user-secrets.");
}

// Explicit MySQL 8.0 server version avoids live connection dependency during design-time migrations.
var serverVersion = new MySqlServerVersion(new Version(8, 0, 0));
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, serverVersion));

builder.Services.AddScoped<IServiceRequestService, ServiceRequestService>();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Service Request Tracker API",
        Version = "v1",
        Description = "REST API for submitting, viewing, filtering, and tracking internal service requests."
    });
});

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

        if (exceptionFeature?.Error is not null)
        {
            logger.LogError(exceptionFeature.Error, "An unhandled exception occurred while processing {Path}.", context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "The server encountered an unexpected error while processing your request."
        };

        await context.Response.WriteAsJsonAsync(problem);
    });
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("FrontendPolicy");
app.UseAuthorization();
app.MapControllers();

app.Run();

static string NormalizeFieldKey(string rawKey)
{
    if (string.IsNullOrWhiteSpace(rawKey) || rawKey is "$" or "dto")
    {
        return "request";
    }

    var key = rawKey.StartsWith("$.", StringComparison.Ordinal) ? rawKey[2..] : rawKey;
    return char.ToLowerInvariant(key[0]) + key[1..];
}

static string NormalizeErrorMessage(string key, string rawMessage)
{
    if (string.IsNullOrWhiteSpace(rawMessage))
    {
        return "Invalid input value.";
    }

    if (rawMessage.Contains("could not be converted", StringComparison.OrdinalIgnoreCase) ||
        rawMessage.Contains("is invalid", StringComparison.OrdinalIgnoreCase) ||
        rawMessage.Contains("not a valid", StringComparison.OrdinalIgnoreCase) ||
        rawMessage.Contains("Expected a string value", StringComparison.OrdinalIgnoreCase))
    {
        return key.ToLowerInvariant() switch
        {
            "priority" => "Priority must be Low, Medium or High.",
            "status" => "Status must be Open, InProgress or Resolved.",
            "request" => "The request body is malformed or contains invalid JSON.",
            _ => rawMessage
        };
    }

    if (rawMessage.Contains("non-empty request body is required", StringComparison.OrdinalIgnoreCase))
    {
        return "A valid JSON request body is required.";
    }

    return rawMessage;
}

public partial class Program { }
