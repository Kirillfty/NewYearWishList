namespace WebApplication1.Database.Entity;

public class WishList
{
    public Guid Id { get; set; }
    public string Title { get; set; }
    
    public Guid UserId { get; set; } 
    public User User { get; set; }
    
    public Guid GiftId { get; set; }
    public Gift Gift { get; set; }
}