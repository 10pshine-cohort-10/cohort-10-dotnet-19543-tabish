using System.Data.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Events;
using TaskManagement.Api.Auth;
using TaskManagement.Api.Data;
using TaskManagement.Api.Models;
using TaskManagement.Api.Services;

var builder = WebApplication.CreateBuilder(args);

const int retainedLogFileCount = 7;
builder.Services.AddSerilog(configuration => configuration
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    // Framework database and authentication errors can contain sensitive values.
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Fatal)
    .MinimumLevel.Override("Microsoft.AspNetCore.Authentication", LogEventLevel.Fatal)
    .Enrich.FromLogContext()
    .WriteTo.Async(sinks => sinks.Console().WriteTo.File(
        Path.Combine(builder.Environment.ContentRootPath, "logs", "app-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: retainedLogFileCount), blockWhenFull: true));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'DefaultConnection' is required.");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<TaskService>();
builder.Services.AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();

JwtSettings jwt;
try
{
    jwt = JwtSettings.Load(builder.Configuration);
}
catch (InvalidOperationException exception)
{
    // Console writers are synchronous, so run this failure-path write on a worker thread.
    await Task.Run(() => Console.Error.WriteLine(exception.Message));
    Environment.ExitCode = 1;
    return;
}
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.SigningKey,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirst("sub")?.Value;
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                if (string.IsNullOrWhiteSpace(userId)
                    || !await db.Users.AnyAsync(user => user.Id == userId && !user.IsDeleted,
                        context.HttpContext.RequestAborted))
                {
                    context.Fail("Account is unavailable.");
                }
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options => options.AddPolicy("FrontendDevelopment", policy =>
        policy.WithOrigins("http://localhost:5173")
            .WithMethods("GET", "POST", "PUT", "DELETE")
            .WithHeaders("Content-Type", "Authorization")));
}

await using var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    SuppressDiagnosticsCallback = _ => true,
    ExceptionHandler = async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        app.Logger.LogError("Unexpected application error {ExceptionType}. Trace ID: {TraceId}",
            exception?.GetType().FullName ?? "Unknown", context.TraceIdentifier);
        await Results.Problem("The request could not be completed. Please try again later.",
            statusCode: StatusCodes.Status500InternalServerError,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier })
            .ExecuteAsync(context);
    }
});
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
if (app.Environment.IsDevelopment())
{
    app.UseCors("FrontendDevelopment");
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { status = "Healthy" }));

try
{
    await using var scope = app.Services.CreateAsyncScope();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
}
catch (InvalidOperationException exception)
{
    app.Logger.LogError("Identity setup failed: {Message}", exception.Message);
    Environment.ExitCode = 1;
    return;
}
catch (DbException)
{
    app.Logger.LogError("Identity setup failed. Check SQL Server access and apply the database migrations.");
    Environment.ExitCode = 1;
    return;
}
catch (DbUpdateException)
{
    app.Logger.LogError("Identity setup could not save account or role changes. Check the database and retry.");
    Environment.ExitCode = 1;
    return;
}

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("Application started in {Environment}", app.Environment.EnvironmentName));

await app.RunAsync();

public partial class Program { }
