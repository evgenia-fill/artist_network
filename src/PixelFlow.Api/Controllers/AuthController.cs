using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PixelFlow.Api.Contracts;
using PixelFlow.Application.Exceptions;
using PixelFlow.Application.UseCases.Auth;
using PixelFlow.Domain.Entities;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    RegisterUserHandler registerUser,
    AuthenticateUserHandler authenticateUser,
    IConfiguration configuration) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        try
        {
            var user = await registerUser.HandleAsync(request.Login, request.Password, ct);
            return Ok(CreateAuthResponse(user));
        }
        catch (ValidationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (ConflictException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await authenticateUser.HandleAsync(request.Login, request.Password, ct);
        return user is null
            ? Unauthorized(new { message = "Неверный логин или пароль." })
            : Ok(CreateAuthResponse(user));
    }

    private object CreateAuthResponse(User user)
    {
        var keyText = configuration["Auth:JwtKey"];
        if (string.IsNullOrWhiteSpace(keyText) || Encoding.UTF8.GetByteCount(keyText) < 32)
            throw new InvalidOperationException("Auth:JwtKey должен содержать минимум 32 байта.");

        var issuer = configuration["Auth:Issuer"] ?? "PixelFlow";
        var audience = configuration["Auth:Audience"] ?? "PixelFlow";
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Login)
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer: issuer, audience: audience, claims: claims,
            expires: DateTime.UtcNow.AddHours(12), signingCredentials: credentials);

        return new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            user = new { id = user.Id, login = user.Login }
        };
    }
}
