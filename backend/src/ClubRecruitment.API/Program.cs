using System.IO.Compression;
using System.Text;
using System.Text.Json.Serialization;
using ClubRecruitment.API.Configuration;
using ClubRecruitment.API.Middleware;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();
var jwtOptions = builder.Services.AddClubRecruitmentServices(builder.Configuration, builder.Environment);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            RoleClaimType = "role",
            NameClaimType = "sub"
        };

        // A token keeps the role/club it was issued with for hours. Reject it as soon as an Admin
        // changes the user's role or club (or deletes the user), so old permissions cannot be reused.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var checker = new TokenUserStateChecker(context.HttpContext.RequestServices.GetRequiredService<AppDbContext>());
                if (context.Principal is null
                    || !await checker.IsCurrentAsync(context.Principal, context.HttpContext.RequestAborted))
                {
                    context.Fail(TokenUserStateChecker.StaleTokenMessage);
                }
            }
        };
    });

builder.Services.AddAuthorization();

var rawOrigins = builder.Configuration["Cors:AllowedOrigins"];
var allowedOrigins = (string.IsNullOrWhiteSpace(rawOrigins) ? "http://localhost:3000" : rawOrigins)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(origin => origin.TrimEnd('/'))
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("ClubPassCors", policy =>
    {
        if (allowedOrigins.Contains("*"))
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }

        // The web app is on another origin, so every authenticated call needs a CORS preflight.
        // Let the browser reuse the preflight answer (Chromium caps this at 2 hours) instead of
        // paying an extra round trip before each request.
        policy.SetPreflightMaxAge(TimeSpan.FromHours(2));
    });
});

// Compress JSON responses (Brotli, then gzip). Fastest level: small payloads, low CPU on the free plan.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

var app = builder.Build();

app.UseResponseCompression();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("ClubPassCors");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    var dbReachable = await db.Database.CanConnectAsync(ct);
    return dbReachable
        ? Results.Ok(new { status = "ok", database = "connected" })
        : Results.Problem("Database is unreachable.", statusCode: StatusCodes.Status503ServiceUnavailable);
});

if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db, hasher);
}

app.Run();

public partial class Program;
