using WebApplication1.Database.Entity;

namespace WebApplication1.Database.Entity;

public class User
{
    public Guid Id { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }
    public string Email { get; set; }
    public string FriendString { get; set; }
   
    public List<Gift> Gifts { get; set; }
    public List<Friend> Friends { get; set; }
    public List<WishList> WishLists { get; set; }
}