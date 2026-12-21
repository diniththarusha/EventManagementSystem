using EventManagementSystem.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Oracle.ManagedDataAccess.Client;

// Disable configuration file watching (fixes inotify limit issues)
Environment.SetEnvironmentVariable("DOTNET_hostBuilder__reloadConfigOnChange", "false");

var builder = WebApplication.CreateBuilder(args);

// Razor Pages validates antiforgery tokens for unsafe HTTP methods by default.
builder.Services.AddRazorPages();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";

        // Use a __Host- cookie in production; local HTTP development uses a non-prefixed cookie.
        options.Cookie.Name = builder.Environment.IsDevelopment()
            ? "EMS.Auth"
            : "__Host-EMS.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Path = "/";
        options.Cookie.IsEssential = true;

        options.ExpireTimeSpan = TimeSpan.FromHours(4);
        options.SlidingExpiration = true;
    });

builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<AdminAnalyticsService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<NotificationService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// Apply baseline browser security headers to every response.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(self), microphone=(), geolocation=()";

    await next();
});

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

// Container-platform liveness probe: confirms the web process is serving requests.
app.MapGet("/health/live", () => Results.Ok(new { status = "healthy" }))
   .AllowAnonymous();

// Readiness probe: verifies that the configured Oracle database can be reached.
// It deliberately returns no connection details or exception text.
app.MapGet("/health/ready", async (IConfiguration configuration, CancellationToken cancellationToken) =>
{
    var connectionString = configuration.GetConnectionString("OracleTest");
    if (string.IsNullOrWhiteSpace(connectionString))
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

    try
    {
        var csb = new OracleConnectionStringBuilder(connectionString)
        {
            ConnectionTimeout = 5
        };
        await using var connection = new OracleConnection(csb.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new OracleCommand("SELECT 1 FROM dual", connection);
        await command.ExecuteScalarAsync(cancellationToken);
        return Results.Ok(new { status = "ready" });
    }
    catch
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();

app.Run();
