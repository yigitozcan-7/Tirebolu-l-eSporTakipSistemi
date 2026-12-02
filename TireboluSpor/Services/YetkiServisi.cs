using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Models;

namespace TireboluSpor.Services;

public class YetkiServisi : IYetkiServisi
{
    private readonly AppDbContext _context;
    private readonly ILogServisi _logServisi;

    public YetkiServisi(AppDbContext context, ILogServisi logServisi)
    {
        _context = context;
        _logServisi = logServisi;
    }

    public async Task<int> TalepOlusturAsync(
        int talepEdenKullaniciId,
        int hedefKullaniciId,
        string talepEdilenRol,
        string? gerekce = null)
    {
        var talep = new YetkiTalebi
        {
            TalepEdenKullaniciId = talepEdenKullaniciId,
            HedefKullaniciId = hedefKullaniciId,
            TalepEdilenRol = talepEdilenRol,
            Gerekce = gerekce,
            Durum = "Beklemede",
            OlusturulmaTarihi = DateTime.UtcNow
        };

        _context.Add(talep);
        await _context.SaveChangesAsync();

        await _logServisi.KaydetAsync(
            islemTuru: "YetkiTalebiOlusturuldu",
            detay: $"Kullanıcı #{hedefKullaniciId} için '{talepEdilenRol}' yetki talebi açıldı.",
            kullaniciId: talepEdenKullaniciId);

        return talep.Id;
    }

    public async Task<bool> TalepOnaylaAsync(int talepId, int onaylayanKullaniciId)
    {
        var talep = await _context.FindAsync<YetkiTalebi>(talepId);
        if (talep is null || talep.Durum != "Beklemede")
        {
            return false;
        }

        var hedefKullanici = await _context.FindAsync<AppKullanici>(talep.HedefKullaniciId);
        if (hedefKullanici is null)
        {
            return false;
        }

        hedefKullanici.Rol = talep.TalepEdilenRol;
        talep.Durum = "Onaylandi";
        talep.OnaylayanKullaniciId = onaylayanKullaniciId;
        talep.GuncellenmeTarihi = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await _logServisi.KaydetAsync(
            islemTuru: "YetkiTalebiOnaylandi",
            detay: $"Talep #{talepId} onaylandı; kullanıcı #{hedefKullanici.Id} yeni rolü: '{talep.TalepEdilenRol}'.",
            kullaniciId: onaylayanKullaniciId);

        return true;
    }

    public async Task<bool> TalepReddetAsync(int talepId, int reddedenKullaniciId, string? aciklama = null)
    {
        var talep = await _context.FindAsync<YetkiTalebi>(talepId);
        if (talep is null || talep.Durum != "Beklemede")
        {
            return false;
        }

        talep.Durum = "Reddedildi";
        talep.OnaylayanKullaniciId = reddedenKullaniciId;
        talep.Gerekce = string.IsNullOrWhiteSpace(aciklama) ? talep.Gerekce : aciklama;
        talep.GuncellenmeTarihi = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await _logServisi.KaydetAsync(
            islemTuru: "YetkiTalebiReddedildi",
            detay: $"Talep #{talepId} reddedildi. Açıklama: {aciklama ?? "-"}",
            kullaniciId: reddedenKullaniciId);

        return true;
    }
}
