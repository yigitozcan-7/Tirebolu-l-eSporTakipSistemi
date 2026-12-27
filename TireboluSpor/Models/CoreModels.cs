using System.ComponentModel.DataAnnotations.Schema;

namespace TireboluSpor.Models;

[Table("users")]
public class User
{
    [Column("id")] public int Id { get; set; }
    [Column("ad_soyad")] public string AdSoyad { get; set; } = "";
    [Column("email")] public string Email { get; set; } = "";
    [Column("sifre_hash")] public string SifreHash { get; set; } = "";
    [Column("rol")] public string Rol { get; set; } = "user";
    [Column("tema_tercihi")] public string TemaTercihi { get; set; } = "light";
    [Column("aktif_mi")] public bool AktifMi { get; set; } = true;

    [Column("olusturma_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime OlusturmaTarihi { get; set; }
}

[Table("themes")]
public class Theme
{
    [Column("id")] public int Id { get; set; }
    [Column("tema_adi")] public string TemaAdi { get; set; } = "";
    [Column("ana_renk")] public string AnaRenk { get; set; } = "#1E88E5";
    [Column("arka_plan_renk")] public string ArkaPlanRenk { get; set; } = "#FFFFFF";
    [Column("yazi_renk")] public string YaziRenk { get; set; } = "#212121";
    [Column("hover_renk")] public string HoverRenk { get; set; } = "#0284C7";
    [Column("aktif_mi")] public bool AktifMi { get; set; } = true;
}

[Table("role_change_requests")]
public class RoleChangeRequest
{
    [Column("id")] public int Id { get; set; }
    [Column("target_user_id")] public int TargetUserId { get; set; }
    [Column("eski_rol")] public string EskiRol { get; set; } = "user";
    [Column("yeni_rol")] public string YeniRol { get; set; } = "user";
    [Column("isteyen_user_id")] public int IsteyenUserId { get; set; }
    [Column("onaylayan_user_id")] public int? OnaylayanUserId { get; set; }
    [Column("durum")] public string Durum { get; set; } = "bekliyor";
    [Column("not_aciklama")] public string? NotAciklama { get; set; }

    [Column("olusturma_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime OlusturmaTarihi { get; set; }

    [ForeignKey(nameof(TargetUserId))] public User? TargetUser { get; set; }
    [ForeignKey(nameof(IsteyenUserId))] public User? Isteyen { get; set; }
    [ForeignKey(nameof(OnaylayanUserId))] public User? Onaylayan { get; set; }
}

[Table("audit_logs")]
public class AuditLog
{
    [Column("id")] public int Id { get; set; }
    [Column("user_id")] public int? UserId { get; set; }
    [Column("modul")] public string Modul { get; set; } = "";
    [Column("islem")] public string Islem { get; set; } = "";
    [Column("detay")] public string? Detay { get; set; }

    [Column("tarih")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public DateTime Tarih { get; set; }

    [ForeignKey(nameof(UserId))] public User? User { get; set; }
}

[Table("api_providers")]
public class ApiProvider
{
    [Column("id")] public int Id { get; set; }
    [Column("saglayici_adi")] public string SaglayiciAdi { get; set; } = "";
    [Column("kategori")] public string Kategori { get; set; } = "weather";
    [Column("base_url")] public string BaseUrl { get; set; } = "";
    [Column("endpoint")] public string? Endpoint { get; set; }
    [Column("http_method")] public string HttpMethod { get; set; } = "GET";
    [Column("api_key")] public string? ApiKey { get; set; }
    [Column("aktif_mi")] public bool AktifMi { get; set; }

    [Column("guncelleme_tarihi")]
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public DateTime GuncellemeTarihi { get; set; }
}

[Table("branches")]
public class Branch
{
    [Column("id")] public int Id { get; set; }
    [Column("ad")] public string Ad { get; set; } = "";
    [Column("aciklama")] public string? Aciklama { get; set; }
    [Column("aktif_mi")] public bool AktifMi { get; set; } = true;
}