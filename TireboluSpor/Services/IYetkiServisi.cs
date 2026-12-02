namespace TireboluSpor.Services;

public interface IYetkiServisi
{
    Task<int> TalepOlusturAsync(
        int talepEdenKullaniciId,
        int hedefKullaniciId,
        string talepEdilenRol,
        string? gerekce = null);

    Task<bool> TalepOnaylaAsync(int talepId, int onaylayanKullaniciId);

    Task<bool> TalepReddetAsync(int talepId, int reddedenKullaniciId, string? aciklama = null);
}
