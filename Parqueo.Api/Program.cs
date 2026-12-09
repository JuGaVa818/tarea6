using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Parqueo.Data;
using Parqueo.Repositories;
using Parqueo.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Services.AddControllers();
builder.Services.AddSignalR();
var mvcOrigins = builder.Configuration
    .GetSection("Cors:MvcOrigins")
    .Get<string[]>() ?? ["http://localhost:5180", "https://localhost:7180"];
builder.Services.AddCors(options => options.AddPolicy("Mvc", policy =>
    policy.WithOrigins(mvcOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));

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
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.Cookie.Name = ".Parqueo.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;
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
builder.Services.AddAuthorization();

var connectionString = builder.Configuration.GetConnectionString("Parqueo")
    ?? throw new InvalidOperationException(
        "Configure ConnectionStrings:Parqueo mediante User Secrets antes de iniciar la API.");

builder.Services.AddDbContext<ParqueoDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddScoped<IIngresoAutomovilRepository, IngresoAutomovilEfRepository>();
builder.Services.AddScoped<IParqueoRepository, ParqueoEfRepository>();

var app = builder.Build();

app.UseCors("Mvc");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<MonitoreoHub>("/hubs/monitoreo").RequireCors("Mvc");
app.Run();

public partial class Program;
