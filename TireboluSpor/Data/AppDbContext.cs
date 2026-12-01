using Microsoft.EntityFrameworkCore;
using TireboluSpor.Models;

namespace TireboluSpor.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Theme> Themes => Set<Theme>();
    public DbSet<RoleChangeRequest> RoleChangeRequests => Set<RoleChangeRequest>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ApiProvider> ApiProviders => Set<ApiProvider>();
    public DbSet<Branch> Branches => Set<Branch>();

    // Ekip arkadaşları: courses, appointments, stock_items, stock_movements,
    // teams, team_members, matches, automations tablolarının modellerini
    // Models klasörüne ekleyip buraya DbSet olarak tanımlayacak.
}
