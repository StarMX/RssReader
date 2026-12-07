using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RssReader.Api.Middleware;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenService _jwt;

    public AuthController(IUnitOfWork uow, IPasswordHasher hasher, IJwtTokenService jwt)
    {
        _uow = uow;
        _hasher = hasher;
        _jwt = jwt;
    }

    public sealed record LoginRequest(string Password);
    public sealed record LoginResponse(string Token, bool MustChangePassword);

    [HttpPost("login")]
    [RssReader.Api.Middleware.AllowAllowAnonymous]
    public IActionResult Login([FromBody] LoginRequest req)
    {
        if (string.IsNullOrEmpty(req?.Password))
            return BadRequest(new { error = "password required" });

        var user = _uow.Users.GetSingleUser();
        if (user == null || !_hasher.Verify(req.Password, user.PasswordHash, user.PasswordSalt))
            return Unauthorized(new { error = "invalid credentials" });

        var token = _jwt.Issue(user.Id, user.PasswordVersion);
        return Ok(new LoginResponse(token, user.MustChangePassword));
    }

    public sealed record ChangePasswordRequest(string OldPassword, string NewPassword);

    [HttpPost("change-password")]
    public IActionResult ChangePassword([FromBody] ChangePasswordRequest req)
    {
        if (string.IsNullOrEmpty(req?.OldPassword) || string.IsNullOrEmpty(req?.NewPassword))
            return BadRequest(new { error = "old and new password required" });
        if (req.NewPassword.Length < 8)
            return BadRequest(new { error = "new password must be at least 8 characters" });

        var user = _uow.Users.GetSingleUser();
        if (user == null || !_hasher.Verify(req.OldPassword, user.PasswordHash, user.PasswordSalt))
            return Unauthorized(new { error = "invalid credentials" });

        var (hash, salt) = _hasher.Hash(req.NewPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        _uow.Users.UpdatePassword(user);

        var token = _jwt.Issue(user.Id, user.PasswordVersion);
        return Ok(new LoginResponse(token, false));
    }

    public sealed record MeResponse(long Id, string Username, bool MustChangePassword);

    [HttpGet("me")]
    public IActionResult Me()
    {
        var user = HttpContext.Items["user"] as User;
        if (user == null) return Unauthorized();
        return Ok(new MeResponse(user.Id, user.Username, user.MustChangePassword));
    }
}

[RssReader.Api.Middleware.AllowAllowAnonymous]
[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok", ts = DateTime.UtcNow });
}