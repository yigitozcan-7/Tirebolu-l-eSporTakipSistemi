using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;

namespace TireboluSpor.Services;

public class AppointmentAutomationService : BackgroundService
{
    private static readonly TimeSpan KontrolAraligi = TimeSpan.FromMinutes(5);
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] OnayliDurumlar = new[] { "onaylandi", "onaylandı" };
    private static readonly string[] PlanliMacDurumlari = new[] { "planlandi", "planlandı" };

    private static readonly string[] VarsayilanAcikBranslar =
    {
        "futbol", "halı saha", "hali saha", "tenis", "atletizm",
        "plaj voleybolu", "kürek", "kurek", "bisiklet", "oryantiring"
    };

    private static readonly string[] KapaliKelimeler =
    {
        "kapalı", "kapali", "salon", "havuz", "yüzme", "yuzme",
        "fitness", "jimnastik", "masa tenisi", "satranç", "satranc",
        "tekvando", "taekwondo", "karate", "judo", "güreş", "gures", "boks"
    };

    private static readonly string[] AcikYerKelimeleri =
    {
        "açık", "acik", "stad", "stadyum", "halı saha", "hali saha",
        "saha", "kort", "çim", "cim", "parkur"
    };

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
            var weatherService = scope.ServiceProvider.GetRequiredService<WeatherService>();
            var auditService = scope.ServiceProvider.GetRequiredService<AuditService>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            var simdi = DateTime.Now;

            await GecmisBekleyenleriKapatAsync(db, simdi, ct);
            await HatirlatmalariGonderAsync(db, emailService, simdi, ct);

            try
            {
                await HavaUyarilariniKontrolEtAsync(db, weatherService, emailService, auditService, config, simdi, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Hava durumu uyarı kontrolü sırasında hata oluştu.");
            }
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

    private async Task HavaUyarilariniKontrolEtAsync(
        AppDbContext db,
        WeatherService weatherService,
        EmailService emailService,
        AuditService auditService,
        IConfiguration config,
        DateTime simdi,
        CancellationToken ct)
    {
        var saatPenceresi = ConfigInt(config, "WeatherAlerts:SaatPenceresi", 3);
        if (saatPenceresi < 1) saatPenceresi = 3;

        var yagisOlasilikEsigi = ConfigInt(config, "WeatherAlerts:YagisOlasilikEsigi", 60);
        var yagisMmEsigi = ConfigDouble(config, "WeatherAlerts:YagisMmEsigi", 1.0);
        var ruzgarEsigiKmh = ConfigDouble(config, "WeatherAlerts:RuzgarEsigiKmh", 40.0);
        var acikBranslar = AcikBranslariAl(config);
        var ustSinir = simdi.AddHours(saatPenceresi);

        var randevuAdaylari = await db.Appointments
            .Include(r => r.Branch)
            .Include(r => r.Course)
            .Where(r => OnayliDurumlar.Contains(r.Durum)
                        && r.RandevuTarihi > simdi
                        && r.RandevuTarihi <= ustSinir
                        && !r.HavaUyariGonderildi)
            .ToListAsync(ct);

        var acikRandevular = randevuAdaylari
            .Where(r => AcikSahaMi(r.Branch?.Ad, r.Course?.SalonYer, acikBranslar))
            .ToList();

        var macAdaylari = await db.Matches
            .Include(m => m.Branch)
            .Include(m => m.EvSahibi)
            .Include(m => m.Deplasman)
            .Where(m => PlanliMacDurumlari.Contains(m.Durum)
                        && m.MacTarihi > simdi
                        && m.MacTarihi <= ustSinir
                        && !m.HavaUyariGonderildi)
            .ToListAsync(ct);

        var acikMaclar = macAdaylari
            .Where(m => AcikSahaMi(m.Branch?.Ad, m.SahaVeyaSalon, acikBranslar))
            .ToList();

        if (acikRandevular.Count == 0 && acikMaclar.Count == 0)
            return;

        var gerekliGun = Math.Clamp((int)(ustSinir.Date - simdi.Date).TotalDays + 1, 2, 7);
        var tahminler = await weatherService.GetHourlyForecastAsync(gerekliGun, ct);
        if (tahminler.Count == 0)
            return;

        var adminSatirlari = new List<string>();

        foreach (var r in acikRandevular)
        {
            var risk = WeatherService.RiskDegerlendir(
                tahminler, r.RandevuTarihi, yagisOlasilikEsigi, yagisMmEsigi, ruzgarEsigiKmh);
            if (risk == null)
                continue;

            var brans = r.Branch?.Ad ?? "Spor";
            var yer = string.IsNullOrWhiteSpace(r.Course?.SalonYer) ? brans : r.Course.SalonYer;
            var tarihStr = r.RandevuTarihi.ToString("dd.MM.yyyy HH:mm");
            var sicaklikStr = risk.Slot.Temp is double t ? $"{t.ToString("0.#", TrCulture)}°C" : "-";

            var kullaniciMailOk = false;
            if (emailService.YapilandirildiMi && !string.IsNullOrWhiteSpace(r.Email))
            {
                var konu = $"Tirebolu Spor – Hava Durumu Uyarısı ({tarihStr})";
                var html = $"""
                    <p>Merhaba <strong>{WebUtility.HtmlEncode(r.AdSoyad)}</strong>,</p>
                    <p>Açık saha randevunuz için olumsuz hava koşulları tahmin edilmektedir:</p>
                    <ul>
                        <li><strong>Branş / Yer:</strong> {WebUtility.HtmlEncode(yer)}</li>
                        <li><strong>Tarih &amp; Saat:</strong> {tarihStr}</li>
                        <li><strong>Tahmin:</strong> {WebUtility.HtmlEncode(risk.Slot.Description)} ({sicaklikStr})</li>
                        <li><strong>Uyarı Nedeni:</strong> {WebUtility.HtmlEncode(risk.Nedenler)}</li>
                    </ul>
                    <p>Saat değişikliği veya iptal bilgisi için tesis yönetimiyle iletişime geçebilirsiniz.</p>
                    """;
                kullaniciMailOk = await emailService.GonderAsync(r.Email, konu, html);
            }

            r.HavaUyariGonderildi = true;
            var mailDurum = !emailService.YapilandirildiMi
                ? "SMTP kapalı"
                : (kullaniciMailOk ? "gönderildi" : "gönderilemedi");

            await auditService.LogAsync(
                null,
                "hava_uyari",
                "Açık saha randevusu hava uyarısı",
                $"#{r.Id} {r.AdSoyad} | {yer} | {tarihStr} | {risk.Nedenler} | Mail: {mailDurum}");

            adminSatirlari.Add($"""
                <tr>
                    <td style="padding:6px 8px;border:1px solid #ddd;">Randevu #{r.Id}</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{WebUtility.HtmlEncode(r.AdSoyad)} ({WebUtility.HtmlEncode(brans)})</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{WebUtility.HtmlEncode(yer)}</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{tarihStr}</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{WebUtility.HtmlEncode(risk.Nedenler)} ({sicaklikStr}) · Kullanıcı mail: {mailDurum}</td>
                </tr>
                """);
        }

        foreach (var m in acikMaclar)
        {
            var risk = WeatherService.RiskDegerlendir(
                tahminler, m.MacTarihi, yagisOlasilikEsigi, yagisMmEsigi, ruzgarEsigiKmh);
            if (risk == null)
                continue;

            var macAdi = $"{m.EvSahibi?.TakimAdi ?? "Ev Sahibi"} - {m.Deplasman?.TakimAdi ?? "Deplasman"}";
            var brans = m.Branch?.Ad ?? "Spor";
            var yer = string.IsNullOrWhiteSpace(m.SahaVeyaSalon) ? brans : m.SahaVeyaSalon;
            var tarihStr = m.MacTarihi.ToString("dd.MM.yyyy HH:mm");
            var sicaklikStr = risk.Slot.Temp is double t ? $"{t.ToString("0.#", TrCulture)}°C" : "-";

            m.HavaUyariGonderildi = true;

            await auditService.LogAsync(
                null,
                "hava_uyari",
                "Açık saha maçı hava uyarısı",
                $"#{m.Id} {macAdi} ({brans}) | {yer} | {tarihStr} | {risk.Nedenler}");

            adminSatirlari.Add($"""
                <tr>
                    <td style="padding:6px 8px;border:1px solid #ddd;">Maç #{m.Id}</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{WebUtility.HtmlEncode(macAdi)} ({WebUtility.HtmlEncode(brans)})</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{WebUtility.HtmlEncode(yer)}</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{tarihStr}</td>
                    <td style="padding:6px 8px;border:1px solid #ddd;">{WebUtility.HtmlEncode(risk.Nedenler)} ({sicaklikStr})</td>
                </tr>
                """);
        }

        if (adminSatirlari.Count == 0)
            return;

        _logger.LogInformation("{Sayi} adet açık saha etkinliği için hava uyarısı oluşturuldu.", adminSatirlari.Count);

        var adminMailleri = AdminMailleriniAl(config);
        if (!emailService.YapilandirildiMi || adminMailleri.Count == 0)
        {
            _logger.LogWarning("Hava uyarısı loglandı ancak SMTP veya geçerli admin e-posta adresi bulunamadığı için özet mail atlandı.");
            return;
        }

        var adminKonu = $"Tirebolu Spor – Admin Hava Uyarısı ({adminSatirlari.Count} etkinlik)";
        var adminHtml = $"""
            <p>Tirebolu için önümüzdeki <strong>{saatPenceresi} saat</strong> içinde açık saha etkinliklerinde olumsuz hava koşulları bekleniyor:</p>
            <table style="border-collapse:collapse;width:100%;font-size:14px;">
                <thead>
                    <tr style="background:#f3f4f6;text-align:left;">
                        <th style="padding:6px 8px;border:1px solid #ddd;">Tür</th>
                        <th style="padding:6px 8px;border:1px solid #ddd;">Kişi / Maç</th>
                        <th style="padding:6px 8px;border:1px solid #ddd;">Saha / Branş</th>
                        <th style="padding:6px 8px;border:1px solid #ddd;">Tarih</th>
                        <th style="padding:6px 8px;border:1px solid #ddd;">Uyarı Detayı</th>
                    </tr>
                </thead>
                <tbody>
                    {string.Join("\n", adminSatirlari)}
                </tbody>
            </table>
            <p style="margin-top:12px;">Gerekirse randevu/maç saatlerini panelden güncelleyebilirsiniz.</p>
            """;

        foreach (var adres in adminMailleri)
            await emailService.GonderAsync(adres, adminKonu, adminHtml);
    }

    private static bool AcikSahaMi(string? bransAdi, string? sahaVeyaSalon, string[] acikBranslar)
    {
        var yer = (sahaVeyaSalon ?? "").Trim().ToLower(TrCulture);
        var brans = (bransAdi ?? "").Trim().ToLower(TrCulture);

        if (yer.Length > 0)
        {
            if (yer.Contains("açık") || yer.Contains("acik"))
                return true;
            if (KapaliKelimeler.Any(k => yer.Contains(k)))
                return false;
            if (AcikYerKelimeleri.Any(k => yer.Contains(k)))
                return true;
        }

        if (brans.Length == 0)
            return false;

        if (KapaliKelimeler.Any(k => brans.Contains(k)))
            return false;

        return acikBranslar.Any(b => brans.Contains(b));
    }

    private static List<string> AdminMailleriniAl(IConfiguration config)
    {
        var sonuc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static void Ekle(HashSet<string> hedef, string? adres)
        {
            adres = (adres ?? "").Trim();
            if (adres.Contains('@') && !adres.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
                hedef.Add(adres);
        }

        var dizi = config.GetSection("WeatherAlerts:AdminEmails").GetChildren()
            .Select(x => x.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToList();

        if (dizi.Count > 0)
        {
            foreach (var item in dizi)
                Ekle(sonuc, item);
        }
        else
        {
            var tekli = config["WeatherAlerts:AdminEmails"];
            if (!string.IsNullOrWhiteSpace(tekli))
            {
                foreach (var parca in tekli.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    Ekle(sonuc, parca);
            }
        }

        // Özel adres tanımlanmadıysa SMTP gönderici adresini admin alıcısı olarak kullan
        if (sonuc.Count == 0)
        {
            Ekle(sonuc, config["Smtp:FromEmail"]);
            if (sonuc.Count == 0)
                Ekle(sonuc, config["Smtp:User"]);
        }

        return sonuc.ToList();
    }

    private static string[] AcikBranslariAl(IConfiguration config)
    {
        var liste = config.GetSection("WeatherAlerts:AcikSahaBranslari").GetChildren()
            .Select(x => (x.Value ?? "").Trim().ToLower(TrCulture))
            .Where(v => v.Length > 0)
            .ToArray();

        return liste.Length > 0 ? liste : VarsayilanAcikBranslar;
    }

    private static int ConfigInt(IConfiguration config, string key, int varsayilan) =>
        int.TryParse(config[key], out var val) ? val : varsayilan;

    private static double ConfigDouble(IConfiguration config, string key, double varsayilan) =>
        double.TryParse(config[key], NumberStyles.Any, CultureInfo.InvariantCulture, out var val)
            ? val
            : varsayilan;
}