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

    public HomeController(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    // ---------- 1. Sade Ana Sayfa ----------
    public async Task<IActionResult> Index()
    {
        var vm = new HomeIndexVm
        {
            Branches = await _db.Branches.AsNoTracking().Where(b => b.AktifMi).OrderBy(b => b.Ad).ToListAsync(),
            KursSayisi = await _db.Courses.AsNoTracking().CountAsync(c => c.AktifMi),
            MacSayisi = await _db.Matches.AsNoTracking().CountAsync(m => m.Durum == "planlandi"),
            TakimSayisi = await _db.Teams.AsNoTracking().CountAsync(t => t.AktifMi)
        };
        return View(vm);
    }

    // ---------- 2. Kurslar Sayfası ----------
    public async Task<IActionResult> Kurslar(int? branchId = null)
    {
        var vm = new KurslarVm
        {
            SelectedBranchId = branchId,
            Branches = await _db.Branches.AsNoTracking().Where(b => b.AktifMi).OrderBy(b => b.Ad).ToListAsync(),
            Courses = await _db.Courses.AsNoTracking()
                .Include(c => c.Branch)
                .Where(c => c.AktifMi && (branchId == null || c.BranchId == branchId))
                .OrderBy(c => c.BranchId).ThenBy(c => c.KursAdi)
                .ToListAsync(),
            EnrollmentCounts = await _db.CourseEnrollments.AsNoTracking()
                .GroupBy(e => e.CourseId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count)
        };

        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(idStr, out var uid))
        {
            vm.MyCourseIds = (await _db.CourseEnrollments.AsNoTracking()
                .Where(e => e.UserId == uid)
                .Select(e => e.CourseId)
                .ToListAsync()).ToHashSet();
        }

        return View(vm);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> KursKayit(int courseId, int? branchId = null)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var kurs = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId && c.AktifMi);
        if (kurs == null)
        {
            TempData["Hata"] = "Kurs bulunamadı.";
            return RedirectToAction(nameof(Kurslar), new { branchId });
        }

        if (await _db.CourseEnrollments.AnyAsync(e => e.CourseId == courseId && e.UserId == uid))
        {
            TempData["Hata"] = "Bu kursa zaten kayıtlısınız.";
            return RedirectToAction(nameof(Kurslar), new { branchId });
        }

        try
        {
            _db.CourseEnrollments.Add(new CourseEnrollment { CourseId = courseId, UserId = uid });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(uid, "kurs", "Kursa kayıt olundu", kurs.KursAdi);
            TempData["Mesaj"] = $"\"{kurs.KursAdi}\" kursuna kaydınız yapıldı.";
        }
        catch (DbUpdateException ex)
        {
            TempData["Hata"] = ex.InnerException?.Message ?? "Kayıt tamamlanamadı.";
        }

        return RedirectToAction(nameof(Kurslar), new { branchId });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> KursIptal(int courseId, int? branchId = null)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var kayit = await _db.CourseEnrollments.Include(e => e.Course)
            .FirstOrDefaultAsync(e => e.CourseId == courseId && e.UserId == uid);

        if (kayit == null)
        {
            TempData["Hata"] = "Kurs kaydı bulunamadı.";
            return RedirectToAction(nameof(Kurslar), new { branchId });
        }

        var ad = kayit.Course?.KursAdi ?? $"Kurs #{courseId}";
        _db.CourseEnrollments.Remove(kayit);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(uid, "kurs", "Kurs kaydı iptal edildi", ad);
        TempData["Mesaj"] = $"\"{ad}\" kaydınız iptal edildi.";

        return RedirectToAction(nameof(Kurslar), new { branchId });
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
    public async Task<IActionResult> RandevuAl(int branchId, int? courseId, DateTime randevuTarihi, string? notAciklama)
    {
        var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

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
                NotAciklama = string.IsNullOrWhiteSpace(notAciklama) ? null : notAciklama.Trim()
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(uid, "randevu", "Antrenman randevusu alındı", randevuTarihi.ToString("dd.MM.yyyy HH:mm"));
            TempData["Mesaj"] = "Antrenman randevunuz oluşturuldu, onay bekliyor.";
        }
        catch (DbUpdateException ex)
        {
            TempData["Hata"] = ex.InnerException?.Message ?? "Bu tarih ve saatte randevu alınamadı.";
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
    public HashSet<int> MyCourseIds { get; set; } = new();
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