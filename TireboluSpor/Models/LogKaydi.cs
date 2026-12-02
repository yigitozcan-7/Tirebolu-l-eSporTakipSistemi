public class LogKaydi
{
    public int Id { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public string? KullaniciId { get; set; }
    public string Islem { get; set; } = "";
    public string Aciklama { get; set; } = "";
    public string? IpAdresi { get; set; }
}
