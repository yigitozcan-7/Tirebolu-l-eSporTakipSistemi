using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Models;
using TireboluSpor.Services;

namespace TireboluSpor.Controllers;

[Authorize(Roles = "admin")]
[AutoValidateAntiforgeryToken]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;

    public AdminController(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    private int Me => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private IActionResult Geri(string action, string mesaj, bool hata = false)
    {
        TempData[hata ? "Hata" : "Mesaj"] = mesaj;
        return RedirectToAction(action);
    }

    // ---------- Özet ----------
    public async Task<IActionResult> Index()
    {
        ViewBag.Kullanici = await _db.Users.CountAsync();
        ViewBag.Bekleyen = await _db.RoleChangeRequests.CountAsync(r => r.Durum == "bekliyor");
        ViewBag.Log = await _db.AuditLogs.CountAsync();
        ViewBag.Api = await _db.ApiProviders.CountAsync(a => a.AktifMi);
        return View();
    }

    // ---------- Kullanıcılar ----------
    public async Task<IActionResult> Users() =>
        View(await _db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var u = await _db.Users.FindAsync(id);
        if (u == null) return Geri("Users", "Kullanıcı bulunamadı.", true);
        if (u.Id == Me) return Geri("Users", "Kendi hesabınızı pasife alamazsınız.", true);

        if (u.AktifMi && u.Rol == "admin" && await _db.Users.CountAsync(x => x.Rol == "admin" && x.AktifMi) <= 1)
            return Geri("Users", "Son aktif yönetici pasife alınamaz.", true);

        u.AktifMi = !u.AktifMi;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "admin", u.AktifMi ? "Kullanıcı aktifleştirildi" : "Kullanıcı pasife alındı", u.Email);
        return Geri("Users", "Kullanıcı durumu güncellendi.");
    }

    // ---------- Yetki değiştirme / aktarma (onay gerekir) ----------
    public async Task<IActionResult> RoleRequests()
    {
        ViewBag.Users = await _db.Users.AsNoTracking().Where(u => u.AktifMi).OrderBy(u => u.AdSoyad).ToListAsync();
        var list = await _db.RoleChangeRequests.AsNoTracking()
            .Include(r => r.TargetUser).Include(r => r.Isteyen).Include(r => r.Onaylayan)
            .OrderByDescending(r => r.Id).Take(100).ToListAsync();
        return View(list);
    }

    [HttpPost]
    public async Task<IActionResult> CreateRequest(int targetUserId, string yeniRol, string? aciklama)
    {
        if (yeniRol != "admin" && yeniRol != "user")
            return Geri("RoleRequests", "Geçersiz rol.", true);

        var target = await _db.Users.FindAsync(targetUserId);
        if (target == null) return Geri("RoleRequests", "Kullanıcı bulunamadı.", true);
        if (target.Rol == yeniRol) return Geri("RoleRequests", "Kullanıcı zaten bu role sahip.", true);
        if (await _db.RoleChangeRequests.AnyAsync(r => r.TargetUserId == targetUserId && r.Durum == "bekliyor"))
            return Geri("RoleRequests", "Bu kullanıcı için bekleyen bir talep var.", true);

        _db.RoleChangeRequests.Add(new RoleChangeRequest
        {
            TargetUserId = target.Id,
            EskiRol = target.Rol,
            YeniRol = yeniRol,
            IsteyenUserId = Me,
            NotAciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim()
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "yetki", "Yetki değiştirme talebi", $"{target.Email}: {target.Rol} -> {yeniRol}");
        return Geri("RoleRequests", "Talep oluşturuldu, onay bekliyor.");
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, bool onay)
    {
        var r = await _db.RoleChangeRequests.Include(x => x.TargetUser)
            .FirstOrDefaultAsync(x => x.Id == id && x.Durum == "bekliyor");
        if (r?.TargetUser == null) return Geri("RoleRequests", "Talep bulunamadı veya karara bağlanmış.", true);

        var aktifAdmin = await _db.Users.CountAsync(u => u.Rol == "admin" && u.AktifMi);

        if (onay)
        {
            // Birden fazla yönetici varsa talebi başka bir yönetici onaylamalı.
            if (r.IsteyenUserId == Me && aktifAdmin > 1)
                return Geri("RoleRequests", "Talebi oluşturan yönetici onaylayamaz; başka bir yönetici onaylamalı.", true);

            if (r.TargetUser.Rol == "admin" && r.YeniRol == "user" && aktifAdmin <= 1)
                return Geri("RoleRequests", "Son yöneticinin yetkisi alınamaz.", true);

            r.TargetUser.Rol = r.YeniRol;
            r.Durum = "onaylandi";
        }
        else
        {
            r.Durum = "reddedildi";
        }

        r.OnaylayanUserId = Me;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "yetki", onay ? "Yetki talebi onaylandı" : "Yetki talebi reddedildi",
            $"{r.TargetUser.Email}: {r.EskiRol} -> {r.YeniRol}");
        return Geri("RoleRequests", onay ? "Talep onaylandı, rol değişti." : "Talep reddedildi.");
    }

    // ---------- Loglar ----------
    public async Task<IActionResult> Logs() =>
        View(await _db.AuditLogs.AsNoTracking().Include(l => l.User)
            .OrderByDescending(l => l.Id).Take(200).ToListAsync());

    // ---------- API yönetimi (gömülü değil, değiştirilebilir) ----------
    public async Task<IActionResult> Api(int? id)
    {
        ViewBag.Edit = id == null ? null : await _db.ApiProviders.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        return View(await _db.ApiProviders.AsNoTracking().OrderBy(a => a.Kategori).ThenBy(a => a.Id).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> ApiSave(int id, string? saglayiciAdi, string? kategori, string? baseUrl,
        string? endpoint, string? httpMethod, string? apiKey, bool aktif)
    {
        saglayiciAdi = (saglayiciAdi ?? "").Trim();
        kategori = (kategori ?? "").Trim().ToLowerInvariant();
        baseUrl = (baseUrl ?? "").Trim();
        httpMethod = httpMethod == "POST" ? "POST" : "GET";

        if (saglayiciAdi.Length == 0 || kategori.Length == 0)
            return Geri("Api", "Sağlayıcı adı ve kategori zorunlu.", true);
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
            return Geri("Api", "Base URL http:// veya https:// ile başlayan geçerli bir adres olmalı.", true);

        ApiProvider p;
        if (id == 0)
        {
            p = new ApiProvider();
            _db.ApiProviders.Add(p);
        }
        else
        {
            var mevcut = await _db.ApiProviders.FindAsync(id);
            if (mevcut == null) return Geri("Api", "Kayıt bulunamadı.", true);
            p = mevcut;
        }

        p.SaglayiciAdi = saglayiciAdi;
        p.Kategori = kategori;
        p.BaseUrl = baseUrl;
        p.Endpoint = string.IsNullOrWhiteSpace(endpoint) ? null : endpoint.Trim();
        p.HttpMethod = httpMethod;
        if (!string.IsNullOrWhiteSpace(apiKey)) p.ApiKey = apiKey.Trim(); // boş bırakılırsa eski anahtar kalır
        p.AktifMi = aktif;
        await _db.SaveChangesAsync();

        if (aktif) await SadeceBuAktif(p);

        await _audit.LogAsync(Me, "api", id == 0 ? "API eklendi" : "API güncellendi", $"{p.SaglayiciAdi} ({p.Kategori})");
        return Geri("Api", "API kaydedildi.");
    }

    [HttpPost]
    public async Task<IActionResult> ApiActivate(int id)
    {
        var p = await _db.ApiProviders.FindAsync(id);
        if (p == null) return Geri("Api", "Kayıt bulunamadı.", true);
        p.AktifMi = true;
        await _db.SaveChangesAsync();
        await SadeceBuAktif(p);
        await _audit.LogAsync(Me, "api", "API aktifleştirildi", $"{p.SaglayiciAdi} ({p.Kategori})");
        return Geri("Api", $"{p.SaglayiciAdi} artık aktif.");
    }

    [HttpPost]
    public async Task<IActionResult> ApiDelete(int id)
    {
        var p = await _db.ApiProviders.FindAsync(id);
        if (p == null) return Geri("Api", "Kayıt bulunamadı.", true);
        try
        {
            _db.ApiProviders.Remove(p);
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Geri("Api", "Bu API bir otomasyon tarafından kullanılıyor, silinemez.", true);
        }
        await _audit.LogAsync(Me, "api", "API silindi", p.SaglayiciAdi);
        return Geri("Api", "API silindi.");
    }

    private async Task SadeceBuAktif(ApiProvider p)
    {
        var digerleri = await _db.ApiProviders.Where(a => a.Kategori == p.Kategori && a.Id != p.Id && a.AktifMi).ToListAsync();
        foreach (var d in digerleri) d.AktifMi = false;
        if (digerleri.Count > 0) await _db.SaveChangesAsync();
    }

    // ---------- Temalar ----------
    public async Task<IActionResult> Themes() =>
        View(await _db.Themes.AsNoTracking().OrderBy(t => t.Id).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> ThemeAdd(string? ad, string? ana, string? arka, string? yazi)
    {
        ad = (ad ?? "").Trim().ToLowerInvariant();
        var renk = new Regex("^#[0-9a-fA-F]{6}$");

        if (!Regex.IsMatch(ad, "^[a-z0-9_-]{2,30}$"))
            return Geri("Themes", "Tema adı 2-30 karakter; küçük harf, rakam, - veya _ içerebilir.", true);
        if (ana == null || arka == null || yazi == null || !renk.IsMatch(ana) || !renk.IsMatch(arka) || !renk.IsMatch(yazi))
            return Geri("Themes", "Renkler #RRGGBB biçiminde olmalı.", true);
        if (await _db.Themes.AnyAsync(t => t.TemaAdi == ad))
            return Geri("Themes", "Bu isimde bir tema zaten var.", true);

        _db.Themes.Add(new Theme { TemaAdi = ad, AnaRenk = ana, ArkaPlanRenk = arka, YaziRenk = yazi });
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "tema", "Tema eklendi", ad);
        return Geri("Themes", "Tema eklendi.");
    }

    [HttpPost]
    public async Task<IActionResult> ThemeDelete(int id)
    {
        var t = await _db.Themes.FindAsync(id);
        if (t == null) return Geri("Themes", "Tema bulunamadı.", true);
        if (t.TemaAdi == "light") return Geri("Themes", "Varsayılan 'light' teması silinemez.", true);

        foreach (var u in await _db.Users.Where(u => u.TemaTercihi == t.TemaAdi).ToListAsync())
            u.TemaTercihi = "light";

        _db.Themes.Remove(t);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "tema", "Tema silindi", t.TemaAdi);
        return Geri("Themes", "Tema silindi.");
    }
}
