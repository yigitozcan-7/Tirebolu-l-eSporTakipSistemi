using System.ComponentModel.DataAnnotations.Schema;

namespace TireboluSpor.Models;

[Table("courses")]
public class Course
{
    [Column("id")] public int Id { get; set; }
    [Column("branch_id")] public int BranchId { get; set; }
    [Column("kurs_adi")] public string KursAdi { get; set; } = "";
    [Column("egitmen_adi")] public string? EgitmenAdi { get; set; }
    [Column("kontenjan")] public int Kontenjan { get; set; } = 20;
    [Column("gun_saat")] public string? GunSaat { get; set; }
    [Column("aciklama")] public string? Aciklama { get; set; }
    [Column("salon_yer")] public string? SalonYer { get; set; }
    [Column("yas_grubu")] public string? YasGrubu { get; set; }
    [Column("gerekli_malzemeler")] public string? GerekliMalzemeler { get; set; }
    [Column("resim_yolu")] public string? ResimYolu { get; set; }
    [Column("aktif_mi")] public bool AktifMi { get; set; } = true;

    [ForeignKey(nameof(BranchId))] public Branch? Branch { get; set; }
}

[Table("course_enrollments")]
public class CourseEnrollment
{
    [Column("id")] public int Id { get; set; }
    [Column("course_id")] public int CourseId { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    [Column("ad_soyad")] public string AdSoyad { get; set; } = "";
    [Column("email")] public string Email { get; set; } = "";
    [Column("tc_no")] public string TcNo { get; set; } = "";
    [Column("telefon")] public string Telefon { get; set; } = "";
    [Column("durum")] public string Durum { get; set; } = "bekliyor";

    [Column("kayit_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime KayitTarihi { get; set; }

    [ForeignKey(nameof(CourseId))] public Course? Course { get; set; }
    [ForeignKey(nameof(UserId))] public User? User { get; set; }
}

[Table("appointments")]
public class Appointment
{
    [Column("id")] public int Id { get; set; }
    [Column("user_id")] public int UserId { get; set; }
    [Column("branch_id")] public int BranchId { get; set; }
    [Column("course_id")] public int? CourseId { get; set; }
    [Column("randevu_tarihi")] public DateTime RandevuTarihi { get; set; }
    [Column("durum")] public string Durum { get; set; } = "bekliyor";
    [Column("not_aciklama")] public string? NotAciklama { get; set; }
    [Column("ad_soyad")] public string AdSoyad { get; set; } = "";
    [Column("email")] public string Email { get; set; } = "";
    [Column("tc_no")] public string TcNo { get; set; } = "";
    [Column("telefon")] public string Telefon { get; set; } = "";

    [Column("olusturma_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime OlusturmaTarihi { get; set; }

    [ForeignKey(nameof(UserId))] public User? User { get; set; }
    [ForeignKey(nameof(BranchId))] public Branch? Branch { get; set; }
    [ForeignKey(nameof(CourseId))] public Course? Course { get; set; }
    [Column("hatirlatma_24_gonderildi")] public bool Hatirlatma24Gonderildi { get; set; }
    [Column("hatirlatma_2_gonderildi")] public bool Hatirlatma2Gonderildi { get; set; }
    [Column("hava_uyari_gonderildi")] public bool HavaUyariGonderildi { get; set; }
}

[Table("stock_items")]
public class StockItem
{
    [Column("id")] public int Id { get; set; }
    [Column("urun_adi")] public string UrunAdi { get; set; } = "";
    [Column("kategori")] public string? Kategori { get; set; }
    [Column("adet")] public int Adet { get; set; } = 0;
    [Column("kritik_sinir")] public int KritikSinir { get; set; } = 5;

    [Column("guncelleme_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTime GuncellemeTarihi { get; set; }
}

[Table("stock_movements")]
public class StockMovement
{
    [Column("id")] public int Id { get; set; }
    [Column("stock_item_id")] public int StockItemId { get; set; }
    [Column("hareket_tipi")] public string HareketTipi { get; set; } = "giris";
    [Column("miktar")] public int Miktar { get; set; }
    [Column("aciklama")] public string? Aciklama { get; set; }

    [Column("tarih")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime Tarih { get; set; }

    [ForeignKey(nameof(StockItemId))] public StockItem? StockItem { get; set; }
}

[Table("teams")]
public class Team
{
    [Column("id")] public int Id { get; set; }
    [Column("branch_id")] public int BranchId { get; set; }
    [Column("takim_adi")] public string TakimAdi { get; set; } = "";
    [Column("antrenor")] public string? Antrenor { get; set; }
    [Column("aktif_mi")] public bool AktifMi { get; set; } = true;

    [ForeignKey(nameof(BranchId))] public Branch? Branch { get; set; }
}

[Table("team_members")]
public class TeamMember
{
    [Column("id")] public int Id { get; set; }
    [Column("team_id")] public int TeamId { get; set; }
    [Column("ad_soyad")] public string AdSoyad { get; set; } = "";
    [Column("forma_no")] public int? FormaNo { get; set; }
    [Column("pozisyon")] public string? Pozisyon { get; set; }

    [ForeignKey(nameof(TeamId))] public Team? Team { get; set; }
}

[Table("matches")]
public class Match
{
    [Column("id")] public int Id { get; set; }
    [Column("branch_id")] public int BranchId { get; set; }
    [Column("ev_sahibi_id")] public int EvSahibiId { get; set; }
    [Column("deplasman_id")] public int DeplasmanId { get; set; }
    [Column("mac_tarihi")] public DateTime MacTarihi { get; set; }
    [Column("saha_veya_salon")] public string? SahaVeyaSalon { get; set; }
    [Column("skor")] public string? Skor { get; set; }
    [Column("durum")] public string Durum { get; set; } = "planlandi";
    [Column("hava_uyari_gonderildi")] public bool HavaUyariGonderildi { get; set; }

    [ForeignKey(nameof(BranchId))] public Branch? Branch { get; set; }
    [ForeignKey(nameof(EvSahibiId))] public Team? EvSahibi { get; set; }
    [ForeignKey(nameof(DeplasmanId))] public Team? Deplasman { get; set; }
}

[Table("automations")]
public class Automation
{
    [Column("id")] public int Id { get; set; }
    [Column("kural_adi")] public string KuralAdi { get; set; } = "";
    [Column("tetikleyici")] public string Tetikleyici { get; set; } = "";
    [Column("kosul_ifadesi")] public string? KosulIfadesi { get; set; }
    [Column("aksiyon")] public string Aksiyon { get; set; } = "";
    [Column("api_provider_id")] public int? ApiProviderId { get; set; }
    [Column("aktif_mi")] public bool AktifMi { get; set; } = true;

    [Column("olusturma_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime OlusturmaTarihi { get; set; }

    [ForeignKey(nameof(ApiProviderId))] public ApiProvider? ApiProvider { get; set; }
}