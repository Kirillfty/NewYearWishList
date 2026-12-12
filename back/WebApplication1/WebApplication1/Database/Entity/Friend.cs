namespace WebApplication1.Database.Entity;

public class Friend
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public virtual User User { get; set; }
    
    
    
}