using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;

namespace TireboluSpor.Services;

public record WeatherResult(
    bool Ok, string? Provider, double? Temp, double? Wind, string? Description, string? Error, string? Raw);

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

    private static WeatherResult? _cache;
    private static DateTime _cacheTime = DateTime.MinValue;
    private static int _cacheKey;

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
        >= 95 and <= 99 => "Gök gürültülü fırtına",
        _ => "Bilinmiyor"
    };
}
