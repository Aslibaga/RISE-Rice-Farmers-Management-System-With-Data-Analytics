using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RISE.API.Data;
using RISE.API.Models;
using RISE.API.Services;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// SQL Server Database Connection
var dbConnection = Environment.GetEnvironmentVariable("RISE_DB_CONNECTION")
    ?? builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<RiseDbContext>(options =>
    options.UseSqlServer(dbConnection));

// JWT Authentication -- secrets come from configuration/environment, never from hard-coded fallback.
var jwtKey = builder.Configuration["Jwt:Key"];
var placeholderKey = "RISE_Default_Secret_Key_Must_Be_Changed_In_Production_2026";
if (string.IsNullOrWhiteSpace(jwtKey))
    throw new InvalidOperationException("Jwt:Key is not configured. Set the Jwt__Key environment variable.");
if (!builder.Environment.IsDevelopment() &&
    (string.Equals(jwtKey, placeholderKey, StringComparison.Ordinal) || jwtKey.Length < 32))
    throw new InvalidOperationException("A strong, non-default Jwt__Key must be configured outside Development.");
if (builder.Environment.IsDevelopment() && string.Equals(jwtKey, placeholderKey, StringComparison.Ordinal))
    Console.WriteLine("WARNING: Using the development JWT key. Set Jwt__Key before deployment.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "RISE",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "RISE-Frontend",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(2)
        };
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                if (context.Exception.GetType() == typeof(SecurityTokenExpiredException))
                {
                    context.Response.Headers.Append("Token-Expired", "true");
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Administrator"));
    options.AddPolicy("OfficerOrAdmin", policy => policy.RequireRole("DA Officer", "Administrator"));
    options.AddPolicy("AnyAuthenticated", policy => policy.RequireAuthenticatedUser());
});

// Controllers
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

// Custom services
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<RISE.API.Services.NotificationService>();
builder.Services.AddSingleton<RISE.API.Services.LoginRateLimiter>();
builder.Services.AddScoped<RISE.API.Services.IEmailSender, RISE.API.Services.EmailSenderService>();

// CORS Configuration
builder.Services.AddCors(options =>
{
    var configured = Environment.GetEnvironmentVariable("RISE_CORS_ORIGINS");
    var origins = string.IsNullOrWhiteSpace(configured)
        ? new[]
        {
            "http://localhost:5500", "http://127.0.0.1:5500",
            "http://localhost:5501", "http://127.0.0.1:5501",
            "http://localhost:5502", "http://127.0.0.1:5502",
            "http://localhost:5503", "http://127.0.0.1:5503"
        }
        : configured.Split(';', ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    options.AddPolicy("FrontendDevelopment", policy =>
        policy.WithOrigins(origins.Append("null").ToArray()) // "null" = Electron file:// origin
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
    );
});

// OpenAPI
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<RiseDbContext>();
    dbContext.Database.Migrate();
    SeedDatabase(scope.ServiceProvider);
}

// Configure HTTP Request Pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Correlation id + centralized exception handling with structured logs.
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault()
        ?? Guid.NewGuid().ToString("N");
    context.Response.Headers["X-Correlation-Id"] = correlationId;
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
    using (logger.BeginScope(new Dictionary<string, object>
    {
        ["CorrelationId"] = correlationId,
        ["Method"] = context.Request.Method,
        ["Path"] = context.Request.Path.Value ?? ""
    }))
    {
        try
        {
            await next();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
            if (!context.Response.HasStarted)
            {
                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Unexpected error",
                    detail = "The request could not be completed. Contact the administrator with the correlation id.",
                    correlationId
                });
            }
        }
    }
});

// CORS must run before controller endpoints.
app.UseCors("FrontendDevelopment");

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

