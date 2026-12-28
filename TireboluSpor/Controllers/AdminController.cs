using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Models;
using TireboluSpor.Services;
using Match = TireboluSpor.Models.Match;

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
        ViewBag.ToplamStok = await _db.StockItems.CountAsync();
        ViewBag.KritikStok = await _db.StockItems.CountAsync(s => s.Adet <= s.KritikSinir);
        ViewBag.BekleyenRandevu = await _db.Appointments.CountAsync(a => a.Durum == "bekliyor");
        ViewBag.BekleyenKurs = await _db.CourseEnrollments.CountAsync(e => e.Durum == "bekliyor");
        ViewBag.KursSayisi = await _db.Courses.CountAsync(c => c.AktifMi);
        ViewBag.PlanliMac = await _db.Matches.CountAsync(m => m.Durum == "planlandi");
        ViewBag.AktifOtomasyon = await _db.Automations.CountAsync(a => a.AktifMi);
        ViewBag.KritikUrunler = await _db.StockItems.AsNoTracking()
            .Where(s => s.Adet <= s.KritikSinir)
            .OrderBy(s => s.Adet)
            .ToListAsync();
        return View();
    }

    // ---------- Kullanıcılar ----------
    public async Task<IActionResult> Users(string? q = null)
    {
        var query = _db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var ara = q.Trim();
            query = query.Where(u => u.AdSoyad.Contains(ara) || u.Email.Contains(ara));
        }

        ViewBag.Q = q;
        ViewBag.Me = Me;
        return View(await query.OrderBy(u => u.Id).ToListAsync());
    }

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

    [HttpPost]
    public async Task<IActionResult> ResetUserPassword(int id, string? yeniSifre)
    {
        var u = await _db.Users.FindAsync(id);
        if (u == null) return Geri("Users", "Kullanıcı bulunamadı.", true);
        if ((yeniSifre ?? "").Length < 6) return Geri("Users", "Yeni şifre en az 6 karakter olmalı.", true);

        u.SifreHash = BCrypt.Net.BCrypt.HashPassword(yeniSifre!);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "admin", "Kullanıcı şifresi sıfırlandı", u.Email);
        return Geri("Users", $"{u.AdSoyad} için yeni şifre tanımlandı.");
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
    public async Task<IActionResult> Logs(string? modul = null)
    {
        var query = _db.AuditLogs.AsNoTracking().Include(l => l.User).AsQueryable();
        if (!string.IsNullOrWhiteSpace(modul))
            query = query.Where(l => l.Modul == modul);

        ViewBag.Modul = modul;
        ViewBag.Moduller = await _db.AuditLogs.AsNoTracking()
            .Select(l => l.Modul).Distinct().OrderBy(m => m).ToListAsync();

        return View(await query.OrderByDescending(l => l.Id).Take(200).ToListAsync());
    }

    // ---------- Stok Takibi ----------
    public async Task<IActionResult> Stock(int? editId = null)
    {
        var vm = new StockVm
        {
            Edit = editId == null ? null : await _db.StockItems.AsNoTracking().FirstOrDefaultAsync(s => s.Id == editId),
            Items = await _db.StockItems.AsNoTracking().OrderBy(s => s.Adet > s.KritikSinir).ThenBy(s => s.UrunAdi).ToListAsync(),
            Movements = await _db.StockMovements.AsNoTracking()
                .Include(m => m.StockItem)
                .OrderByDescending(m => m.Id).Take(30).ToListAsync()
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> StockSave(int id, string? urunAdi, string? kategori, int adet, int kritikSinir)
    {
        urunAdi = (urunAdi ?? "").Trim();
        if (urunAdi.Length == 0 || urunAdi.Length > 120)
            return Geri("Stock", "Ürün adı 1-120 karakter olmalı.", true);
        if (kritikSinir < 0 || adet < 0)
            return Geri("Stock", "Adet ve kritik sınır negatif olamaz.", true);

        if (id == 0)
        {
            _db.StockItems.Add(new StockItem
            {
                UrunAdi = urunAdi,
                Kategori = string.IsNullOrWhiteSpace(kategori) ? null : kategori.Trim(),
                Adet = adet,
                KritikSinir = kritikSinir
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "stok", "Stok ürünü eklendi", $"{urunAdi} (Adet: {adet})");
            return Geri("Stock", "Ürün eklendi.");
        }

        var item = await _db.StockItems.FindAsync(id);
        if (item == null) return Geri("Stock", "Ürün bulunamadı.", true);

        item.UrunAdi = urunAdi;
        item.Kategori = string.IsNullOrWhiteSpace(kategori) ? null : kategori.Trim();
        item.KritikSinir = kritikSinir;
        // Adet güncellemesi trigger uyumu ve hareket geçmişi için Giriş/Çıkış formundan yapılır.
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "stok", "Stok ürünü güncellendi", $"{urunAdi} (Kritik sınır: {kritikSinir})");
        return Geri("Stock", "Ürün bilgileri güncellendi.");
    }

    [HttpPost]
    public async Task<IActionResult> StockMove(int stockItemId, string? hareketTipi, int miktar, string? aciklama)
    {
        if (hareketTipi != "giris" && hareketTipi != "cikis")
            return Geri("Stock", "Geçersiz hareket tipi.", true);
        if (miktar <= 0)
            return Geri("Stock", "Miktar 0'dan büyük olmalı.", true);

        var item = await _db.StockItems.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stockItemId);
        if (item == null) return Geri("Stock", "Ürün bulunamadı.", true);

        try
        {
            // stock_items.adet alanı DB trigger'ı (trg_stok_hareket_sonrasi) ile otomatik güncellenir.
            _db.StockMovements.Add(new StockMovement
            {
                StockItemId = stockItemId,
                HareketTipi = hareketTipi,
                Miktar = miktar,
                Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim()
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "stok", hareketTipi == "giris" ? "Stok girişi" : "Stok çıkışı",
                $"{item.UrunAdi} ({miktar} adet)");
            return Geri("Stock", "Stok hareketi kaydedildi.");
        }
        catch (DbUpdateException ex)
        {
            return Geri("Stock", ex.InnerException?.Message ?? "Stok hareketi kaydedilemedi.", true);
        }
    }

    [HttpPost]
    public async Task<IActionResult> StockDelete(int id)
    {
        var item = await _db.StockItems.FindAsync(id);
        if (item == null) return Geri("Stock", "Ürün bulunamadı.", true);

        try
        {
            _db.StockItems.Remove(item);
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "stok", "Stok ürünü silindi", item.UrunAdi);
            return Geri("Stock", "Ürün silindi.");
        }
        catch (DbUpdateException)
        {
            return Geri("Stock", "Bu ürüne ait hareket kaydı olduğu için silinemez.", true);
        }
    }

    // ---------- Kurs & Katılımcı Yönetimi ----------
    private static readonly string[] IzinliKursResimUzantilari = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaksKursResimBoyutu = 5 * 1024 * 1024; // 5 MB

    public async Task<IActionResult> Courses(int? editId = null)
    {
        var vm = new AdminCoursesVm
        {
            Edit = editId == null ? null : await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == editId),
            Branches = await _db.Branches.AsNoTracking().OrderBy(b => b.Ad).ToListAsync(),
            Courses = await _db.Courses.AsNoTracking().Include(c => c.Branch)
                .OrderByDescending(c => c.AktifMi).ThenBy(c => c.BranchId).ThenBy(c => c.KursAdi).ToListAsync(),
            Enrollments = await _db.CourseEnrollments.AsNoTracking().Include(e => e.User)
                .OrderByDescending(e => e.Durum == "bekliyor")
                .ThenBy(e => e.KayitTarihi).ToListAsync()
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> CourseSave(
        int id, int branchId, string? kursAdi, string? egitmenAdi,
        int kontenjan, string? gunSaat, bool aktif,
        string? aciklama, string? salonYer, string? yasGrubu, string? gerekliMalzemeler,
        IFormFile? resim, bool resimSil = false,
        [FromServices] IWebHostEnvironment env = null!)
    {
        kursAdi = (kursAdi ?? "").Trim();
        if (kursAdi.Length == 0 || kursAdi.Length > 120)
            return Geri("Courses", "Kurs adı 1-120 karakter olmalı.", true);
        if (kontenjan <= 0)
            return Geri("Courses", "Kontenjan 0'dan büyük olmalı.", true);
        if (!await _db.Branches.AnyAsync(b => b.Id == branchId))
            return Geri("Courses", "Geçersiz branş seçimi.", true);

        Course? mevcut = null;
        if (id != 0)
        {
            mevcut = await _db.Courses.FindAsync(id);
            if (mevcut == null) return Geri("Courses", "Kurs bulunamadı.", true);
        }

        if (resim is { Length: > 0 })
        {
            var uzanti = Path.GetExtension(resim.FileName).ToLowerInvariant();
            if (!IzinliKursResimUzantilari.Contains(uzanti))
                return Geri("Courses", "Sadece JPG, JPEG, PNG veya WEBP formatında resim yükleyebilirsiniz.", true);
            if (resim.Length > MaksKursResimBoyutu)
                return Geri("Courses", "Kurs resmi en fazla 5 MB olabilir.", true);
            if (!string.IsNullOrWhiteSpace(resim.ContentType) &&
                !resim.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                return Geri("Courses", "Lütfen geçerli bir resim dosyası seçin.", true);
        }

        string? yeniResimYolu = null;
        if (resim is { Length: > 0 })
            yeniResimYolu = await KursResimKaydetAsync(resim, env);

        if (mevcut == null)
        {
            var c = new Course
            {
                BranchId = branchId,
                KursAdi = kursAdi,
                EgitmenAdi = string.IsNullOrWhiteSpace(egitmenAdi) ? null : egitmenAdi.Trim(),
                Kontenjan = kontenjan,
                GunSaat = string.IsNullOrWhiteSpace(gunSaat) ? null : gunSaat.Trim(),
                AktifMi = aktif,
                Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim(),
                SalonYer = string.IsNullOrWhiteSpace(salonYer) ? null : salonYer.Trim(),
                YasGrubu = string.IsNullOrWhiteSpace(yasGrubu) ? null : yasGrubu.Trim(),
                GerekliMalzemeler = string.IsNullOrWhiteSpace(gerekliMalzemeler) ? null : gerekliMalzemeler.Trim(),
                ResimYolu = yeniResimYolu
            };

            try
            {
                _db.Courses.Add(c);
                await _db.SaveChangesAsync();
            }
            catch
            {
                KursResimDosyasiniSil(yeniResimYolu, env);
                throw;
            }

            await _audit.LogAsync(Me, "kurs", "Kurs eklendi", kursAdi);
            return Geri("Courses", "Kurs eklendi.");
        }

        var eskiResimYolu = mevcut.ResimYolu;

        mevcut.BranchId = branchId;
        mevcut.KursAdi = kursAdi;
        mevcut.EgitmenAdi = string.IsNullOrWhiteSpace(egitmenAdi) ? null : egitmenAdi.Trim();
        mevcut.Kontenjan = kontenjan;
        mevcut.GunSaat = string.IsNullOrWhiteSpace(gunSaat) ? null : gunSaat.Trim();
        mevcut.AktifMi = aktif;
        mevcut.Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim();
        mevcut.SalonYer = string.IsNullOrWhiteSpace(salonYer) ? null : salonYer.Trim();
        mevcut.YasGrubu = string.IsNullOrWhiteSpace(yasGrubu) ? null : yasGrubu.Trim();
        mevcut.GerekliMalzemeler = string.IsNullOrWhiteSpace(gerekliMalzemeler) ? null : gerekliMalzemeler.Trim();

        if (yeniResimYolu != null)
            mevcut.ResimYolu = yeniResimYolu;
        else if (resimSil)
            mevcut.ResimYolu = null;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch
        {
            KursResimDosyasiniSil(yeniResimYolu, env);
            throw;
        }

        if ((yeniResimYolu != null || resimSil) && !string.IsNullOrWhiteSpace(eskiResimYolu))
            KursResimDosyasiniSil(eskiResimYolu, env);

        await _audit.LogAsync(Me, "kurs", "Kurs güncellendi", kursAdi);
        return Geri("Courses", "Kurs bilgileri güncellendi.");
    }

    [HttpPost]
    public async Task<IActionResult> CourseToggle(int id)
    {
        var c = await _db.Courses.FindAsync(id);
        if (c == null) return Geri("Courses", "Kurs bulunamadı.", true);

        c.AktifMi = !c.AktifMi;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "kurs", c.AktifMi ? "Kurs aktifleştirildi" : "Kurs pasife alındı", c.KursAdi);
        return Geri("Courses", "Kurs durumu güncellendi.");
    }

    [HttpPost]
    public async Task<IActionResult> CourseDelete(int id, [FromServices] IWebHostEnvironment env)
    {
        var c = await _db.Courses.FindAsync(id);
        if (c == null) return Geri("Courses", "Kurs bulunamadı.", true);

        var kayitSayisi = await _db.CourseEnrollments.CountAsync(x => x.CourseId == id);
        if (kayitSayisi > 0)
            return Geri("Courses", $"{c.KursAdi} kursunda {kayitSayisi} adet katılımcı kaydı bulunduğu için silinemez. Önce kayıtları kaldırın veya kursu pasife alın.", true);

        var bagliRandevular = await _db.Appointments
            .Where(a => a.CourseId == id)
            .ToListAsync();
        foreach (var r in bagliRandevular)
            r.CourseId = null;

        var resimYolu = c.ResimYolu;
        _db.Courses.Remove(c);
        await _db.SaveChangesAsync();

        KursResimDosyasiniSil(resimYolu, env);
        await _audit.LogAsync(Me, "kurs", "Kurs silindi", c.KursAdi);
        return Geri("Courses", $"{c.KursAdi} kursu silindi.");
    }

    [HttpPost]
    public async Task<IActionResult> CourseEnrollmentStatus(int id, string? durum)
    {
        if (durum is not ("bekliyor" or "onaylandi" or "reddedildi"))
            return Geri("Courses", "Geçersiz durum.", true);

        var e = await _db.CourseEnrollments.Include(x => x.Course).Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return Geri("Courses", "Kayıt bulunamadı.", true);

        if (durum == "onaylandi" && e.Durum != "onaylandi" && e.Course != null)
        {
            var onayliSayisi = await _db.CourseEnrollments
                .CountAsync(x => x.CourseId == e.CourseId && x.Durum == "onaylandi");
            if (onayliSayisi >= e.Course.Kontenjan)
                return Geri("Courses", $"{e.Course.KursAdi} kursunun kontenjanı ({e.Course.Kontenjan}) dolu olduğu için onaylanamaz.", true);
        }

        e.Durum = durum;
        await _db.SaveChangesAsync();

        var kisi = string.IsNullOrWhiteSpace(e.AdSoyad) ? e.User?.AdSoyad : e.AdSoyad;
        var sonuc = durum switch
        {
            "onaylandi" => "onaylandı",
            "reddedildi" => "reddedildi",
            _ => "bekliyor durumuna alındı"
        };
        await _audit.LogAsync(Me, "kurs", $"Kurs başvurusu durumu: {durum}", $"{kisi} - {e.Course?.KursAdi}");
        return Geri("Courses", $"{kisi} başvurusu {sonuc}.");
    }

    [HttpPost]
    public async Task<IActionResult> CourseEnrollmentRemove(int id)
    {
        var e = await _db.CourseEnrollments.Include(x => x.Course).Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return Geri("Courses", "Kayıt bulunamadı.", true);

        var kisi = string.IsNullOrWhiteSpace(e.AdSoyad) ? e.User?.AdSoyad : e.AdSoyad;
        var detay = $"{kisi} - {e.Course?.KursAdi}";
        _db.CourseEnrollments.Remove(e);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "kurs", "Kurs kaydı silindi (admin)", detay);
        return Geri("Courses", "Katılımcı kurstan çıkarıldı.");
    }

    private static async Task<string> KursResimKaydetAsync(IFormFile dosya, IWebHostEnvironment env)
    {
        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var klasor = Path.Combine(webRoot, "images", "courses");
        Directory.CreateDirectory(klasor);

        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        var dosyaAdi = $"{Guid.NewGuid():N}{uzanti}";
        var tamYol = Path.Combine(klasor, dosyaAdi);

        await using var stream = new FileStream(tamYol, FileMode.Create);
        await dosya.CopyToAsync(stream);

        return $"/images/courses/{dosyaAdi}";
    }

    private static void KursResimDosyasiniSil(string? resimYolu, IWebHostEnvironment env)
    {
        if (string.IsNullOrWhiteSpace(resimYolu) ||
            resimYolu.Contains("..") ||
            !resimYolu.StartsWith("/images/courses/", StringComparison.OrdinalIgnoreCase))
            return;

        var dosyaAdi = Path.GetFileName(resimYolu);
        if (string.IsNullOrWhiteSpace(dosyaAdi)) return;

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var tamYol = Path.Combine(webRoot, "images", "courses", dosyaAdi);
        if (System.IO.File.Exists(tamYol))
            System.IO.File.Delete(tamYol);
    }

    // ---------- Randevu Onayları ----------
    public async Task<IActionResult> Appointments(string? durum = null)
    {
        var query = _db.Appointments.AsNoTracking()
            .Include(a => a.User).Include(a => a.Branch).Include(a => a.Course)
            .AsQueryable();

        if (durum is "bekliyor" or "onaylandi" or "iptal")
            query = query.Where(a => a.Durum == durum);

        ViewBag.Durum = durum;
        return View(await query.OrderByDescending(a => a.Durum == "bekliyor").ThenByDescending(a => a.RandevuTarihi).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> AppointmentStatus(int id, string? durum, string? filtre)
    {
        if (durum is not ("bekliyor" or "onaylandi" or "iptal"))
            return Geri("Appointments", "Geçersiz durum.", true);

        var a = await _db.Appointments.Include(x => x.Branch).Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return Geri("Appointments", "Randevu bulunamadı.", true);

        if (a.Durum == "iptal" && durum != "iptal")
        {
            var cakisma = await _db.Appointments.AnyAsync(x =>
                x.Id != a.Id && x.BranchId == a.BranchId && x.RandevuTarihi == a.RandevuTarihi && x.Durum != "iptal");
            if (cakisma)
            {
                TempData["Hata"] = "Aynı branş, tarih ve saatte aktif başka bir randevu olduğu için yeniden açılamaz.";
                return RedirectToAction(nameof(Appointments), new { durum = filtre });
            }
        }

        a.Durum = durum;
        await _db.SaveChangesAsync();
        var kisi = string.IsNullOrWhiteSpace(a.AdSoyad) ? a.User?.AdSoyad : a.AdSoyad;
        await _audit.LogAsync(Me, "randevu", $"Randevu durumu: {durum}", $"{kisi} - {a.Branch?.Ad} ({a.RandevuTarihi:dd.MM.yyyy HH:mm})");
        TempData["Mesaj"] = "Randevu durumu güncellendi.";
        return RedirectToAction(nameof(Appointments), new { durum = filtre });
    }

    // ---------- Maç, Takım ve Kadro Yönetimi ----------
    public async Task<IActionResult> Matches(int? editMatchId = null, int? editTeamId = null)
    {
        var vm = new AdminMatchesVm
        {
            Branches = await _db.Branches.AsNoTracking().OrderBy(b => b.Ad).ToListAsync(),
            Teams = await _db.Teams.AsNoTracking().Include(t => t.Branch)
                .OrderByDescending(t => t.AktifMi).ThenBy(t => t.BranchId).ThenBy(t => t.TakimAdi).ToListAsync(),
            Members = await _db.TeamMembers.AsNoTracking().OrderBy(m => m.FormaNo).ThenBy(m => m.AdSoyad).ToListAsync(),
            Matches = await _db.Matches.AsNoTracking()
                .Include(m => m.Branch).Include(m => m.EvSahibi).Include(m => m.Deplasman)
                .OrderByDescending(m => m.MacTarihi).ToListAsync(),
            EditMatch = editMatchId == null ? null : await _db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == editMatchId),
            EditTeam = editTeamId == null ? null : await _db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == editTeamId)
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> MatchSave(int id, int evSahibiId, int deplasmanId,
        DateTime macTarihi, string? sahaVeyaSalon, string? skor, string? durum)
    {
        if (evSahibiId == deplasmanId)
            return Geri("Matches", "Ev sahibi ve deplasman takımı aynı olamaz.", true);
        if (durum is not ("planlandi" or "tamamlandi" or "ertelendi"))
            return Geri("Matches", "Geçersiz maç durumu.", true);

        var ev = await _db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == evSahibiId);
        var dep = await _db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == deplasmanId);
        if (ev == null || dep == null)
            return Geri("Matches", "Seçilen takımlar bulunamadı.", true);
        if (ev.BranchId != dep.BranchId)
            return Geri("Matches", "Karşılaşan iki takım aynı branşta olmalı.", true);

        try
        {
            if (id == 0)
            {
                _db.Matches.Add(new Match
                {
                    BranchId = ev.BranchId,
                    EvSahibiId = evSahibiId,
                    DeplasmanId = deplasmanId,
                    MacTarihi = macTarihi,
                    SahaVeyaSalon = string.IsNullOrWhiteSpace(sahaVeyaSalon) ? null : sahaVeyaSalon.Trim(),
                    Skor = string.IsNullOrWhiteSpace(skor) ? null : skor.Trim(),
                    Durum = durum
                });
                await _db.SaveChangesAsync();
                await _audit.LogAsync(Me, "mac", "Maç eklendi", $"{ev.TakimAdi} - {dep.TakimAdi}");
                return Geri("Matches", "Maç eklendi.");
            }

            var m = await _db.Matches.FindAsync(id);
            if (m == null) return Geri("Matches", "Maç bulunamadı.", true);

            m.BranchId = ev.BranchId;
            m.EvSahibiId = evSahibiId;
            m.DeplasmanId = deplasmanId;
            m.MacTarihi = macTarihi;
            m.SahaVeyaSalon = string.IsNullOrWhiteSpace(sahaVeyaSalon) ? null : sahaVeyaSalon.Trim();
            m.Skor = string.IsNullOrWhiteSpace(skor) ? null : skor.Trim();
            m.Durum = durum;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "mac", "Maç güncellendi", $"{ev.TakimAdi} - {dep.TakimAdi} ({durum})");
            return Geri("Matches", "Maç güncellendi.");
        }
        catch (DbUpdateException ex)
        {
            return Geri("Matches", ex.InnerException?.Message ?? "Maç kaydedilemedi.", true);
        }
    }

    [HttpPost]
    public async Task<IActionResult> MatchDelete(int id)
    {
        var m = await _db.Matches.FindAsync(id);
        if (m == null) return Geri("Matches", "Maç bulunamadı.", true);

        _db.Matches.Remove(m);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "mac", "Maç silindi", $"Maç #{id}");
        return Geri("Matches", "Maç silindi.");
    }

    [HttpPost]
    public async Task<IActionResult> TeamSave(int id, int branchId, string? takimAdi, string? antrenor, bool aktif)
    {
        takimAdi = (takimAdi ?? "").Trim();
        if (takimAdi.Length == 0 || takimAdi.Length > 120)
            return Geri("Matches", "Takım adı 1-120 karakter olmalı.", true);
        if (!await _db.Branches.AnyAsync(b => b.Id == branchId))
            return Geri("Matches", "Branş bulunamadı.", true);

        if (id == 0)
        {
            _db.Teams.Add(new Team
            {
                BranchId = branchId,
                TakimAdi = takimAdi,
                Antrenor = string.IsNullOrWhiteSpace(antrenor) ? null : antrenor.Trim(),
                AktifMi = aktif
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "mac", "Takım eklendi", takimAdi);
            return Geri("Matches", "Takım eklendi.");
        }

        var t = await _db.Teams.FindAsync(id);
        if (t == null) return Geri("Matches", "Takım bulunamadı.", true);

        t.BranchId = branchId;
        t.TakimAdi = takimAdi;
        t.Antrenor = string.IsNullOrWhiteSpace(antrenor) ? null : antrenor.Trim();
        t.AktifMi = aktif;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "mac", "Takım güncellendi", takimAdi);
        return Geri("Matches", "Takım güncellendi.");
    }

    [HttpPost]
    public async Task<IActionResult> TeamToggle(int id)
    {
        var t = await _db.Teams.FindAsync(id);
        if (t == null) return Geri("Matches", "Takım bulunamadı.", true);

        t.AktifMi = !t.AktifMi;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "mac", t.AktifMi ? "Takım aktifleştirildi" : "Takım pasife alındı", t.TakimAdi);
        return Geri("Matches", "Takım durumu güncellendi.");
    }

    [HttpPost]
    public async Task<IActionResult> MemberAdd(int teamId, string? adSoyad, int? formaNo, string? pozisyon)
    {
        adSoyad = (adSoyad ?? "").Trim();
        if (adSoyad.Length == 0 || adSoyad.Length > 100)
            return Geri("Matches", "Sporcu adı 1-100 karakter olmalı.", true);
        if (formaNo is < 0)
            return Geri("Matches", "Forma numarası negatif olamaz.", true);
        if (!await _db.Teams.AnyAsync(t => t.Id == teamId))
            return Geri("Matches", "Takım bulunamadı.", true);

        _db.TeamMembers.Add(new TeamMember
        {
            TeamId = teamId,
            AdSoyad = adSoyad,
            FormaNo = formaNo,
            Pozisyon = string.IsNullOrWhiteSpace(pozisyon) ? null : pozisyon.Trim()
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "mac", "Kadroya sporcu eklendi", adSoyad);
        return Geri("Matches", "Sporcu kadroya eklendi.");
    }

    [HttpPost]
    public async Task<IActionResult> MemberDelete(int id)
    {
        var mem = await _db.TeamMembers.FindAsync(id);
        if (mem == null) return Geri("Matches", "Sporcu bulunamadı.", true);

        _db.TeamMembers.Remove(mem);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "mac", "Kadrodan sporcu silindi", mem.AdSoyad);
        return Geri("Matches", "Sporcu kadrodan çıkarıldı.");
    }

    // ---------- Otomasyon Kuralları ----------
    public async Task<IActionResult> Automations(int? editId = null)
    {
        var vm = new AdminAutomationsVm
        {
            Automations = await _db.Automations.AsNoTracking().Include(a => a.ApiProvider)
                .OrderBy(a => a.Id).ToListAsync(),
            Apis = await _db.ApiProviders.AsNoTracking().OrderBy(a => a.SaglayiciAdi).ToListAsync(),
            Edit = editId == null ? null : await _db.Automations.AsNoTracking().FirstOrDefaultAsync(a => a.Id == editId)
        };
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> AutomationSave(int id, string? kuralAdi, string? tetikleyici,
        string? kosulIfadesi, string? aksiyon, int? apiProviderId, bool aktif)
    {
        kuralAdi = (kuralAdi ?? "").Trim();
        tetikleyici = (tetikleyici ?? "").Trim();
        aksiyon = (aksiyon ?? "").Trim();

        if (kuralAdi.Length == 0 || tetikleyici.Length == 0 || aksiyon.Length == 0)
            return Geri("Automations", "Kural adı, tetikleyici ve aksiyon zorunludur.", true);

        if (id == 0)
        {
            _db.Automations.Add(new Automation
            {
                KuralAdi = kuralAdi,
                Tetikleyici = tetikleyici,
                KosulIfadesi = string.IsNullOrWhiteSpace(kosulIfadesi) ? null : kosulIfadesi.Trim(),
                Aksiyon = aksiyon,
                ApiProviderId = apiProviderId,
                AktifMi = aktif
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "otomasyon", "Otomasyon kuralı eklendi", kuralAdi);
            return Geri("Automations", "Kural eklendi.");
        }

        var rule = await _db.Automations.FindAsync(id);
        if (rule == null) return Geri("Automations", "Kural bulunamadı.", true);

        rule.KuralAdi = kuralAdi;
        rule.Tetikleyici = tetikleyici;
        rule.KosulIfadesi = string.IsNullOrWhiteSpace(kosulIfadesi) ? null : kosulIfadesi.Trim();
        rule.Aksiyon = aksiyon;
        rule.ApiProviderId = apiProviderId;
        rule.AktifMi = aktif;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "otomasyon", "Otomasyon kuralı güncellendi", kuralAdi);
        return Geri("Automations", "Kural güncellendi.");
    }

    [HttpPost]
    public async Task<IActionResult> AutomationToggle(int id)
    {
        var rule = await _db.Automations.FindAsync(id);
        if (rule == null) return Geri("Automations", "Kural bulunamadı.", true);

        rule.AktifMi = !rule.AktifMi;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "otomasyon", rule.AktifMi ? "Kural aktifleştirildi" : "Kural pasife alındı", rule.KuralAdi);
        return Geri("Automations", "Kural durumu güncellendi.");
    }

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
        if (!string.IsNullOrWhiteSpace(apiKey)) p.ApiKey = apiKey.Trim();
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
    public async Task<IActionResult> Themes(int? editId = null)
    {
        ViewBag.Edit = editId == null
            ? null
            : await _db.Themes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == editId);

        return View(await _db.Themes.AsNoTracking().OrderBy(t => t.Id).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> ThemeSave(int id, string? ad, string? ana, string? arka, string? yazi, string? hover)
    {
        ad = (ad ?? "").Trim().ToLowerInvariant();
        var renk = new Regex("^#[0-9a-fA-F]{6}$");

        if (!Regex.IsMatch(ad, "^[a-z0-9_-]{2,30}$"))
            return Geri("Themes", "Tema adı 2-30 karakter; küçük harf, rakam, - veya _ içerebilir.", true);
        if (ana == null || arka == null || yazi == null || hover == null ||
            !renk.IsMatch(ana) || !renk.IsMatch(arka) || !renk.IsMatch(yazi) || !renk.IsMatch(hover))
            return Geri("Themes", "Renkler #RRGGBB biçiminde olmalı.", true);

        if (id == 0)
        {
            if (await _db.Themes.AnyAsync(t => t.TemaAdi == ad))
                return Geri("Themes", "Bu isimde bir tema zaten var.", true);

            _db.Themes.Add(new Theme
            {
                TemaAdi = ad,
                AnaRenk = ana,
                ArkaPlanRenk = arka,
                YaziRenk = yazi,
                HoverRenk = hover
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(Me, "tema", "Tema eklendi", ad);
            return Geri("Themes", "Tema eklendi.");
        }

        var mevcut = await _db.Themes.FindAsync(id);
        if (mevcut == null) return Geri("Themes", "Tema bulunamadı.", true);

        if (mevcut.TemaAdi == "light" && ad != "light")
            return Geri("Themes", "Varsayılan 'light' temasının adı değiştirilemez.", true);

        if (mevcut.TemaAdi != ad && await _db.Themes.AnyAsync(t => t.TemaAdi == ad && t.Id != id))
            return Geri("Themes", "Bu isimde başka bir tema zaten var.", true);

        var eskiAd = mevcut.TemaAdi;
        mevcut.TemaAdi = ad;
        mevcut.AnaRenk = ana;
        mevcut.ArkaPlanRenk = arka;
        mevcut.YaziRenk = yazi;
        mevcut.HoverRenk = hover;

        if (eskiAd != ad)
        {
            foreach (var u in await _db.Users.Where(u => u.TemaTercihi == eskiAd).ToListAsync())
                u.TemaTercihi = ad;
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync(Me, "tema", "Tema güncellendi", ad);
        return Geri("Themes", "Tema güncellendi.");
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

public class StockVm
{
    public StockItem? Edit { get; set; }
    public List<StockItem> Items { get; set; } = new();
    public List<StockMovement> Movements { get; set; } = new();
}

public class AdminCoursesVm
{
    public Course? Edit { get; set; }
    public List<Branch> Branches { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<CourseEnrollment> Enrollments { get; set; } = new();
}

public class AdminMatchesVm
{
    public List<Branch> Branches { get; set; } = new();
    public List<Team> Teams { get; set; } = new();
    public List<TeamMember> Members { get; set; } = new();
    public List<Match> Matches { get; set; } = new();
    public Match? EditMatch { get; set; }
    public Team? EditTeam { get; set; }
}

public class AdminAutomationsVm
{
    public List<Automation> Automations { get; set; } = new();
    public List<ApiProvider> Apis { get; set; } = new();
    public Automation? Edit { get; set; }
}