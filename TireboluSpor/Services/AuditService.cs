using TireboluSpor.Data;
using TireboluSpor.Models;

namespace TireboluSpor.Services;

/// <summary>Sisteme hakimiyet: tüm önemli işlemleri audit_logs tablosuna yazar.</summary>
public class AuditService
{
    private readonly AppDbContext _db;
    public AuditService(AppDbContext db) => _db = db;

    public async Task LogAsync(int? userId, string modul, string islem, string? detay = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Modul = modul,
            Islem = islem,
            Detay = detay
        });
        await _db.SaveChangesAsync();
    }
}
