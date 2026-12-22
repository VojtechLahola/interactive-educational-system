using System.Text;
using EduSystem.Web.Components;
using EduSystem.Web.Data;
using EduSystem.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
if (TeacherCommand.IsIn(args))
{
    builder.Logging.ClearProviders();
}

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<ContentSeeder>();
builder.Services.AddScoped<CourseService>();
builder.Services.AddScoped<ProgressService>();
builder.Services.AddScoped<ReadingState>();
builder.Services.AddScoped<TestService>();
builder.Services.AddScoped<PracticeService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<StatisticsService>();
builder.Services.AddScoped<ActivityService>();
builder.Services.AddScoped<NoteService>();
builder.Services.AddScoped<SearchService>();
builder.Services.AddScoped<TeacherService>();
builder.Services.AddScoped<AnswerExport>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.ReturnUrlParameter = "returnUrl";
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    };
});
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(TeacherAccess.Policy, policy => policy.RequireClaim(TeacherAccess.Claim));
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        // The user name is the email, which can hold more characters than Identity allows by default.
        options.User.AllowedUserNameCharacters = "";
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddClaimsPrincipalFactory<UserClaimsFactory>()
    .AddDefaultTokenProviders();
builder.Services.AddSingleton<IEmailSender<ApplicationUser>, LogEmailSender>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();

    var contentFolder = Path.Combine(app.Environment.ContentRootPath, "Content");
    await scope.ServiceProvider.GetRequiredService<ContentSeeder>().SeedAsync(contentFolder);

    if (TeacherCommand.IsIn(args))
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var isDone = await new TeacherCommand(users, Console.Out).RunAsync(args);
        Environment.ExitCode = isDone ? 0 : 1;
        return;
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.Use((context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    return next();
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapGet("/", () => TypedResults.LocalRedirect("/learn"));
// Reading the form makes the framework check the antiforgery token.
app.MapPost("/logout", async (SignInManager<ApplicationUser> signInManager, IFormCollection _) =>
{
    await signInManager.SignOutAsync();
    return TypedResults.LocalRedirect("/login");
});
app.MapGet("/search", async (string? q, SearchService search) => TypedResults.Ok(await search.SearchAsync(q ?? "")))
    .RequireAuthorization();
app.MapGet("/teacher/export.csv", async (AnswerExport export, HttpContext context) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return TypedResults.File(Encoding.UTF8.GetBytes(await export.CreateCsvAsync()), "text/csv; charset=utf-8", "test-answers.csv");
}).RequireAuthorization(TeacherAccess.Policy);
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = "'none'");

app.Run();
