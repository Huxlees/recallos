using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;
using RecallOS.Api.Features;

if (args is ["--health-probe", var healthUrl])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
    try
    {
        using var response = await client.GetAsync(healthUrl);
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
    {
        Environment.ExitCode = 1;
    }
    return;
}

var builder = WebApplication.CreateBuilder(args);
var demoMode = builder.Configuration.GetValue<bool>("RecallOS:DemoMode");
var workerEnabled = builder.Configuration.GetValue("RecallOS:EnableWorker", true);
var loginBurst = demoMode && builder.Configuration.GetValue<bool>("RecallOS:BrowserTestMode") ? 120 : 30;
var connection = builder.Configuration.GetConnectionString("RecallOS")
    ?? throw new InvalidOperationException("Configure the RecallOS database connection.");
var postgres = builder.Configuration["RecallOS:DatabaseProvider"] == "Postgres";
builder.Services.AddScoped<ClinicScope>();
if (postgres)
{
    builder.Services.AddDbContext<PostgresRecallDb>(options => options.UseNpgsql(connection));
    builder.Services.AddScoped<RecallDb>(services => services.GetRequiredService<PostgresRecallDb>());
}
else
{
    builder.Services.AddDbContext<SqliteRecallDb>(options => options.UseSqlite(connection));
    builder.Services.AddScoped<RecallDb>(services => services.GetRequiredService<SqliteRecallDb>());
}
var identity = builder.Services.AddIdentity<Staff, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<RecallDb>().AddDefaultTokenProviders();
if (!demoMode)
    identity.AddUserValidator<NonDemoStaffValidator>().AddPasswordValidator<NonDemoStaffValidator>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "recallos.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = demoMode ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
builder.Services.AddAuthorization();
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("RecallOS");
if (builder.Configuration["RecallOS:KeyDirectory"] is { Length: > 0 } keyDirectory)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
else if (demoMode)
    dataProtection.UseEphemeralDataProtectionProvider();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-Recall-CSRF";
    options.Cookie.Name = "recallos.csrf";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = demoMode ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BaselineClassifier>();
builder.Services.AddSingleton<IReplyClassifier, ValidatedReplyClassifier>();
builder.Services.AddSingleton<ICommunicationAdapter, LocalCommunicationAdapter>();
builder.Services.AddSingleton(provider => new WorkerStatus(provider.GetRequiredService<TimeProvider>(), workerEnabled));
builder.Services.AddScoped<RecoveryService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", request => RateLimitPartition.GetFixedWindowLimiter(
        request.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = loginBurst, Window = TimeSpan.FromMinutes(1) }));
});
if (workerEnabled)
    builder.Services.AddHostedService<RecoveryWorker>();

var app = builder.Build();
await using (var initialization = app.Services.CreateAsyncScope())
{
    var db = initialization.ServiceProvider.GetRequiredService<RecallDb>();
    await db.Database.MigrateAsync();
    if (demoMode)
        await DemoData.SeedAsync(db, initialization.ServiceProvider.GetRequiredService<UserManager<Staff>>(),
            initialization.ServiceProvider.GetRequiredService<TimeProvider>(), CancellationToken.None);
    else if (await db.Clinics.AnyAsync(item => item.Id == DemoData.MainClinicId || item.Id == DemoData.OtherClinicId))
    {
        Console.Error.WriteLine("Enable demo mode or configure a separate database. This database contains seeded demonstration accounts.");
        Environment.ExitCode = 1;
        return;
    }
}

app.Use(async (context, next) =>
{
    var requestId = context.TraceIdentifier;
    context.Response.Headers["X-Request-ID"] = requestId;
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:";
    if (context.Request.Path.StartsWithSegments("/api"))
        context.Response.Headers.CacheControl = "no-store";

    try
    {
        await next(context);
    }
    catch (DomainError error)
    {
        await Results.Problem(error.Message, statusCode: error.Status).ExecuteAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        await Results.Problem("The session token expired. Refresh and try again.", statusCode: 400).ExecuteAsync(context);
    }
    catch (DbUpdateConcurrencyException)
    {
        await Results.Conflict(new { detail = "This record changed. Refresh and retry your action." }).ExecuteAsync(context);
    }
    catch (DbUpdateException error)
    {
        app.Logger.LogWarning("Database update failure {Type} for request {RequestId}", error.InnerException?.GetType().Name, requestId);
        await Results.Conflict(new { detail = "The database rejected the update. Refresh and retry." }).ExecuteAsync(context);
    }
    catch (BadHttpRequestException error)
    {
        await Results.Problem("The request was invalid.", statusCode: error.StatusCode).ExecuteAsync(context);
    }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
    {
        // The client disconnected.
    }
    catch (Exception error)
    {
        app.Logger.LogError("Request {RequestId} failed with {Type}", requestId, error.GetType().Name);
        if (!context.Response.HasStarted)
            await Results.Problem("An unexpected error occurred.", statusCode: 500).ExecuteAsync(context);
    }
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var staff = await context.RequestServices.GetRequiredService<UserManager<Staff>>().GetUserAsync(context.User);
        if (staff is null || !staff.Enabled || staff.ClinicId == Guid.Empty || (!demoMode && DemoData.IsFixtureEmail(staff.Email)))
        {
            await context.RequestServices.GetRequiredService<SignInManager<Staff>>().SignOutAsync();
            context.Response.StatusCode = 401;
            return;
        }
        context.RequestServices.GetRequiredService<ClinicScope>().Id = staff.ClinicId;
        context.Items[StaffSession.Key] = staff;
    }
    await next(context);
});
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api") &&
        (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method) ||
         HttpMethods.IsPatch(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method)))
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
    await next(context);
});

