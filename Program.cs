using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using ValidusWeb.Data;

var builder = WebApplication.CreateBuilder(args);


// MVC + Newtonsoft
builder.Services.AddControllersWithViews()
    .AddNewtonsoftJson(opts =>
    {
        opts.SerializerSettings.NullValueHandling = NullValueHandling.Ignore;
        opts.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
    });

// DbContext - TEK kayıt (logging ve sensitive data log kapalı)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Basit uygulama logları (istersen Debug'ı da kaldırdım)
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// HTTPS redirect
builder.Services.AddHttpsRedirection(options =>
{
    options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
    options.HttpsPort = builder.Environment.IsDevelopment() ? 44328 : 443;
});

// Intellivus HttpClient
builder.Services.AddHttpClient("Intellivus", c =>
{
    var baseUrl = builder.Configuration["Intellivus:ApiBaseUrl"]
               ?? builder.Configuration["Intellivus:BaseUrl"];
    if (!string.IsNullOrWhiteSpace(baseUrl))
        c.BaseAddress = new Uri(baseUrl);
    c.Timeout = TimeSpan.FromSeconds(60);
});

// Session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o =>
{
    o.IdleTimeout = TimeSpan.FromMinutes(60);
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;
});

builder.Services.AddScoped<ValidusWeb.Filters.AdminOnlyAttribute>();

// SignalR
builder.Services.AddSignalR();

// CORS (appsettings.* -> AllowedOrigins)
var allowed = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o =>
{
    o.AddPolicy("AppCors", p => p
        .WithOrigins(allowed)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

// Auth
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.SlidingExpiration = true;
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    options.AddPolicy("UserOnly", policy => policy.RequireRole("User"));
});

var app = builder.Build();
app.Use(async (ctx, next) =>
{
    Console.WriteLine($"REQ {ctx.Request.Method} {ctx.Request.Path}");
    await next();
    Console.WriteLine($"RESP {ctx.Response.StatusCode} started={ctx.Response.HasStarted}");
});
//Hata sayfası
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
app.UseHsts();
}
//app.UseDeveloperExceptionPage();
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
// CORS -> endpointlerden önce
app.UseCors("AppCors");

// Session
app.UseSession();



// Dinamik yanıtlara no-cache
app.Use(async (context, next) =>
{
    context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
    context.Response.Headers["Pragma"] = "no-cache";
    context.Response.Headers["Expires"] = "0";
    await next();
});

// SignalR Hub
app.MapHub<ValidusWeb.Hubs.DocumentHub>("/hubs/document").RequireCors("AppCors");

// API Controller'lar
app.MapControllers();
app.MapGet("/__ping", () => Results.Content("pong-iis", "text/plain"));
// MVC default route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
