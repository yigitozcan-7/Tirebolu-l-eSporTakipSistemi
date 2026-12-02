using Microsoft.AspNetCore.Identity;

public class AppKullanici : IdentityUser
{
    public string AdSoyad { get; set; } = "";
    public string Tema { get; set; } = "acik";
    public bool AktifMi { get; set; } = true;
}
