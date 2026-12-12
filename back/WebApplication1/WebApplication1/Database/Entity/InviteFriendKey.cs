namespace WebApplication1.Database.Entity;

public class InviteFriendKey
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; }
    public string UserToken { get; set; }
    
}