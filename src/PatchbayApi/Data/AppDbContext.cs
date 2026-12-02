using PatchbayApi.Models;
using Microsoft.EntityFrameworkCore;

namespace PatchbayApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Checkout> Checkouts => Set<Checkout>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Checkout>()
            .HasOne(c => c.Equipment)
            .WithMany(e => e.Checkouts)
            .HasForeignKey(c => c.EquipmentId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Checkout>()
            .HasOne(c => c.Member)
            .WithMany(m => m.Checkouts)
            .HasForeignKey(c => c.MemberId)
            .OnDelete(DeleteBehavior.Restrict);

        // Status and MaxConcurrentCheckouts are computed in C#, not columns —
        // keep EF from trying to map or translate them into SQL.
        modelBuilder.Entity<Checkout>().Ignore(c => c.Status);
        modelBuilder.Entity<Member>().Ignore(m => m.MaxConcurrentCheckouts);
    }
}
