using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Database.Entity;

public class WishList
{
    public Guid Id { get; set; }
    [MaxLength(20)]
    public string Title { get; set; }
    public Guid UserId { get; set; } 
    public User User { get; set; }
    public List<Gift> Gifts { get; set; }
    
}