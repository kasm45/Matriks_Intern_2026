using System.Threading.RateLimiting;
using CryptoTracker.API.Data;
using CryptoTracker.API.Middleware;
using CryptoTracker.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var isTesting = builder.Environment.IsEnvironment("Testing");

// ── Database ──────────────────────────────────────────────────────
if (!isTesting)
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
}

// ── Auth ──────────────────────────────────────────────────────────
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT Key is not configured.");

// Fail fast rather than silently starting a non-Development deployment with the
// placeholder key that ships in appsettings.json (source-controlled, not a secret).
const string placeholderJwtKey = "CHANGE_THIS_TO_A_LONG_SECRET_KEY_AT_LEAST_32_CHARS";
if (!builder.Environment.IsDevelopment() && !isTesting && jwtKey == placeholderJwtKey)
{
    throw new InvalidOperationException(
        "Jwt:Key is still the placeholder value from appsettings.json. Configure a real " +
        "secret (Jwt__Key environment variable or a secret store) before running outside Development.");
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
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

// ── Alert monitoring ──────────────────────────────────────────────
builder.Services.Configure<AlertMonitoringOptions>(
    builder.Configuration.GetSection(AlertMonitoringOptions.SectionName));

builder.Services.AddHttpClient<IBinancePriceService, BinancePriceService>(client =>
{
    client.BaseAddress = new Uri("https://api.binance.com/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient<IBinanceKlineService, BinanceKlineService>(client =>
{
    client.BaseAddress = new Uri("https://api.binance.com/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient<BinanceTestnetClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHostedService<BotMonitorService>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<IAlertMonitoringProcessor, AlertMonitoringProcessor>();
builder.Services.AddHostedService<AlertMonitorService>();

// ── DI ───────────────────────────────────────────────────────────
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IWatchlistService, WatchlistService>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddScoped<IPortfolioService, PortfolioService>();
builder.Services.AddScoped<IBotService, BotService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IBacktestService, BacktestService>();
builder.Services.AddScoped<IBotAutoTradeExecutor, BotAutoTradeExecutor>();
builder.Services.AddScoped<IBotDebugExecuteService, BotDebugExecuteService>();
builder.Services.AddSingleton<IDebugEndpointAccess, DevelopmentOnlyDebugEndpointAccess>();
builder.Services.Configure<TradingBotOptions>(
    builder.Configuration.GetSection(TradingBotOptions.SectionName));

// ── CORS ─────────────────────────────────────────────────────────
// Allowed origins are configuration-driven (Cors:AllowedOrigins array). Development always
// also allows the Create-React-App dev server so `npm start` keeps working out of the box.
// Fail SAFE: if no origins are configured outside Development, the policy allows zero
// origins (all cross-origin browser requests denied) rather than falling back to
// AllowAnyOrigin. AllowAnyOrigin is never combined with AllowCredentials.
var configuredOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

var corsAllowedOrigins = CorsOriginResolver.Resolve(configuredOrigins, builder.Environment.IsDevelopment());

if (!builder.Environment.IsDevelopment() && !isTesting && corsAllowedOrigins.Length == 0)
{
    builder.Logging.AddConsole();
    Console.Error.WriteLine(
        "WARNING: No Cors:AllowedOrigins configured. All cross-origin browser requests " +
        "will be blocked until this environment's configuration sets Cors:AllowedOrigins.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (corsAllowedOrigins.Length > 0)
        {
            policy.WithOrigins(corsAllowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
        // else: a policy with no origins configured matches no Origin header — deny-by-default.
    });
});

// ── Rate limiting ────────────────────────────────────────────────
// Only the unauthenticated, higher-abuse-risk auth endpoints (login/register/forgot-password/
// reset-password) are limited. Normal authenticated application traffic is untouched.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// ── Health checks ────────────────────────────────────────────────
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(name: "database");

// ── Swagger ──────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "CryptoTracker API",
        Version = "v1",
        Description =
            "Live crypto tracking, technical analysis, virtual (simulated) portfolio trading, " +
            "and an RSI trading bot with backtesting. Binance public REST/WebSocket APIs provide " +
            "market data; Binance Testnet is integrated for authenticated account queries only — " +
            "the trading bot executes against an internal virtual ledger, not real or Testnet orders."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header. Example: 'Bearer {token}'",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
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

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
        c.IncludeXmlComments(xmlPath);
});

var app = builder.Build();

// ── Middleware pipeline ───────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else if (!isTesting)
{
    // Standard ASP.NET Core hardening for non-Development, non-Testing environments.
    // Not enabled in Development so `dotnet run`/Docker-Compose local HTTP workflows keep working.
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Minimal, framework-agnostic security headers. No CSP: this API is consumed by a
// separately-hosted React SPA, and a correct CSP is deployment-specific (depends on the
// final frontend origin/CDN) — see README "Known Limitations" rather than guessing one here.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHealthChecks("/health");

// ── Seed database ─────────────────────────────────────────────────
if (!isTesting)
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();

        var adminSeedOptions = app.Configuration.GetSection("Seed:Admin").Get<AdminSeedOptions>();
        var seedLogger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("DataSeeder");

        await DataSeeder.SeedAsync(db, app.Environment.IsDevelopment(), adminSeedOptions, seedLogger);
    }
}

app.Run();

public partial class Program { }
