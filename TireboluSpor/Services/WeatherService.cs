using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;

namespace TireboluSpor.Services;

public record WeatherResult(
    bool Ok, string? Provider, double? Temp, double? Wind, string? Description, string? Error, string? Raw);

public record HourlyWeatherForecast(
    DateTime Time,
    double? Temp,
    double? WindKmh,
    int? PrecipitationProbability,
    double? PrecipitationMm,
    int WeatherCode,
    string Description);

public record WeatherRiskResult(
    bool RiskliMi,
    string Nedenler,
    HourlyWeatherForecast Slot);

/// <summary>
/// Hava durumu API'si koda gömülü DEĞİL. Aktif sağlayıcı api_providers tablosundan okunur;
/// admin panelinden değiştirilince kod değişmeden yeni API kullanılır.
/// Endpoint içinde {lat}, {lon}, {key} yer tutucuları kullanılabilir.
/// Yer tutucu yoksa Open-Meteo biçimi (latitude, longitude, current_weather) eklenir.
/// </summary>
public class WeatherService
{
    // Tirebolu / Giresun
    private const double Lat = 41.0069;
    private const double Lon = 38.8167;
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");

    private static WeatherResult? _cache;
    private static DateTime _cacheTime = DateTime.MinValue;
    private static int _cacheKey;

    private static readonly object _hourlyCacheLock = new();
    private static IReadOnlyList<HourlyWeatherForecast>? _hourlyCache;
    private static DateTime _hourlyCacheTime = DateTime.MinValue;
    private static int _hourlyCacheDays;

    private readonly HttpClient _http;
    private readonly AppDbContext _db;

    public WeatherService(HttpClient http, AppDbContext db)
    {
        _http = http;
        _db = db;
    }

    public async Task<WeatherResult> GetAsync()
    {
        var p = await _db.ApiProviders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Kategori == "weather" && x.AktifMi);
        if (p == null)
            return new(false, null, null, null, null, "Aktif bir hava durumu API'si tanımlı değil.", null);

        // 10 dakikalık önbellek (aynı sağlayıcı ve ayarlar için)
        var key = HashCode.Combine(p.Id, p.BaseUrl, p.Endpoint, p.ApiKey, p.GuncellemeTarihi);
        if (_cache != null && _cacheKey == key && DateTime.UtcNow - _cacheTime < TimeSpan.FromMinutes(10))
            return _cache;

