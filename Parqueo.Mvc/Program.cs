using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Parqueo.Data;
using Parqueo.Mvc.Data;
using Parqueo.Repositories;
using AutomovilModel = global::Parqueo.Automovil;
using ParqueoModel = global::Parqueo.Parqueo;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Services.AddControllersWithViews();

var connectionString = builder.Configuration.GetConnectionString("Parqueo")
    ?? throw new InvalidOperationException(
        "Configure ConnectionStrings:Parqueo mediante User Secrets antes de iniciar el MVC.");
builder.Services.AddDbContext<ParqueoIdentityDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddDbContext<ParqueoDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ParqueoIdentityDbContext>()
    .AddDefaultTokenProviders();

var automobileStorage = ReadStorageMode(builder.Configuration, "Automoviles");
var parkingStorage = ReadStorageMode(builder.Configuration, "Parqueos");
var incomeStorage = ReadStorageMode(builder.Configuration, "Ingresos");

builder.Services.AddScoped<IAutomovilRepository>(services =>
    automobileStorage == "json"
        ? new AutomovilJsonRepository()
        : new AutomovilEfRepository(services.GetRequiredService<ParqueoDbContext>()));
builder.Services.AddScoped<IParqueoRepository>(services =>
    parkingStorage == "json"
        ? new ParqueoJsonRepository()
        : new ParqueoEfRepository(services.GetRequiredService<ParqueoDbContext>()));
builder.Services.AddScoped<IRepository<AutomovilModel>>(services =>
    services.GetRequiredService<IAutomovilRepository>());
builder.Services.AddScoped<IRepository<ParqueoModel>>(services =>
    services.GetRequiredService<IParqueoRepository>());
builder.Services.AddScoped<IIngresoAutomovilRepository>(services =>
    incomeStorage == "json"
        ? new IngresoAutomovilJsonRepository(
            services.GetRequiredService<IRepository<AutomovilModel>>(),
            services.GetRequiredService<IRepository<ParqueoModel>>())
        : new IngresoAutomovilEfRepository(services.GetRequiredService<ParqueoDbContext>()));

var keyDirectory = builder.Configuration["DataProtection:KeyDirectory"]
    ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Parqueo",
        "DataProtection");
Directory.CreateDirectory(keyDirectory);
var dataProtectionBuilder = builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
    .SetApplicationName("Parqueo");
if (OperatingSystem.IsWindows())
{
    dataProtectionBuilder.ProtectKeysWithDpapi();
}

var googleClientId = builder.Configuration["Authentication:Google:ClientId"]
    ?? throw new InvalidOperationException(
        "Configure Authentication:Google:ClientId mediante User Secrets.");
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]
    ?? throw new InvalidOperationException(
        "Configure Authentication:Google:ClientSecret mediante User Secrets.");
builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.ClaimActions.MapJsonKey("email_verified", "verified_email");
    });
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = ".Parqueo.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
    options.LoginPath = "/cuenta/ingresar";
    options.AccessDeniedPath = "/cuenta/denegado";
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Monitoreo/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => Results.Redirect("/monitoreo"));
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Monitoreo}/{action=Index}/{id?}");

app.Run();

static string ReadStorageMode(IConfiguration configuration, string repositoryName)
{
    var configurationKey = $"Storage:{repositoryName}";
    var mode = configuration[configurationKey]?.Trim().ToLowerInvariant();
    return mode switch
    {
        "json" or "postgres" => mode,
        null => throw new InvalidOperationException(
            $"Configure {configurationKey} con json o postgres."),
        _ => throw new InvalidOperationException(
            $"Modo inválido para {configurationKey}: {mode}. Usa json o postgres.")
    };
}
