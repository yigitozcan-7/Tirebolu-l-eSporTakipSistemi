public enum TalepTipi { RolDegistirme, YetkiDevri }
public enum TalepDurumu { Beklemede, Onaylandi, Reddedildi }

public class YetkiTalebi
{
    public int Id { get; set; }
    public string TalepEdenId { get; set; } = "";
    public string HedefKullaniciId { get; set; } = "";
    public TalepTipi Tip { get; set; }
    public string YeniRol { get; set; } = "";
    public TalepDurumu Durum { get; set; } = TalepDurumu.Beklemede;
    public string? Gerekce { get; set; }
    public DateTime TalepTarihi { get; set; } = DateTime.UtcNow;
    public string? KararVerenId { get; set; }
    public DateTime? KararTarihi { get; set; }
}