        try
        {
            var inv = CultureInfo.InvariantCulture;
            var lat = Lat.ToString(inv);
            var lon = Lon.ToString(inv);
            var path = p.Endpoint ?? "";
            var url = p.BaseUrl.TrimEnd('/') + path;

            if (path.Contains("{lat}") || path.Contains("{lon}") || path.Contains("{key}"))
            {
                url = url.Replace("{lat}", lat).Replace("{lon}", lon)
                         .Replace("{key}", Uri.EscapeDataString(p.ApiKey ?? ""));
            }
            else
            {
                url += (path.Contains('?') ? "&" : "?") + $"latitude={lat}&longitude={lon}&current_weather=true";
            }

            using var req = new HttpRequestMessage(new HttpMethod(p.HttpMethod), url);
            using var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync();

            var result = Parse(p.SaglayiciAdi, json);
            _cache = result;
            _cacheKey = key;
            _cacheTime = DateTime.UtcNow;
            return result;
        }
        catch (Exception ex)
        {
            return new(false, p.SaglayiciAdi, null, null, null, "Hava durumu alınamadı: " + ex.Message, null);
        }
    }

    /// <summary>
    /// Otomasyon uyarıları için Tirebolu saatlik tahminlerini Open-Meteo üzerinden çeker (15 dk önbellekli).
    /// </summary>
    public async Task<IReadOnlyList<HourlyWeatherForecast>> GetHourlyForecastAsync(
        int forecastDays = 2, CancellationToken ct = default)
    {
        forecastDays = Math.Clamp(forecastDays, 1, 7);

        lock (_hourlyCacheLock)
        {
            if (_hourlyCache != null
                && _hourlyCacheDays >= forecastDays
                && DateTime.UtcNow - _hourlyCacheTime < TimeSpan.FromMinutes(15))
            {
                return _hourlyCache;
            }
        }

        var inv = CultureInfo.InvariantCulture;
        var url = "https://api.open-meteo.com/v1/forecast"
            + $"?latitude={Lat.ToString(inv)}&longitude={Lon.ToString(inv)}"
            + "&hourly=temperature_2m,precipitation_probability,precipitation,weather_code,wind_speed_10m"
            + "&wind_speed_unit=kmh&timezone=Europe%2FIstanbul"
            + $"&forecast_days={forecastDays}";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);

        var parsed = ParseHourly(json);
        lock (_hourlyCacheLock)
        {
            _hourlyCache = parsed;
            _hourlyCacheDays = forecastDays;
            _hourlyCacheTime = DateTime.UtcNow;
        }

        return parsed;
    }

    /// <summary>
    /// Verilen randevu/maç saatine denk gelen tahmin dilimlerini eşiklerle kontrol eder. Risk yoksa null döner.
    /// </summary>
    public static WeatherRiskResult? RiskDegerlendir(
        IReadOnlyList<HourlyWeatherForecast> saatlikTahminler,
        DateTime hedefTarih,
        int yagisOlasilikEsigi = 60,
        double yagisMmEsigi = 1.0,
        double ruzgarEsigiKmh = 40.0)
    {
        if (saatlikTahminler.Count == 0)
            return null;

        var basSaat = new DateTime(hedefTarih.Year, hedefTarih.Month, hedefTarih.Day, hedefTarih.Hour, 0, 0);
        var bitSaat = hedefTarih.Minute > 0 ? basSaat.AddHours(1) : basSaat;

        var adaylar = saatlikTahminler
            .Where(s => s.Time >= basSaat && s.Time <= bitSaat)
            .ToList();

        if (adaylar.Count == 0)
        {
            var enYakin = saatlikTahminler
                .OrderBy(s => Math.Abs((s.Time - hedefTarih).TotalMinutes))
                .FirstOrDefault();

            if (enYakin != null && Math.Abs((enYakin.Time - hedefTarih).TotalMinutes) <= 90)
                adaylar.Add(enYakin);
        }

        WeatherRiskResult? enRiskli = null;
        (int Oncelik, double Mm, int Olasilik, double Ruzgar) enIyiSkor = (0, -1, -1, -1);

        foreach (var slot in adaylar)
        {
            var nedenler = new List<string>();
            var firtinaMi = slot.WeatherCode is >= 95 and <= 99;
            var kuvvetliYagisMi = slot.WeatherCode is (>= 63 and <= 67) or (>= 73 and <= 77)
                                                     or (>= 80 and <= 82) or (>= 85 and <= 86);

            if (firtinaMi || kuvvetliYagisMi)
                nedenler.Add(slot.Description);

            if (slot.PrecipitationProbability is int prob && prob >= yagisOlasilikEsigi)
                nedenler.Add($"yağış olasılığı %{prob}");

            if (slot.PrecipitationMm is double mm && mm >= yagisMmEsigi)
                nedenler.Add($"yağış {mm.ToString("0.0", TrCulture)} mm/saat");

            if (slot.WindKmh is double ruzgar && ruzgar >= ruzgarEsigiKmh)
                nedenler.Add($"rüzgar {ruzgar.ToString("0", TrCulture)} km/s");

            if (nedenler.Count == 0)
                continue;

            var skor = (
                Oncelik: firtinaMi ? 3 : kuvvetliYagisMi ? 2 : 1,
                Mm: slot.PrecipitationMm ?? 0,
                Olasilik: slot.PrecipitationProbability ?? 0,
                Ruzgar: slot.WindKmh ?? 0
            );

            if (enRiskli == null || skor.CompareTo(enIyiSkor) > 0)
            {
                enIyiSkor = skor;
                enRiskli = new WeatherRiskResult(true, string.Join(", ", nedenler), slot);
            }
        }

        return enRiskli;
    }

    private static IReadOnlyList<HourlyWeatherForecast> ParseHourly(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (!root.TryGetProperty("hourly", out var hourly)
            || !hourly.TryGetProperty("time", out var times)
            || times.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<HourlyWeatherForecast>();
        }

        hourly.TryGetProperty("temperature_2m", out var temps);
        hourly.TryGetProperty("wind_speed_10m", out var winds);
        hourly.TryGetProperty("precipitation_probability", out var probs);
        hourly.TryGetProperty("precipitation", out var precs);
        hourly.TryGetProperty("weather_code", out var codes);

        var list = new List<HourlyWeatherForecast>(times.GetArrayLength());

        for (var i = 0; i < times.GetArrayLength(); i++)
        {
            var timeStr = times[i].ValueKind == JsonValueKind.String ? times[i].GetString() : null;
            if (string.IsNullOrWhiteSpace(timeStr))
                continue;

            if (!DateTime.TryParseExact(timeStr, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                && !DateTime.TryParse(timeStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                continue;
            }

            var code = GetNullableInt(codes, i) ?? -1;
            list.Add(new HourlyWeatherForecast(
                Time: dt,
                Temp: GetNullableDouble(temps, i),
                WindKmh: GetNullableDouble(winds, i),
                PrecipitationProbability: GetNullableInt(probs, i),
                PrecipitationMm: GetNullableDouble(precs, i),
                WeatherCode: code,
                Description: CodeToText(code)
            ));
        }

        return list;
    }

    private static double? GetNullableDouble(JsonElement arr, int index) =>
        arr.ValueKind == JsonValueKind.Array
        && index < arr.GetArrayLength()
        && arr[index].ValueKind == JsonValueKind.Number
            ? arr[index].GetDouble()
            : null;

    private static int? GetNullableInt(JsonElement arr, int index) =>
        arr.ValueKind == JsonValueKind.Array
        && index < arr.GetArrayLength()
        && arr[index].ValueKind == JsonValueKind.Number
            ? arr[index].GetInt32()
            : null;

    private static WeatherResult Parse(string provider, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Open-Meteo biçimi
        if (root.TryGetProperty("current_weather", out var cw))
        {
            var t = cw.TryGetProperty("temperature", out var te) ? te.GetDouble() : (double?)null;
            var w = cw.TryGetProperty("windspeed", out var we) ? we.GetDouble() : (double?)null;
            var code = cw.TryGetProperty("weathercode", out var ce) ? ce.GetInt32() : -1;
            return new(true, provider, t, w, CodeToText(code), null, null);
        }

        // OpenWeatherMap biçimi
        if (root.TryGetProperty("main", out var main) && main.TryGetProperty("temp", out var temp))
        {
            double? wind = root.TryGetProperty("wind", out var wi) && wi.TryGetProperty("speed", out var ws)
                ? ws.GetDouble() : null;
            string? desc = null;
            if (root.TryGetProperty("weather", out var arr) && arr.ValueKind == JsonValueKind.Array && arr.GetArrayLength() > 0
                && arr[0].TryGetProperty("description", out var d))
                desc = d.GetString();
            return new(true, provider, temp.GetDouble(), wind, desc, null, null);
        }

        // Bilinmeyen biçim: ham veriyi kısaltıp göster
        return new(true, provider, null, null, null, null, json.Length > 300 ? json[..300] + "…" : json);
    }

    private static string CodeToText(int code) => code switch
    {
        0 => "Açık",
        1 or 2 or 3 => "Parçalı bulutlu",
        45 or 48 => "Sisli",
        >= 51 and <= 57 => "Çisenti",
        >= 61 and <= 67 => "Yağmurlu",
        >= 71 and <= 77 => "Karlı",
        >= 80 and <= 82 => "Sağanak yağışlı",
        >= 85 and <= 86 => "Kar sağanağı",
        >= 95 and <= 99 => "Gök gürültülü fırtına",
        _ => "Bilinmiyor"
    };
}