// Automated audit trail for mutating requests
app.Use(async (context, next) =>
{
    await next();
    var method = context.Request.Method;
    if (method == "GET" || context.Response.StatusCode >= 400) return;
    var path = context.Request.Path.Value ?? "";
    if (path.StartsWith("/uploads")) return;
    using var scope = context.RequestServices.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<RiseDbContext>();
    var userIdClaim = context.User.FindFirst("userId")?.Value ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    int? userId = int.TryParse(userIdClaim, out var uid) ? uid : null;
    db.AuditLogs.Add(new RISE.API.Models.AuditLog
    {
        UserId = userId,
        Action = method,
        EntityName = path,
        EntityId = null,
        OccurredAtUtc = DateTime.UtcNow,
        IpAddress = context.Connection.RemoteIpAddress?.ToString()
    });
    await db.SaveChangesAsync();
});

app.MapControllers();

app.Run();

static void SeedDatabase(IServiceProvider serviceProvider)
{
    using var scope = serviceProvider.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<RiseDbContext>();
    var passwordService = scope.ServiceProvider.GetRequiredService<IPasswordService>();

    // Ensure Administrator role exists
    var adminRole = context.Roles.FirstOrDefault(r => r.Name == "Administrator");
    if (adminRole is null)
    {
        adminRole = new Role { Name = "Administrator", Description = "Full system access" };
        context.Roles.Add(adminRole);
        context.SaveChanges();
    }

    // Ensure DA Officer role exists
    var officerRole = context.Roles.FirstOrDefault(r => r.Name == "DA Officer");
    if (officerRole is null)
    {
        officerRole = new Role { Name = "DA Officer", Description = "Department of Agriculture officer" };
        context.Roles.Add(officerRole);
        context.SaveChanges();
    }

    // No supplies are seeded. Each account adds its own supplies through Supply Management.
    // No fixed default password. Bootstrap from RISE_ADMIN_PASSWORD, otherwise generate one once.
    var configuredAdminPassword = Environment.GetEnvironmentVariable("RISE_ADMIN_PASSWORD");
    var admin = context.Users
        .FirstOrDefault(u => u.UserRoles.Any(ur => ur.Role.Name == "Administrator"));
    if (admin is null)
    {
        var bootstrapPassword = configuredAdminPassword ?? Guid.NewGuid().ToString("N")[..16];
        admin = new User
        {
            UserName = "admin",
            Email = "admin@rise.gov.ph",
            DisplayName = "System Administrator",
            PasswordHash = passwordService.HashPassword(bootstrapPassword),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        context.Users.Add(admin);
        context.SaveChanges();
        context.UserRoles.Add(new UserRole { UserId = admin.UserId, RoleId = adminRole.RoleId, AssignedAtUtc = DateTime.UtcNow });
        context.SaveChanges();
        if (configuredAdminPassword is null)
            Console.WriteLine($"BOOTSTRAP ADMIN PASSWORD (save it now): {bootstrapPassword}");
    }
    else if (passwordService.VerifyPassword("Admin@123", admin.PasswordHash))
    {
        // Upgrade any legacy default-password administrator.
        var replacement = configuredAdminPassword ?? Guid.NewGuid().ToString("N")[..16];
        admin.PasswordHash = passwordService.HashPassword(replacement);
        context.SaveChanges();
        if (configuredAdminPassword is null)
            Console.WriteLine($"LEGACY ADMIN PASSWORD REPLACED (save it now): {replacement}");
        else
            Console.WriteLine("Administrator password updated from RISE_ADMIN_PASSWORD.");
    }

    // Assign any legacy/seeded records to the administrator account.
    var adminId = context.Users
        .Where(u => u.UserRoles.Any(ur => ur.Role.Name == "Administrator"))
        .Select(u => u.UserId).FirstOrDefault();
    if (adminId > 0)
    {
        context.Farmers.Where(f => f.OwnerUserId == 0).ExecuteUpdate(f => f.SetProperty(x => x.OwnerUserId, adminId));
        context.Supplies.Where(s => s.OwnerUserId == 0).ExecuteUpdate(s => s.SetProperty(x => x.OwnerUserId, adminId));
        context.SupplyCategories.Where(c => c.OwnerUserId == 0).ExecuteUpdate(c => c.SetProperty(x => x.OwnerUserId, adminId));
    }
}
