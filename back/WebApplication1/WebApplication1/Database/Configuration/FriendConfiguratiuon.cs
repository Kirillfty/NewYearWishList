using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebApplication1.Database.Entity;


namespace WebApplication1.Database.Configuration;

public class FriendConfiguratiuon:IEntityTypeConfiguration<Friend>
{
    public void Configure(EntityTypeBuilder<Friend> builder)
    {
       builder.HasOne(x => x.User)
           .WithMany(x => x.Friends)
           .HasForeignKey(x => x.UserId)
           .OnDelete(DeleteBehavior.Cascade);
       
       builder.HasOne(x => x.FriendUser)
           .WithMany(x => x.FriendUsers)
           .HasForeignKey(x => x.FriendUserId)
           .OnDelete(DeleteBehavior.Cascade);

       builder.HasIndex(x => new { x.UserId, x.FriendUserId }).IsUnique();



    }
}