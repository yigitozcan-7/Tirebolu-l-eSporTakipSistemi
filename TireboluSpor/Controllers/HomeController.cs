using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Models;
using TireboluSpor.Services;

namespace TireboluSpor.Controllers;

[AutoValidateAntiforgeryToken]
public class HomeController : Controller
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;
    private readonly EmailService _email;

    public HomeController(AppDbContext db, AuditService audit, EmailService email)
    {
        _db = db;
        _audit = audit;
        _email = email;
    }

    private static string Enc(string? s) => WebUtility.HtmlEncode(s ?? "");

    private async Task AdminlereBildirAsync(string konu, string htmlIcerik)
    {
        var adminMailleri = await _db.Users.AsNoTracking()
            .Where(u => u.Rol == "admin" && u.AktifMi)
            .Select(u => u.Email)
            .ToListAsync();

        foreach (var mail in adminMailleri.Where(m => !string.IsNullOrWhiteSpace(m) && m.Contains('@')))
            await _email.GonderAsync(mail, konu, htmlIcerik);
    }

    // ---------- 1. Sade Ana Sayfa ----------
    public async Task<IActionResult> Index()
    {
        var aktifKursBransIds = await _db.Courses.AsNoTracking()
            .Where(c => c.AktifMi)
            .Select(c => c.BranchId)
            .Distinct()
            .ToListAsync();

        var vm = new HomeIndexVm
        {
            Branches = await _db.Branches.AsNoTracking()
                .Where(b => b.AktifMi && aktifKursBransIds.Contains(b.Id))
                .OrderBy(b => b.Ad)
                .ToListAsync(),
            KursSayisi = await _db.Courses.AsNoTracking().CountAsync(c => c.AktifMi),
            MacSayisi = await _db.Matches.AsNoTracking().CountAsync(m => m.Durum == "planlandi"),
            TakimSayisi = await _db.Teams.AsNoTracking().CountAsync(t => t.AktifMi)
        };
        return View(vm);
    }

    // ---------- 2. Kurslar Sayfası ----------
    public async Task<IActionResult> Kurslar(int? branchId = null)
    {
        var aktifKursBransIds = await _db.Courses.AsNoTracking()
            .Where(c => c.AktifMi)
            .Select(c => c.BranchId)
            .Distinct()
            .ToListAsync();

        var vm = new KurslarVm
        {
            SelectedBranchId = branchId,
            Branches = await _db.Branches.AsNoTracking()
                .Where(b => b.AktifMi && aktifKursBransIds.Contains(b.Id))
                .OrderBy(b => b.Ad)
                .ToListAsync(),
            Courses = await _db.Courses.AsNoTracking()
                .Include(c => c.Branch)
                .Where(c => c.AktifMi && (branchId == null || c.BranchId == branchId))
                .OrderBy(c => c.BranchId).ThenBy(c => c.KursAdi)
                .ToListAsync(),
            EnrollmentCounts = await _db.CourseEnrollments.AsNoTracking()
                .Where(e => e.Durum == "onaylandi")
                .GroupBy(e => e.CourseId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count)
        };

        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(idStr, out var uid))
        {
            vm.MyCourseStatuses = await _db.CourseEnrollments.AsNoTracking()
                .Where(e => e.UserId == uid)
                .ToDictionaryAsync(e => e.CourseId, e => e.Durum);
        }

        return View(vm);
    }

    // ---------- 2b. Kurs Detay & Başvuru Sayfası ----------
    [HttpGet]
    public async Task<IActionResult> KursDetay(int id)
    {
        var kurs = await _db.Courses.AsNoTracking()
            .Include(c => c.Branch)
            .FirstOrDefaultAsync(c => c.Id == id && c.AktifMi);

        if (kurs == null)
        {
            TempData["Hata"] = "Kurs bulunamadı veya şu an aktif değil.";
            return RedirectToAction(nameof(Kurslar));
        }

        var vm = new KursDetayVm
        {
            Course = kurs,
            KayitliSayi = await _db.CourseEnrollments.AsNoTracking()
                .CountAsync(e => e.CourseId == id && e.Durum == "onaylandi"),
            RelatedCourses = await _db.Courses.AsNoTracking()
                .Include(c => c.Branch)
                .Where(c => c.AktifMi && c.BranchId == kurs.BranchId && c.Id != kurs.Id)
                .OrderBy(c => c.KursAdi)
                .Take(3)
                .ToListAsync()
        };

        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(idStr, out var uid))
        {
            vm.MyStatus = await _db.CourseEnrollments.AsNoTracking()
                .Where(e => e.CourseId == id && e.UserId == uid)
                .Select(e => e.Durum)
                .FirstOrDefaultAsync();

            var kullanici = await _db.Users.AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => new { u.AdSoyad, u.Email })
                .FirstOrDefaultAsync();

            if (kullanici != null)
            {
                vm.DefaultAdSoyad = kullanici.AdSoyad;
                vm.DefaultEmail = kullanici.Email;
            }
        }

        return View(vm);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> KursKayit(
        int courseId,
        string? adSoyad, string? email, string? tcNo, string? telefon)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        adSoyad = (adSoyad ?? "").Trim();
        email = (email ?? "").Trim();
        tcNo = (tcNo ?? "").Trim();
        telefon = (telefon ?? "").Trim();

        var kurs = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId && c.AktifMi);
        if (kurs == null)
        {
            TempData["Hata"] = "Kurs bulunamadı.";
            return RedirectToAction(nameof(Kurslar));
        }

        if (adSoyad.Length < 3 || !email.Contains('@') ||
            tcNo.Length != 11 || !tcNo.All(char.IsDigit) || telefon.Length < 10)
        {
            TempData["Hata"] = "Lütfen ad soyad, geçerli e-posta, 11 haneli TC No ve telefon numaranızı eksiksiz girin.";
            return RedirectToAction(nameof(KursDetay), new { id = courseId });
        }

        var onayliSayi = await _db.CourseEnrollments.CountAsync(e => e.CourseId == courseId && e.Durum == "onaylandi");
        if (onayliSayi >= kurs.Kontenjan)
        {
            TempData["Hata"] = "Kurs kontenjanı dolmuştur.";
            return RedirectToAction(nameof(KursDetay), new { id = courseId });
        }

        var mevcut = await _db.CourseEnrollments
            .FirstOrDefaultAsync(e => e.CourseId == courseId && e.UserId == uid);

        if (mevcut?.Durum == "bekliyor")
        {
            TempData["Hata"] = "Bu kurs için zaten onay bekleyen bir başvurunuz var.";
            return RedirectToAction(nameof(KursDetay), new { id = courseId });
        }

        if (mevcut?.Durum == "onaylandi")
        {
            TempData["Hata"] = "Bu kursa zaten kayıtlısınız.";
            return RedirectToAction(nameof(KursDetay), new { id = courseId });
        }

        try
        {
            if (mevcut != null)
            {
                mevcut.AdSoyad = adSoyad;
                mevcut.Email = email;
                mevcut.TcNo = tcNo;
                mevcut.Telefon = telefon;
                mevcut.Durum = "bekliyor";
            }
            else
            {
                _db.CourseEnrollments.Add(new CourseEnrollment
                {
                    CourseId = courseId,
                    UserId = uid,
                    AdSoyad = adSoyad,
                    Email = email,
                    TcNo = tcNo,
                    Telefon = telefon,
                    Durum = "bekliyor"
                });
            }

            await _db.SaveChangesAsync();
            await _audit.LogAsync(uid, "kurs", "Kurs başvurusu gönderildi", $"{kurs.KursAdi} ({adSoyad})");

            var mailGitti = await _email.GonderAsync(
                email,
                "Kurs Başvurunuz Gönderildi - Tirebolu Spor",
                $"""
                <h3>Sayın {Enc(adSoyad)},</h3>
                <p><strong>{Enc(kurs.KursAdi)}</strong> kursu için başvurunuz <strong>gönderilmiştir</strong> ve yönetici onayına sunulmuştur.</p>
                <p><strong>Gün / Saat:</strong> {Enc(kurs.GunSaat ?? "Belirtilmedi")}<br/>
                <strong>Salon / Yer:</strong> {Enc(kurs.SalonYer ?? "Belirtilmedi")}<br/>
                <strong>Eğitmen:</strong> {Enc(kurs.EgitmenAdi ?? "Belirtilmedi")}</p>
                <p>Değerlendirme tamamlandığında (kabul veya red durumunda) size e-posta ile bilgilendirme yapılacaktır.</p>
                <p>Tirebolu Gençlik ve Spor İlçe Merkezi</p>
                """);

            await AdminlereBildirAsync(
                "Yeni Kurs Başvurusu Onay Bekliyor - Tirebolu Spor",
                $"""
                <h3>Yeni Kurs Başvurusu</h3>
                <p><strong>Kurs:</strong> {Enc(kurs.KursAdi)}<br/>
                <strong>Ad Soyad:</strong> {Enc(adSoyad)}<br/>
                <strong>E-posta:</strong> {Enc(email)}<br/>
                <strong>TC No:</strong> {Enc(tcNo)}<br/>
                <strong>Telefon:</strong> {Enc(telefon)}</p>
                <p>Başvuruyu onaylamak veya reddetmek için Admin Paneli &gt; Kurslar ekranını açın.</p>
                """);

            TempData["BasvuruGonderildi"] = $"\"{kurs.KursAdi}\" kursu için başvurunuz gönderildi.";
            TempData["BasvuruDetay"] = mailGitti
                ? $"Bilgilendirme e-postası {email} adresine gönderildi. Yönetici onayladığında veya reddettiğinde tekrar haber verilecektir."
                : "Başvurunuz yönetici onayına iletildi. (SMTP ayarları eksik olduğu için e-posta gönderilemedi.)";
        }
        catch (DbUpdateException ex)
        {
            TempData["Hata"] = ex.InnerException?.Message ?? "Başvuru gönderilemedi.";
        }

        return RedirectToAction(nameof(KursDetay), new { id = courseId });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> KursIptal(int courseId)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var kayit = await _db.CourseEnrollments.Include(e => e.Course)
            .FirstOrDefaultAsync(e => e.CourseId == courseId && e.UserId == uid);

        if (kayit == null)
        {
            TempData["Hata"] = "Kurs kaydı bulunamadı.";
            return RedirectToAction(nameof(Kurslar));
        }

        var ad = kayit.Course?.KursAdi ?? $"Kurs #{courseId}";
        _db.CourseEnrollments.Remove(kayit);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(uid, "kurs", "Kurs kaydı/başvurusu iptal edildi", ad);
        TempData["Mesaj"] = $"\"{ad}\" kaydınız/başvurunuz iptal edildi.";

        return RedirectToAction(nameof(KursDetay), new { id = courseId });
    }

    // ---------- 3. Antrenman & Randevu Sayfası ----------
    public async Task<IActionResult> Antrenmanlar()
    {
        var vm = new AntrenmanlarVm
        {
            Branches = await _db.Branches.AsNoTracking().Where(b => b.AktifMi).OrderBy(b => b.Ad).ToListAsync(),
            Courses = await _db.Courses.AsNoTracking().Include(c => c.Branch)
                .Where(c => c.AktifMi).OrderBy(c => c.BranchId).ThenBy(c => c.KursAdi).ToListAsync()
        };

        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(idStr, out var uid))
        {
            vm.MyAppointments = await _db.Appointments.AsNoTracking()
                .Include(a => a.Branch)
                .Include(a => a.Course)
                .Where(a => a.UserId == uid)
                .OrderByDescending(a => a.RandevuTarihi)
                .ToListAsync();
        }

        return View(vm);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> RandevuAl(
        int branchId, int? courseId, DateTime randevuTarihi, string? notAciklama,
        string? adSoyad, string? email, string? tcNo, string? telefon)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        adSoyad = (adSoyad ?? "").Trim();
        email = (email ?? "").Trim();
        tcNo = (tcNo ?? "").Trim();
        telefon = (telefon ?? "").Trim();

        if (adSoyad.Length < 3 || !email.Contains('@') ||
            tcNo.Length != 11 || !tcNo.All(char.IsDigit) || telefon.Length < 10)
        {
            TempData["Hata"] = "Lütfen ad soyad, geçerli e-posta, 11 haneli TC No ve telefon numaranızı eksiksiz girin.";
            return RedirectToAction(nameof(Antrenmanlar));
        }

        if (randevuTarihi < DateTime.Now.AddMinutes(-5))
        {
            TempData["Hata"] = "Geçmiş bir tarih için randevu oluşturulamaz.";
            return RedirectToAction(nameof(Antrenmanlar));
        }

        try
        {
            _db.Appointments.Add(new Appointment
            {
                UserId = uid,
                BranchId = branchId,
                CourseId = courseId,
                RandevuTarihi = randevuTarihi,
                Durum = "bekliyor",
                NotAciklama = string.IsNullOrWhiteSpace(notAciklama) ? null : notAciklama.Trim(),
                AdSoyad = adSoyad,
                Email = email,
                TcNo = tcNo,
                Telefon = telefon
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(uid, "randevu", "Antrenman başvurusu gönderildi", $"{randevuTarihi:dd.MM.yyyy HH:mm} ({adSoyad})");

            var brans = await _db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId);
            var bransAdi = brans?.Ad ?? "Antrenman";

            var mailGitti = await _email.GonderAsync(
                email,
                "Antrenman Başvurunuz Gönderildi - Tirebolu Spor",
                $"""
                <h3>Sayın {Enc(adSoyad)},</h3>
                <p><strong>{Enc(bransAdi)}</strong> için <strong>{randevuTarihi:dd.MM.yyyy HH:mm}</strong> tarihli başvurunuz <strong>gönderilmiştir</strong> ve yönetici onayına sunulmuştur.</p>
                <p>Başvurunuz kabul edildiğinde veya reddedildiğinde size e-posta ile bilgilendirme yapılacaktır.</p>
                <p>Tirebolu Gençlik ve Spor İlçe Merkezi</p>
                """);

            await AdminlereBildirAsync(
                "Yeni Antrenman Başvurusu Onay Bekliyor - Tirebolu Spor",
                $"""
                <h3>Yeni Antrenman / Randevu Başvurusu</h3>
                <p><strong>Branş:</strong> {Enc(bransAdi)}<br/>
                <strong>Tarih / Saat:</strong> {randevuTarihi:dd.MM.yyyy HH:mm}<br/>
                <strong>Ad Soyad:</strong> {Enc(adSoyad)}<br/>
                <strong>E-posta:</strong> {Enc(email)}<br/>
                <strong>TC No:</strong> {Enc(tcNo)}<br/>
                <strong>Telefon:</strong> {Enc(telefon)}<br/>
                <strong>Not:</strong> {Enc(notAciklama ?? "-")}</p>
                <p>Başvuruyu onaylamak veya reddetmek için Admin Paneli &gt; Randevular ekranını açın.</p>
                """);

            TempData["BasvuruGonderildi"] = $"{bransAdi} ({randevuTarihi:dd.MM.yyyy HH:mm}) başvurunuz gönderildi.";
            TempData["BasvuruDetay"] = mailGitti
                ? $"Bilgilendirme e-postası {email} adresine gönderildi. Yönetici onayladığında veya reddettiğinde tekrar haber verilecektir."
                : "Başvurunuz yönetici onayına iletildi. (SMTP ayarları eksik olduğu için e-posta gönderilemedi.)";
        }
        catch (DbUpdateException ex)
        {
            TempData["Hata"] = ex.InnerException?.Message ?? "Bu tarih ve saatte başvuru alınamadı.";
        }

        return RedirectToAction(nameof(Antrenmanlar));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> RandevuIptal(int id)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var randevu = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == id && a.UserId == uid);
        if (randevu == null)
        {
            TempData["Hata"] = "Randevu bulunamadı.";
            return RedirectToAction(nameof(Antrenmanlar));
        }

        randevu.Durum = "iptal";
        await _db.SaveChangesAsync();
        await _audit.LogAsync(uid, "randevu", "Randevu iptal edildi", $"Randevu #{id}");
        TempData["Mesaj"] = "Randevunuz iptal edildi.";

        return RedirectToAction(nameof(Antrenmanlar));
    }

    // ---------- 4. Maçlar & Takımlar Sayfası ----------
    public async Task<IActionResult> Maclar()
    {
        var vm = new MaclarVm
        {
            Matches = await _db.Matches.AsNoTracking()
                .Include(m => m.Branch)
                .Include(m => m.EvSahibi)
                .Include(m => m.Deplasman)
                .OrderBy(m => m.MacTarihi)
                .ToListAsync(),
            Teams = await _db.Teams.AsNoTracking()
                .Include(t => t.Branch)
                .Where(t => t.AktifMi)
                .OrderBy(t => t.BranchId).ThenBy(t => t.TakimAdi)
                .ToListAsync(),
            Members = await _db.TeamMembers.AsNoTracking()
                .OrderBy(m => m.FormaNo)
                .ToListAsync()
        };

        return View(vm);
    }

    // ---------- 5. Program & Kadro Sayfası ----------
    public IActionResult Kurumsal() => View();
    public IActionResult Harita() => View();
}

public class HomeIndexVm
{
    public List<Branch> Branches { get; set; } = new();
    public int KursSayisi { get; set; }
    public int MacSayisi { get; set; }
    public int TakimSayisi { get; set; }
}

public class KurslarVm
{
    public int? SelectedBranchId { get; set; }
    public List<Branch> Branches { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public Dictionary<int, int> EnrollmentCounts { get; set; } = new();
    public Dictionary<int, string> MyCourseStatuses { get; set; } = new();
}

public class KursDetayVm
{
    public Course Course { get; set; } = null!;
    public int KayitliSayi { get; set; }
    public string? MyStatus { get; set; }
    public string? DefaultAdSoyad { get; set; }
    public string? DefaultEmail { get; set; }
    public List<Course> RelatedCourses { get; set; } = new();
}

public class AntrenmanlarVm
{
    public List<Branch> Branches { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<Appointment> MyAppointments { get; set; } = new();
}

public class MaclarVm
{
    public List<Match> Matches { get; set; } = new();
    public List<Team> Teams { get; set; } = new();
    public List<TeamMember> Members { get; set; } = new();
}