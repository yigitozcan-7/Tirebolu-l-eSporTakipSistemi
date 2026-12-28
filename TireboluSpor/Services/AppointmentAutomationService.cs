using System.Net;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;

namespace TireboluSpor.Services;

public class AppointmentAutomationService : BackgroundService
{
    private static readonly TimeSpan KontrolAraligi = TimeSpan.FromMinutes(5);
    private static readonly string[] OnayliDurumlar = new[] { "onaylandi", "onaylandı" };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AppointmentAutomationService> _logger;

    public AppointmentAutomationService(
        IServiceScopeFactory scopeFactory,
        ILogger<AppointmentAutomationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Uygulama açılışından 15 sn sonra ilk kontrolü yap
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            await CalistirAsync(stoppingToken);

            using var timer = new PeriodicTimer(KontrolAraligi);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await CalistirAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanırken normal çıkış
        }
    }

    private async Task CalistirAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var emailService = scope.ServiceProvider.GetRequiredService<EmailService>();

            var simdi = DateTime.Now;

            await GecmisBekleyenleriKapatAsync(db, simdi, ct);
            await HatirlatmalariGonderAsync(db, emailService, simdi, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Randevu otomasyonu çalışırken hata oluştu.");
        }
    }

    private async Task GecmisBekleyenleriKapatAsync(AppDbContext db, DateTime simdi, CancellationToken ct)
    {
        var gecmisler = await db.Appointments
            .Where(r => r.Durum == "bekliyor" && r.RandevuTarihi < simdi)
            .ToListAsync(ct);

        if (gecmisler.Count == 0)
            return;

        foreach (var r in gecmisler)
        {
            r.Durum = "iptal"; // Ayrı durum istersen "suresi_doldu" yazabilirsin
            var otoNot = "Otomatik iptal: randevu saati geçti.";
            r.NotAciklama = string.IsNullOrWhiteSpace(r.NotAciklama)
                ? otoNot
                : $"{r.NotAciklama} | {otoNot}";
        }

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("{Sayi} adet süresi geçmiş bekleyen randevu kapatıldı.", gecmisler.Count);
    }

    private async Task HatirlatmalariGonderAsync(
        AppDbContext db,
        EmailService emailService,
        DateTime simdi,
        CancellationToken ct)
    {
        if (!emailService.YapilandirildiMi)
        {
            _logger.LogWarning("SMTP ayarları eksik olduğu için randevu hatırlatma mailleri atlandı.");
            return;
        }

        var ustSinir = simdi.AddHours(24);

        var adaylar = await db.Appointments
            .Where(r => OnayliDurumlar.Contains(r.Durum)
                        && r.RandevuTarihi > simdi
                        && r.RandevuTarihi <= ustSinir
                        && (!r.Hatirlatma24Gonderildi || !r.Hatirlatma2Gonderildi))
            .ToListAsync(ct);

        foreach (var r in adaylar)
        {
            var kalan = r.RandevuTarihi - simdi;
            var tarihStr = r.RandevuTarihi.ToString("dd.MM.yyyy HH:mm");
            var adSoyad = WebUtility.HtmlEncode(r.AdSoyad);

            // 24 saatlik hatırlatma (son 2 saate girmediyse)
            if (!r.Hatirlatma24Gonderildi && kalan > TimeSpan.FromHours(2))
            {
                var konu = "Tirebolu Spor – Randevu Hatırlatması (24 Saat Kaldı)";
                var html = $"""
                    <p>Merhaba <strong>{adSoyad}</strong>,</p>
                    <p>Onaylanmış spor/antrenman randevunuzu hatırlatmak isteriz:</p>
                    <p><strong>Tarih &amp; Saat:</strong> {tarihStr}</p>
                    <p>Katılamayacaksanız lütfen önceden iptal edin. İyi çalışmalar dileriz.</p>
                    """;

                if (await emailService.GonderAsync(r.Email, konu, html))
                {
                    r.Hatirlatma24Gonderildi = true;
                    await db.SaveChangesAsync(ct);
                }
            }
            // 2 saatlik hatırlatma
            else if (!r.Hatirlatma2Gonderildi && kalan <= TimeSpan.FromHours(2))
            {
                var konu = "Tirebolu Spor – Randevunuz Yaklaşıyor (2 Saat Kaldı)";
                var html = $"""
                    <p>Merhaba <strong>{adSoyad}</strong>,</p>
                    <p>Randevunuza 2 saatten az kaldı:</p>
                    <p><strong>Tarih &amp; Saat:</strong> {tarihStr}</p>
                    <p>Sizi tesisimizde bekliyoruz.</p>
                    """;

                if (await emailService.GonderAsync(r.Email, konu, html))
                {
                    // Onay son 2 saatte verildiyse 24 saat maili de artık gereksizdir
                    r.Hatirlatma24Gonderildi = true;
                    r.Hatirlatma2Gonderildi = true;
                    await db.SaveChangesAsync(ct);
                }
            }
        }
    }
}