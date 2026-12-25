using System.IdentityModel.Tokens.Jwt;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using Google.Apis.Auth;
using Google.Apis.Util;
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
    public async Task<IActionResult> Login([FromBody] GoogleLoginRequest loginRequest)
    {
       var clientId =  _config["Authentication:Google:ClientId"]!;
       
        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(loginRequest.Credential,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { clientId }
                });
        }
        catch (InvalidJwtException)
        {
            return Unauthorized("Invalid JWT");
        }
       if(!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
           return Unauthorized("Email not verified");
       
       var user = await _db.Users
           .FirstOrDefaultAsync(u => u.GoogleSubject == payload.Subject || u.Email == payload.Email);
       if (user is  null)
       {
           user = new User
           {
               Id = Guid.NewGuid(),
               GoogleSubject = payload.Subject,
               Username = payload.Name ?? payload.Email.Split('@')[0],
               Email = payload.Email,
               Password = null
           };
           try
           {
               await _db.Users.AddAsync(user);
               await _db.SaveChangesAsync();
           }
           catch (DbUpdateException)
           {
               
           }
       }
       else
       {
           user.GoogleSubject = payload.Subject;
           user.Email = payload.Email;
           user.AvatarUrl = payload.Picture;
       }
       await _db.SaveChangesAsync();
       
       return Ok(new
       {
           token = CreateToken(user.Id, user.Username, user.Email),
           user = new {user.Id, user.Username, user.Email,user.AvatarUrl}
       });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(rawId, out var userId))
            return Unauthorized();

        var user = await _db.Users.FindAsync(userId);
        
        if (user is null)
            return Unauthorized();

        return Ok(new
        {
            user.Id,
            user.Username,
            user.Email
        });
    }
    public string CreateToken(Guid userId,string name, string email)
    {
        var key = _config["Jwt:Key"];
        var audience = _config["Jwt:Audience"];
        var issuer = _config["Jwt:Issuer"];


        var claim = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(ClaimTypes.Name, name),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claim,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}