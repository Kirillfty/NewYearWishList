using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Database;
using WebApplication1.Database.Entity;

namespace WebApplication1.Controllers;

[ApiController]
[Route("[controller]")]
public class TestController : ControllerBase
{
    public AppDb _db { get; set; }

    public record FriendDto(Guid userId, Guid frendId);

    public record Userdto(Guid Id, List<FriendDto> frends);


    public TestController(AppDb db)
    {
        _db = db;
    }

    [HttpGet("{id:guid}")]
    public Userdto? Get([FromRoute] Guid id)
    {
        var user = _db.Users
            .Where(u => u.Id == id)
            .Select(u => new
            {
                Id = u.Id,
                Friends = u.Friends
                    .Select(f => new FriendDto(f.UserId, f.FriendUserId))
                    .ToList(),
                FriendUsers = u.FriendUsers
                    .Select(f => new FriendDto(f.UserId, f.FriendUserId))
                    .ToList()
            })
            .FirstOrDefault();

        if (user is null)
            return null;

        return new Userdto(
            user.Id,
            user.Friends.Concat(user.FriendUsers).ToList()); 
    }
}