using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebApplication1.Database.Entity;

namespace WebApplication1.Database.Configuration;

public class WishListConfiguration:IEntityTypeConfiguration<WishList>
{
    public void Configure(EntityTypeBuilder<WishList> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(20);
        
        //user - whishlist
        builder.HasOne(x=>x.User)
            .WithMany(x=>x.WishLists)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        
        //wishlist - gift 
        builder.HasOne(x=>x.Gift)
            .WithOne()
            .HasForeignKey<WishList>(x => x.GiftId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}