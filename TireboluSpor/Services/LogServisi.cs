using Microsoft.AspNetCore.Http;
using TireboluSpor.Data;
using TireboluSpor.Models;

namespace TireboluSpor.Services;

public class LogServisi : ILogServisi
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public LogServisi(AppDbContext context, IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task KaydetAsync(
        string islemTuru,
        string detay,
        int? kullaniciId = null,
        string? ipAdresi = null,
        bool basariliMi = true)
    {
        var cozumlenenIp = ipAdresi
            ?? _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

        var log = new LogKaydi
        {
            IslemTuru = islemTuru,
            Detay = detay,
            KullaniciId = kullaniciId,
            IpAdresi = cozumlenenIp,
            BasariliMi = basariliMi,
            OlusturulmaTarihi = DateTime.UtcNow
        };

        _context.Add(log);
        await _context.SaveChangesAsync();
    }
}
