using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.Json;
using ServiceRequestTracker.Api.Models;
using ServiceRequestTracker.Api.Options;
using ServiceRequestTracker.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<SeedAdminOptions>(builder.Configuration.GetSection(SeedAdminOptions.SectionName));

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

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || jwtOptions.SigningKey.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey must be configured with at least 32 characters via environment variable " +
        "Jwt__SigningKey or dotnet user-secrets.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";

                var detail = context.AuthenticateFailure is SecurityTokenExpiredException
                    ? "Your session has expired. Please sign in again."
                    : "Authentication is required to access this resource.";

                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Unauthorized",
                    Detail = detail
                });
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";

                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Forbidden",
                    Detail = "You do not have permission to perform this action."
                });
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<ITicketNumberService, TicketNumberService>();
builder.Services.AddScoped<IServiceRequestService, ServiceRequestService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();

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
        Description = "REST API for submitting, viewing, filtering, and tracking internal service requests with JWT role-based authentication."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token (without the 'Bearer ' prefix)."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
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
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Skip automatic seeding during design-time EF commands and isolated test factory startup (which seeds after creating SQLite).
if (!app.Environment.IsEnvironment("Testing") && !EF.IsDesignTime)
{
    await DatabaseSeeder.SeedAsync(app.Services);
}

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
            "categoryid" => "Please select a valid category.",
            "isactive" => "isActive must be true or false.",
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
