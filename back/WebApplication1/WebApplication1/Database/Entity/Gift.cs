using WebApplication1.Database.Entity;
using WebApplication1.Database.Entity.Enums;


namespace WebApplication1.Database.Entity;

public class Gift
{
    public Guid Id { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public DateTime Date { get; set; }
    public GiftStatus Status { get; set; }
    public Guid ReservationUserId { get; set; }
    public User ReservationUser { get; set; }
    public Guid WishListId { get; set; }
    public WishList WishList { get; set; }
   
}