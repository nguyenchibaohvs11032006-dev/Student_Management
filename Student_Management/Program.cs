using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? builder.Configuration["ConnectionStrings:DefaultConnection"];

if (string.IsNullOrWhiteSpace(connStr))
{
    var appSettingsPath = Path.Combine(builder.Environment.ContentRootPath, "appsettings.json");
    if (File.Exists(appSettingsPath))
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(appSettingsPath));
        if (doc.RootElement.TryGetProperty("ConnectionStrings", out var cs) &&
            cs.TryGetProperty("DefaultConnection", out var dc))
        {
            connStr = dc.GetString();
        }
    }
}

if (string.IsNullOrWhiteSpace(connStr))
    throw new InvalidOperationException($"Không đọc được DefaultConnection. ContentRootPath: {builder.Environment.ContentRootPath}");

// Kết nối SQL Server qua ApplicationDbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connStr));

// Cấu hình Identity (đăng nhập & phân quyền Admin, Lecturer, Student)
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

var app = builder.Build();

await DbInitializer.SeedRolesAndAdminAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program
{
}
