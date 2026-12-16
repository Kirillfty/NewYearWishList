using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using WebApplication1.Database;
using WebApplication1.Database.Entity;
using JwtRegisteredClaimNames = Microsoft.IdentityModel.JsonWebTokens.JwtRegisteredClaimNames;

namespace WebApplication1.Controllers;
[ApiController]
[Route("api/[controller]")]
public class GoogleAuthController:ControllerBase
{
    private readonly AppDb _db;
    private readonly IConfiguration _config;
    public  GoogleAuthController(AppDb db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }
    public record GoogleLoginRequest(string Credential);

    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequest request)
    {
        var clientId = _config["Authentication:Google:ClientId"];
        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(
                request.Credential,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { clientId }
                });
        }
        catch (InvalidJwtException)
        {
            return Unauthorized("Invalid JWT");
        }

        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
        {
            return Unauthorized("Email not verified");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.GoogleSubject == payload.Subject);
        if (user is null)
        {
            user = await _db.Users.FirstOrDefaultAsync(u=> u.Email ==  payload.Email);
            if (user is null)
            {
                user = new User
                {
                    Id = Guid.NewGuid(),
                    Email = payload.Email,
                    GoogleSubject = payload.Subject,
                    Username = payload.Name ?? payload.Email.Split('@')[0],
                    Password = null,
                };
                _db.Users.Add(user);
            }
            else
            {
                user.GoogleSubject = payload.Subject;
                user.Email = payload.Email;
            }
        }
       
        await _db.SaveChangesAsync();
        return Ok(new
        {
            token = CreateToken(user),
            user = new { user.Id, user.Username, user.Email }
        });

    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        
        if (!Guid.TryParse(rawId, out var id))
            return Unauthorized();

        var user = await _db.Users.FindAsync(id);
        return user is null
            ? Unauthorized()
            : Ok(new { user.Id, user.Username, user.Email });
    }
    private string CreateToken(User user)
    {
        var key = _config["Jwt:Key"]!;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.Username)
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(
                double.TryParse(_config["Jwt:ExpiresDays"], out var d) ? d : 7),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}