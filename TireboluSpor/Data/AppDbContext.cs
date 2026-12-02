using Microsoft.EntityFrameworkCore;
using TireboluSpor.Models;

namespace TireboluSpor.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Çekirdek Tablolar
    public DbSet<User> Users => Set<User>();
    public DbSet<Theme> Themes => Set<Theme>();
    public DbSet<RoleChangeRequest> RoleChangeRequests => Set<RoleChangeRequest>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ApiProvider> ApiProviders => Set<ApiProvider>();
    public DbSet<Branch> Branches => Set<Branch>();

    // Operasyon ve Otomasyon Tabloları
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseEnrollment> CourseEnrollments => Set<CourseEnrollment>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<Automation> Automations => Set<Automation>();
}