using WebApplication1.Database.Entity;

namespace WebApplication1.Database.Entity;

public class User
{
    public Guid Id { get; set; }
    public string Username { get; set; }
    public string? Password { get; set; }
    public string Email { get; set; }
    
    public string? GoogleSubject { get; set; }
    public string? AvatarUrl { get; set; }
    public List<InviteFriendKey> InviteFriendKeys { get; set; }
    public List<Friend> Friends { get; set; }
    public List<Friend> FriendUsers { get; set; }
    public List<WishList> WishLists { get; set; }
}