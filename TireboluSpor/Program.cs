using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Models;
using TireboluSpor.Services;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

var cs = builder.Configuration.GetConnectionString("Default")!;
builder.Services.AddDbContext<AppDbContext>(o => o.UseMySql(cs, ServerVersion.AutoDetect(cs)));

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Denied";

        // Her istekte rol/aktiflik veritabanından kontrol edilir.
        // Yetkisi alınan veya pasife çekilen kullanıcı hemen etkilenir.
        o.Events.OnValidatePrincipal = async ctx =>
        {
            var idStr = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var rol = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            User? u = null;
            if (int.TryParse(idStr, out var id))
                u = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

            if (u == null || !u.AktifMi || u.Rol != rol)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddScoped<AuditService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<EmailService>();
builder.Services.AddHttpClient<WeatherService>(c => c.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddHostedService<AppointmentAutomationService>();

var app = builder.Build();

// İlk çalıştırmada admin yoksa oluştur (giriş yaptıktan sonra şifreyi değiştirin)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Users.Any())
    {
        db.Users.Add(new User
        {
            AdSoyad = "Sistem Yöneticisi",
            Email = "admin@tirebolu.local",
            SifreHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
            Rol = "admin"
        });
        db.SaveChanges();
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();