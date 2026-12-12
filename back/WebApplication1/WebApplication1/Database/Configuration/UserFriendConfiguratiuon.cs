using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebApplication1.Database.Entity;


namespace WebApplication1.Database.Configuration;

public class UserFriendConfiguratiuon:IEntityTypeConfiguration<Friend>
{
    public void Configure(EntityTypeBuilder<Friend> builder)
    {
       builder.HasKey(x => x.Id);
       
       
       builder.HasOne(x => x.User)
           .WithMany(x => x.Friends)
           .HasForeignKey(x => x.UserId)
           .OnDelete(DeleteBehavior.Cascade);
       
       

       



    }
}