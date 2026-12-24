using System.Security.Claims;
using System.Text;
using Cuadra.Application;
using Cuadra.Domain;
using Cuadra.Infrastructure.Persistence;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cuadra.Api;

public static class Policies
{
    public const string Write = "write";
    public const string Admin = "admin";
    public const string Audit = "audit";
    public const string Login = "login";
}

public class Tokens
{
    private readonly SymmetricSecurityKey _key;

    public Tokens(IConfiguration config)
    {
        var secret = config["JWT_KEY"] ?? "";
        if (secret.Length < 32) throw new InvalidOperationException("JWT_KEY debe tener al menos 32 caracteres.");
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    public TokenValidationParameters Validation => new()
    {
        ValidIssuer = "cuadra", ValidAudience = "cuadra", IssuerSigningKey = _key,
        NameClaimType = "name", RoleClaimType = "role", ClockSkew = TimeSpan.FromMinutes(1)
    };

    public string Create(User user) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "cuadra",
        Audience = "cuadra",
        Expires = DateTime.UtcNow.AddHours(8),
        Subject = new ClaimsIdentity(
        [
            new Claim("sub", user.Id.ToString()), new Claim("name", user.Name),
            new Claim("role", user.Role.ToString()), new Claim("merchant", user.MerchantId.ToString())
        ]),
        SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256)
    });
}

/// <summary>Takes the merchant from the signed token, never from the request.</summary>
public class TenantMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext http, TenantContext tenant)
    {
        if (int.TryParse(http.User.FindFirstValue("merchant"), out var merchant))
        {
            tenant.MerchantId = merchant;
            tenant.Name = http.User.Identity?.Name ?? "Usuario";
        }
        return next(http);
    }
}

public class ErrorMiddleware(RequestDelegate next, ILogger<ErrorMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (AppException ex)
        {
            await Write(ex.Status, ex.Message);
        }
        catch (BadHttpRequestException ex)
        {
            await Write(ex.StatusCode, "Solicitud inválida.");
        }
        catch (Exception ex) when (!http.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(ex, "Unhandled error on {Path}", http.Request.Path);
            await Write(500, "Error inesperado.");
        }

        Task Write(int status, string message)
        {
            http.Response.StatusCode = status;
            return http.Response.WriteAsJsonAsync(new { error = message }, http.RequestAborted);
        }
    }
}
