# Tirebolu İlçe Spor Takip Sistemi (ASP.NET Core MVC + MySQL)

## Çalıştırma
1. XAMPP'ta **MySQL**'i başlat. `tireboluilcesportakipsistemi` veritabanı hazır olmalı (`tirebolu_spor_sistemi.sql`).
2. `appsettings.json` içindeki bağlantı bilgisini kendi MySQL'ine göre kontrol et (varsayılan: root, şifresiz).
3. Visual Studio 2022 ile `TireboluSpor.csproj` dosyasını aç (.NET 10 SDK gerekir, Visual Studio 2026 ile gelir) ve **F5**'e bas.
   Komut satırı: `dotnet run`
4. İlk açılışta admin otomatik oluşur:
   - E-posta: `admin@tirebolu.local`
   - Şifre: `Admin123!`  (sunumdan önce değiştir veya yeni admin oluştur)

## Hocanın istekleri → kodda nerede?
| İstek | Dosya |
|---|---|
| Çoklu kullanıcı girişi, yetkilendirme | `Controllers/AccountController.cs`, `Program.cs` (cookie + rol kontrolü) |
| Çoklu tema | `Views/Shared/_Layout.cshtml`, `themes` tablosu, `Admin/Themes` |
| Admin paneli | `Controllers/AdminController.cs`, `Views/Admin/*` |
| API gömülü değil, değiştirilebilir | `Services/WeatherService.cs`, `Admin/Api` sayfası, `api_providers` tablosu |
| Yetki aktarma/değiştirme (onay sorulur) | `Admin/RoleRequests` (talep + onay) |
| Sisteme hakimiyet / izleme | `Services/AuditService.cs`, `Admin/Logs` |
| Çoklu otomasyon | `automations` tablosu (model ve ekran ekipte yapılacak) |

## Yapılanlar
Giriş / kayıt / çıkış, rol bazlı yetki (admin / user), tema seçimi (kullanıcıya özel kaydedilir),
admin paneli (kullanıcılar, yetki talepleri, loglar, API yönetimi, tema ekleme), Open-Meteo hava durumu.

## Ekibin yapacakları (veritabanı tabloları hazır, model + controller + view eksik)
1. Kurslar ve kurs kaydı: `courses`, `course_enrollments`
2. Randevu: `appointments`
3. Stok takibi: `stock_items`, `stock_movements`
4. Takımlar ve maç takvimi: `teams`, `team_members`, `matches`
5. Otomasyon kuralları: `automations`

Yeni bir tablo için: `Models/` altına sınıf ekle → `Data/AppDbContext.cs` içine `DbSet` ekle →
controller ve view yaz. `Models/CoreModels.cs` örnek alınabilir (`[Table]` ve `[Column]` ile tablo/sütun eşlemesi).
Önemli işlemleri `AuditService.LogAsync(...)` ile loga yazmayı unutma.
Admin'e özel sayfalar için controller'a `[Authorize(Roles = "admin")]` ekle.

## Notlar
- Yetki değişince veya kullanıcı pasife alınınca etki anında olur (rol her istekte veritabanından kontrol edilir).
- Birden fazla admin varsa yetki talebini başka bir admin onaylar; tek admin varsa kendi talebini onaylayabilir.
- Son aktif admin silinemez / pasife alınamaz / yetkisi alınamaz.
- API anahtarları şu an veritabanında düz metin tutuluyor. İleride şifrelenmeli.