app.MapGet("/health/live", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/health/ready", async (RecallDb db, WorkerStatus worker, CancellationToken token) =>
{
    var database = await db.Database.CanConnectAsync(token);
    var ready = database && (!workerEnabled || worker.IsHealthy);
    return Results.Json(new { status = ready ? "ready" : "degraded", database, worker = worker.Status },
        statusCode: ready ? 200 : 503);
});
app.MapOpenApi().RequireAuthorization();

var api = app.MapGroup("/api");
api.MapGet("/auth/csrf", (HttpContext context, IAntiforgery tokens) => new { token = tokens.GetAndStoreTokens(context).RequestToken });
api.MapGet("/config", () => new { demoMode, classifier = BaselineClassifier.Version });
api.MapPost("/auth/login", async (LoginForm form, UserManager<Staff> users, SignInManager<Staff> login) =>
{
    var email = Rules.Text(form.Email, "Email", 254);
    var password = Rules.Text(form.Password, "Password", 256);
    var staff = !demoMode && (DemoData.IsFixtureEmail(email) || password == DemoData.DefaultPassword)
        ? null : await users.FindByEmailAsync(email);
    var result = staff is { Enabled: true } ? await login.PasswordSignInAsync(staff, password, false, true) : null;
    if (result?.Succeeded != true)
        return Results.Problem("The email or password was not accepted.", statusCode: 401);
    return Results.Ok(new { authenticated = true });
}).RequireRateLimiting("login");

var secured = api.MapGroup("").RequireAuthorization();
secured.MapGet("/session", async (HttpContext context, RecallDb db, IAntiforgery tokens, CancellationToken token) =>
{
    var account = StaffSession.From(context).Account;
    var clinic = await db.Clinics.SingleAsync(item => item.Id == account.ClinicId, token);
    return new
    {
        account.Id, account.DisplayName, account.Email, account.ClinicRole, clinic = clinic.Name, timeZone = Rules.BrowserTimeZone(clinic.TimeZone),
        demoMode, canCoordinate = StaffRoles.CanCoordinate(account.ClinicRole), canAdmin = StaffRoles.CanAdmin(account.ClinicRole),
        canVerify = StaffRoles.CanVerify(account.ClinicRole), canSchedule = StaffRoles.CanSchedule(account.ClinicRole),
        csrf = tokens.GetAndStoreTokens(context).RequestToken
    };
});
secured.MapPost("/auth/logout", async (SignInManager<Staff> login, UserManager<Staff> users, HttpContext context,
    RecallDb db, RecoveryService recovery, CancellationToken token) =>
{
    var staff = StaffSession.From(context);
    await using var transaction = await db.Database.BeginTransactionAsync(token);
    var revoked = await users.UpdateSecurityStampAsync(staff.Account);
    if (!revoked.Succeeded)
        throw new DomainError("Could not revoke the staff sessions. Try signing out again.", 409);
    recovery.Audit(staff.ClinicId, null, staff.Name, staff.CorrelationId, "Staff signed out", staff.Id, "Existing staff sessions revoked.");
    await db.SaveChangesAsync(token);
    await transaction.CommitAsync(token);
    await login.SignOutAsync();
    return Results.NoContent();
});
secured.MapPost("/auth/password", async (PasswordForm form, UserManager<Staff> users, SignInManager<Staff> login, HttpContext context) =>
{
    var account = StaffSession.From(context).Account;
    var result = await users.ChangePasswordAsync(account, Rules.Text(form.Current, "Current password", 256),
        Rules.Text(form.NewPassword, "New password", 256));
    if (!result.Succeeded)
        throw new DomainError(string.Join(" ", result.Errors.Select(error => error.Description)));
    await login.RefreshSignInAsync(account);
    return Results.NoContent();
});
CaseEndpoints.Map(secured);
OperationsEndpoints.Map(secured, demoMode);

app.Map("/api/{**unknown}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
app.Run();

public sealed record LoginForm(string Email, string Password);
public sealed record PasswordForm(string Current, string NewPassword);
public partial class Program;
