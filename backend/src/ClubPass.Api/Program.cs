using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClubPass.Api.Common;
using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Assignments;
using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Features.Auth;
using ClubPass.Api.Features.Bookings;
using ClubPass.Api.Features.Clubs;
using ClubPass.Api.Features.EmailDeliveries;
using ClubPass.Api.Features.Evaluations;
using ClubPass.Api.Features.InterviewResults;
using ClubPass.Api.Features.Stats;
using ClubPass.Api.Features.Screening;
using ClubPass.Api.Features.Slots;
using ClubPass.Api.Features.Dev;
using ClubPass.Api.Features.Staff;
using ClubPass.Api.Features.StaffPermissions;
using ClubPass.Api.Infrastructure.Auth;
using ClubPass.Api.Infrastructure.Email;
using ClubPass.Api.Infrastructure.Google;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// ---- JSON: camelCase, enums as UPPER_SNAKE (SCREENING, CLUB_MANAGER), times in UTC ----
void ConfigureJson(JsonSerializerOptions options)
{
    options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper));
    options.Converters.Add(new UtcDateTimeJsonConverter());
}

builder.Services
    .AddControllers()
    .ConfigureApplicationPartManager(manager =>
    {
        manager.FeatureProviders.Clear();
        manager.FeatureProviders.Add(new DevOnlyControllers(builder.Environment));
    })
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ApiError.FromModelState)
    .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

// ---- Database ----
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required (env ConnectionStrings__DefaultConnection).");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// ---- Services (Controller → Service → DbContext/Infrastructure) ----
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AppTime>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ClubAccessService>();
// T19: every feature sends through EmailDeliveryService (tracking + idempotency), which calls the provider:
// Resend over HTTPS when configured (Render free blocks SMTP), otherwise only a log (and files in Development).
builder.Services.AddScoped<EmailDeliveryService>();
builder.Services.AddScoped<IEmailSender>(provider => provider.GetRequiredService<EmailDeliveryService>());
builder.Services.AddSingleton<EmailContentProtector>();
if (ResendEmailTransport.IsConfigured(builder.Configuration))
{
    builder.Services.AddHttpClient<IEmailTransport, ResendEmailTransport>(client =>
    {
        var baseUrl = builder.Configuration["Email:Resend:BaseUrl"] ?? "https://api.resend.com";
        client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", builder.Configuration["Email:Resend:ApiKey"]);
        client.Timeout = TimeSpan.FromSeconds(15);
    });
}
else
{
    builder.Services.AddSingleton<IEmailTransport, LoggingEmailTransport>();
}
builder.Services.AddScoped<ClubService>();
builder.Services.AddScoped<StaffAccountService>();
builder.Services.AddScoped<ApplicationService>();
builder.Services.AddScoped<StaffPermissionService>();
builder.Services.AddScoped<InterviewSlotService>();
builder.Services.AddScoped<ScreeningService>();
builder.Services.AddScoped<StaffApplicationService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<EvaluationAccess>();
builder.Services.AddScoped<EvaluationService>();
builder.Services.AddScoped<InterviewResultService>();
builder.Services.AddScoped<CampaignStatsService>();
builder.Services.AddScoped<InterviewAssignmentService>();
builder.Services.AddScoped<CampaignService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();

// Staff accounts (ASP.NET Core Identity). The prepared accounts (StaffAccountSeeder) sign in with user name +
// password; Google Sign-In (T5) links an external login and has no password.
builder.Services
    .AddIdentityCore<StaffUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.User.AllowedUserNameCharacters = string.Empty; // any valid character (Google accounts use the Gmail)
        options.Password.RequiredLength = StaffAccountSeeder.MinPasswordLength;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppDbContext>();

// ---- Staff authentication: short-lived JWT that only says who the caller is ----
var jwtOptions = JwtOptions.From(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<JwtTokenService>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = jwtOptions.SigningKey,
            NameClaimType = JwtClaims.Email,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

// ---- CORS (web app is on another origin) ----
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? "http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(origin => origin.TrimEnd('/'))
    .ToArray();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    // Let the browser reuse the preflight answer instead of paying a round trip before each call.
    .SetPreflightMaxAge(TimeSpan.FromHours(2))));

// ---- Response compression (small JSON, low CPU on Render free) ----
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);

// ---- OpenAPI document (/openapi/v1.json, used by openapi-typescript) + Swagger UI ----
builder.Services.AddOpenApi(options =>
{
    // Precise types for openapi-typescript: our UTC DateTime converter hides the type, and the default
    // "number from string" JSON handling would make every int `number | string` in TypeScript.
    options.AddSchemaTransformer((schema, context, _) =>
    {
        var clrType = context.JsonTypeInfo.Type;
        var underlying = Nullable.GetUnderlyingType(clrType);
        var nullable = underlying is not null ? JsonSchemaType.Null : 0;
        var type = underlying ?? clrType;
        if (type == typeof(DateTime))
        {
            schema.Type = JsonSchemaType.String | nullable;
            schema.Format = "date-time";
        }
        else if (type == typeof(int) || type == typeof(long))
        {
            schema.Type = JsonSchemaType.Integer | nullable;
            schema.Pattern = null;
        }
        else if (type == typeof(double) || type == typeof(decimal))
        {
            schema.Type = JsonSchemaType.Number | nullable;
            schema.Pattern = null;
        }

        return Task.CompletedTask;
    });
    options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "ClubPass API";
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Staff JWT (Development: POST /api/dev/login)."
    };
    document.Security ??= [];
    document.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] });
    return Task.CompletedTask;
});
});

var app = builder.Build();

foreach (var warning in ResendEmailTransport.ConfigurationWarnings(app.Configuration))
{
    app.Logger.LogWarning("{EmailConfigurationWarning}", warning);
}

app.UseResponseCompression();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseStatusCodePages(ErrorHandlingMiddleware.WriteEmptyStatusAsync);

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "ClubPass API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", async (AppDbContext db, CancellationToken cancellationToken) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? Results.Ok(new { status = "ok", database = "connected" })
            : Results.Json(new ApiError("DATABASE_UNAVAILABLE", "Không kết nối được PostgreSQL."), statusCode: 503))
    .ExcludeFromDescription();

// Migrations are never applied on startup in production: review them, then run `dotnet ef database update`.
// Demo data is not in any migration: it is added on startup only when Seed:DemoData is true, and the five
// prepared staff accounts only when Seed:StaffAccounts is true (password from env Seed__StaffPassword).
var autoMigrate = app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:AutoMigrate");
var seedDemoData = app.Configuration.GetValue<bool>("Seed:DemoData");
var seedStaffAccounts = StaffAccountSeeder.IsEnabled(app.Configuration);
if (autoMigrate || seedDemoData || seedStaffAccounts)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (autoMigrate)
    {
        await db.Database.MigrateAsync();
    }

    if (seedDemoData)
    {
        await DemoDataSeeder.SeedAsync(db, TimeProvider.System);
    }

    if (seedStaffAccounts)
    {
        await StaffAccountSeeder.SeedAsync(scope.ServiceProvider);
    }
}

app.Run();

public partial class Program;
