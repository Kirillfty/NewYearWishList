using Microsoft.EntityFrameworkCore;
using WebApplication1.Database.Entity;
using WebApplication1.Database.Entity.Enums;

namespace WebApplication1.Database;

public class AppDb:DbContext
{
    public AppDb(DbContextOptions<AppDb> options)
        : base(options)
    {
    }
    public DbSet<User>  Users { get; set; }
    public DbSet<Gift>  Gifts { get; set; }
    public DbSet<Friend>   Friends { get; set; }
    public DbSet<WishList>  WhishLists { get; set; }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<User>()
            .HasIndex(u => u.GoogleSubject)
            .IsUnique();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDb).Assembly);
    }
}