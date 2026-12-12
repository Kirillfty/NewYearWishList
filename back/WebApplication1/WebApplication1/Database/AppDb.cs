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
    DbSet<User>  Users { get; set; }
    DbSet<Gift>  Gifts { get; set; }
    DbSet<Friend>   Friends { get; set; }
    DbSet<WishList>  WhishLists { get; set; }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDb).Assembly);
    }
}