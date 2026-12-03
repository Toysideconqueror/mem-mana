using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClubRecruitment.API.Auth;
using ClubRecruitment.API.Common;
using ClubRecruitment.API.Middleware;
using ClubRecruitment.Application;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Infrastructure;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Email;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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

// ---- Layers: API → Application (use cases) → Domain; Infrastructure implements Application's interfaces ----
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// ---- Staff authentication: short-lived JWT that only says who the caller is ----
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
// Same JwtOptions instance that issues tokens (Development without Jwt:Key makes one random key per process).
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtOptions>((options, jwt) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey,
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
// Demo data is not in any migration: it is added on startup only when Seed:DemoData is true.
var autoMigrate = app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:AutoMigrate");
var seedDemoData = app.Configuration.GetValue<bool>("Seed:DemoData");
if (autoMigrate || seedDemoData)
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
}

app.Run();

public partial class Program;
