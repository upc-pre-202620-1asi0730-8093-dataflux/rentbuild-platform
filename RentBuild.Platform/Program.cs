using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RentBuild.Platform.Iam.Infrastructure.Tokens.Jwt.Services;
using RentBuild.Platform.Iam.Domain.Repositories;
using RentBuild.Platform.Shared.Infrastructure.Configuration;
using RentBuild.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using RentBuild.Platform.Shared.Infrastructure.Pipeline;
using RentBuild.Platform.Shared.Interfaces.Rest;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddBoundedContexts();
builder.Services.AddOpenApi(options => options.AddOperationTransformer<ResponsesTransformer>());
// The hosting proxy terminates TLS; only the scheme is taken from it, so the OpenAPI document publishes https URLs.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = null;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "data"));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "data", "keys")));
builder.Services.AddDbContext<AppDbContext>((services, options) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var provider = configuration["Database:Provider"] ?? "Sqlite";
    var connection = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=data/rentbuild.db";
    if (provider.Equals("MySql", StringComparison.OrdinalIgnoreCase))
        options.UseMySQL(connection);
    else if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connection);
    else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        var sqlite = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connection);
        if (!Path.IsPathRooted(sqlite.DataSource) && sqlite.DataSource != ":memory:")
            sqlite.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqlite.DataSource);
        options.UseSqlite(sqlite.ToString());
    }
    else
        throw new InvalidOperationException("Supported database providers: Sqlite, MySql, Postgres");
});
var key = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(key))
{
    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
        throw new InvalidOperationException("Configure Jwt__Key with at least 32 random characters");
    if (builder.Environment.IsEnvironment("Testing"))
        key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    else
    {
        var path = Path.Combine(builder.Environment.ContentRootPath, "data", ".dev-jwt-key");
        if (!File.Exists(path))
            File.WriteAllText(path, Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        key = File.ReadAllText(path);
    }
}
if (Encoding.UTF8.GetByteCount(key) < 32) throw new InvalidOperationException("Jwt key must be at least 32 bytes");
var jwt = new JwtSettings(key, builder.Configuration["Jwt:Issuer"] ?? "RentBuild", builder.Configuration["Jwt:Audience"] ?? "RentBuild.WebApp");
builder.Services.AddSingleton(jwt);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new()
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(15)
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var services = context.HttpContext.RequestServices;
            var id = int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : 0;
            var user = await services.GetRequiredService<IUserRepository>().FindByIdAsNoTrackingAsync(id);
            var verification = services.GetRequiredService<RentBuild.Platform.Iam.Application.Internal.OutboundServices.IEmailVerification>();
            if (user is null || user.Status != "active" || context.Principal?.FindFirstValue("tokenVersion") != user.TokenVersion.ToString()
                || verification.Required && !await verification.IsVerified(id))
                context.Fail("Account or token is no longer active");
        }
    };
});
builder.Services.AddAuthorization();
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://127.0.0.1:5173", "http://localhost:5173"];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader()));
var app = builder.Build();
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
// API documentation: OpenAPI at /openapi/v1.json and Scalar at /scalar/v1.
// Enabled by default so the deployed API exposes its contract; set Documentation:Enabled=false to hide it.
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing") || builder.Configuration.GetValue("Documentation:Enabled", true))
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (builder.Configuration.GetValue("Database:InitializeSchema", false))
        await db.Database.EnsureCreatedAsync();
    await RentBuild.Platform.Shared.Infrastructure.Notifications.NotificationSchema.EnsureAsync(db);
    await RentBuild.Platform.Shared.Infrastructure.Integrations.IntegrationSchema.EnsureAsync(db);
    await DatabaseSeeder.Seed(db);
}
app.MapGet("/health", () => Results.Ok(new { status = "ok", application = "RentBuild.Platform" })).AllowAnonymous();
app.MapControllers();
app.Run();
public partial class Program;
