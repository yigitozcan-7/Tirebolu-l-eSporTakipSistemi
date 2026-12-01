using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Models;
using TireboluSpor.Services;

namespace TireboluSpor.Controllers;

[AutoValidateAntiforgeryToken]
public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;

    public AccountController(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Login(string? email, string? sifre, string? returnUrl = null)
    {
        email = (email ?? "").Trim();
        var u = await _db.Users.FirstOrDefaultAsync(x => x.Email == email);

        if (u == null || !u.AktifMi || !SifreDogruMu(sifre, u.SifreHash))
        {
            await _audit.LogAsync(null, "auth", "Başarısız giriş", email);
            ViewBag.Hata = "E-posta veya şifre hatalı.";
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        await GirisYap(u);
        await _audit.LogAsync(u.Id, "auth", "Giriş");

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    public async Task<IActionResult> Register(string? adSoyad, string? email, string? sifre, string? sifre2)
    {
        adSoyad = (adSoyad ?? "").Trim();
        email = (email ?? "").Trim();

        string? hata = null;
        if (adSoyad.Length < 3) hata = "Ad soyad en az 3 karakter olmalı.";
        else if (!email.Contains('@') || email.Length > 120) hata = "Geçerli bir e-posta girin.";
        else if ((sifre ?? "").Length < 6) hata = "Şifre en az 6 karakter olmalı.";
        else if (sifre != sifre2) hata = "Şifreler aynı değil.";
        else if (await _db.Users.AnyAsync(x => x.Email == email)) hata = "Bu e-posta zaten kayıtlı.";

        if (hata != null)
        {
            ViewBag.Hata = hata;
            return View();
        }

        // Herkes "user" olarak kaydolur. Admin yapmak için yetki değiştirme onay süreci kullanılır.
        var tema = Request.Cookies["tema"] ?? "light";
        var u = new User
        {
            AdSoyad = adSoyad,
            Email = email,
            SifreHash = BCrypt.Net.BCrypt.HashPassword(sifre!),
            Rol = "user",
            TemaTercihi = tema
        };
        _db.Users.Add(u);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(u.Id, "auth", "Kayıt", email);
        await GirisYap(u);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (int.TryParse(id, out var uid)) await _audit.LogAsync(uid, "auth", "Çıkış");
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Denied() => View();

    [HttpPost]
    public async Task<IActionResult> SetTheme(string tema, string? returnUrl)
    {
        var gecerli = await _db.Themes.AnyAsync(t => t.TemaAdi == tema && t.AktifMi);
        if (gecerli)
        {
            SetThemeCookie(tema);
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(id, out var uid))
            {
                var u = await _db.Users.FindAsync(uid);
                if (u != null)
                {
                    u.TemaTercihi = tema;
                    await _db.SaveChangesAsync();
                }
            }
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    private async Task GirisYap(User u)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new(ClaimTypes.Name, u.AdSoyad),
            new(ClaimTypes.Role, u.Rol)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
        SetThemeCookie(u.TemaTercihi);
    }

    private void SetThemeCookie(string tema) =>
        Response.Cookies.Append("tema", tema, new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax
        });

    private static bool SifreDogruMu(string? sifre, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(sifre ?? "", hash); }
        catch { return false; } // hash biçimi bozuksa giriş reddedilir
    }
}
