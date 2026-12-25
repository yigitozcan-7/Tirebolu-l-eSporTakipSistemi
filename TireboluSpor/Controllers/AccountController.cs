using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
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
    private readonly EmailService _email;
    private readonly ITimeLimitedDataProtector _resetProtector;

    public AccountController(
        AppDbContext db,
        AuditService audit,
        EmailService email,
        IDataProtectionProvider dataProtection)
    {
        _db = db;
        _audit = audit;
        _email = email;
        _resetProtector = dataProtection
            .CreateProtector("TireboluSpor.PasswordReset.v1")
            .ToTimeLimitedDataProtector();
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

    // ---------- Şifremi Unuttum ----------
    [HttpGet]
    public IActionResult ForgotPassword() => View();

    [HttpPost]
    public async Task<IActionResult> ForgotPassword(string? email)
    {
        email = (email ?? "").Trim();
        if (!email.Contains('@'))
        {
            ViewBag.Hata = "Lütfen geçerli bir e-posta adresi girin.";
            return View();
        }

        var u = await _db.Users.FirstOrDefaultAsync(x => x.Email == email && x.AktifMi);
        ViewBag.Bilgi = "Eğer bu e-posta sistemde aktif olarak kayıtlıysa, şifre sıfırlama bağlantısı adresinize gönderildi. Lütfen gelen kutunuzu ve spam klasörünü kontrol edin.";

        if (u != null)
        {
            var payload = $"{u.Id}|{SifreIzi(u.SifreHash)}";
            var protectedText = _resetProtector.Protect(payload, TimeSpan.FromMinutes(30));
            var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(protectedText));
            var link = Url.Action(nameof(ResetPassword), "Account", new { token }, Request.Scheme) ?? "";

            var guvenliAd = WebUtility.HtmlEncode(u.AdSoyad);
            var guvenliLink = WebUtility.HtmlEncode(link);
            var icerik = $@"
                <div style='font-family:sans-serif;line-height:1.6;color:#222'>
                    <h2>Tirebolu Spor – Şifre Sıfırlama</h2>
                    <p>Merhaba {guvenliAd},</p>
                    <p>Hesabınız için şifre sıfırlama talebinde bulundunuz. Şifrenizi yenilemek için aşağıdaki bağlantıya tıklayın (30 dakika boyunca geçerlidir):</p>
                    <p style='margin:20px 0'>
                        <a href='{guvenliLink}' style='display:inline-block;padding:10px 18px;background:#1E88E5;color:#fff;text-decoration:none;border-radius:6px'>Şifremi Sıfırla</a>
                    </p>
                    <p style='font-size:12px;color:#666'>Bu talebi siz oluşturmadıysanız bu e-postayı görmezden gelebilirsiniz.</p>
                </div>";

            var gonderildi = await _email.GonderAsync(u.Email, "Tirebolu Spor - Şifre Sıfırlama", icerik);
            await _audit.LogAsync(u.Id, "auth",
                gonderildi ? "Şifre sıfırlama e-postası gönderildi" : "Şifre sıfırlama e-postası gönderilemedi",
                u.Email);
        }

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string? token)
    {
        var u = await TokenIleKullaniciBul(token);
        if (u == null)
        {
            ViewBag.Gecersiz = true;
            return View();
        }

        ViewBag.Token = token;
        ViewBag.Email = u.Email;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(string? token, string? sifre, string? sifre2)
    {
        var u = await TokenIleKullaniciBul(token);
        if (u == null)
        {
            ViewBag.Gecersiz = true;
            return View();
        }

        if ((sifre ?? "").Length < 6)
        {
            ViewBag.Token = token;
            ViewBag.Email = u.Email;
            ViewBag.Hata = "Yeni şifre en az 6 karakter olmalı.";
            return View();
        }
        if (sifre != sifre2)
        {
            ViewBag.Token = token;
            ViewBag.Email = u.Email;
            ViewBag.Hata = "Şifreler aynı değil.";
            return View();
        }

        u.SifreHash = BCrypt.Net.BCrypt.HashPassword(sifre!);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(u.Id, "auth", "Şifre sıfırlandı", u.Email);

        TempData["Mesaj"] = "Şifreniz güncellendi. Yeni şifrenizle giriş yapabilirsiniz.";
        return RedirectToAction(nameof(Login));
    }

    // ---------- Hesabım ----------
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var u = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == uid);
        if (u == null) return RedirectToAction(nameof(Login));

        var vm = new ProfileVm
        {
            User = u,
            Enrollments = await _db.CourseEnrollments.AsNoTracking()
                .Include(e => e.Course).ThenInclude(c => c!.Branch)
                .Where(e => e.UserId == uid)
                .OrderByDescending(e => e.KayitTarihi)
                .ToListAsync(),
            Appointments = await _db.Appointments.AsNoTracking()
                .Include(a => a.Branch).Include(a => a.Course)
                .Where(a => a.UserId == uid)
                .OrderByDescending(a => a.RandevuTarihi)
                .ToListAsync()
        };
        return View(vm);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> UpdateProfile(string? adSoyad)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        adSoyad = (adSoyad ?? "").Trim();
        if (adSoyad.Length < 3 || adSoyad.Length > 100)
        {
            TempData["Hata"] = "Ad soyad 3-100 karakter arasında olmalı.";
            return RedirectToAction(nameof(Profile));
        }

        var u = await _db.Users.FindAsync(uid);
        if (u == null) return RedirectToAction(nameof(Login));

        u.AdSoyad = adSoyad;
        await _db.SaveChangesAsync();
        await GirisYap(u);
        await _audit.LogAsync(uid, "auth", "Profil güncellendi", adSoyad);
        TempData["Mesaj"] = "Profil bilgileriniz güncellendi.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> ChangePassword(string? mevcutSifre, string? yeniSifre, string? yeniSifre2)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var u = await _db.Users.FindAsync(uid);
        if (u == null) return RedirectToAction(nameof(Login));

        if (!SifreDogruMu(mevcutSifre, u.SifreHash))
        {
            TempData["Hata"] = "Mevcut şifreniz hatalı.";
            return RedirectToAction(nameof(Profile));
        }
        if ((yeniSifre ?? "").Length < 6)
        {
            TempData["Hata"] = "Yeni şifre en az 6 karakter olmalı.";
            return RedirectToAction(nameof(Profile));
        }
        if (yeniSifre != yeniSifre2)
        {
            TempData["Hata"] = "Yeni şifreler eşleşmiyor.";
            return RedirectToAction(nameof(Profile));
        }

        u.SifreHash = BCrypt.Net.BCrypt.HashPassword(yeniSifre!);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(uid, "auth", "Şifre değiştirildi");
        TempData["Mesaj"] = "Şifreniz başarıyla değiştirildi.";
        return RedirectToAction(nameof(Profile));
    }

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

    private async Task<User?> TokenIleKullaniciBul(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        try
        {
            var rawBytes = WebEncoders.Base64UrlDecode(token);
            var protectedText = Encoding.UTF8.GetString(rawBytes);
            var payload = _resetProtector.Unprotect(protectedText);
            var parcalar = payload.Split('|');
            if (parcalar.Length != 2 || !int.TryParse(parcalar[0], out var uid)) return null;

            var u = await _db.Users.FirstOrDefaultAsync(x => x.Id == uid && x.AktifMi);
            if (u == null) return null;

            var beklenen = Encoding.UTF8.GetBytes(SifreIzi(u.SifreHash));
            var gelen = Encoding.UTF8.GetBytes(parcalar[1]);
            if (beklenen.Length != gelen.Length || !CryptographicOperations.FixedTimeEquals(beklenen, gelen))
                return null;

            return u;
        }
        catch
        {
            return null;
        }
    }

    private static string SifreIzi(string hash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash)))[..16];

    private static bool SifreDogruMu(string? sifre, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(sifre ?? "", hash); }
        catch { return false; }
    }
}

public class ProfileVm
{
    public User User { get; set; } = new();
    public List<CourseEnrollment> Enrollments { get; set; } = new();
    public List<Appointment> Appointments { get; set; } = new();
}