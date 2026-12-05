using Api.Common;
using Application.Authentication.Commands.Register;
using Application.Authentication.Queries.Login;
using Application.Abstractions.Authentication; // Asumo que IBootstrapTokenValidator está por acá
using Application.Authentication.Dtos;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;

namespace Api.Endpoints;

public static class AuthEndpoint
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        // Agrupo todo bajo "/admin/auth" para no repetir la ruta en cada uno
        var group = routes.MapGroup("/admin/auth").WithTags("Auth");

        // Endpoint Register
        group.MapPost("/register", async (
            [FromBody] RegisterCommand command,
            [FromHeader(Name = "X-Bootstrap-Token")]
            string? bootstrapToken,
            IBootstrapTokenValidator validator,
            ISender sender,
            HttpContext context) =>
        {
            if (string.IsNullOrEmpty(bootstrapToken) || !await validator.IsValid(bootstrapToken))
            {
                return Results.Unauthorized();
            }

            var result = await sender.Send(command);

            if (!result.IsSuccess)
            {
                return result.ToHttpResult();
            }

            context.SetAuthCookie(result.Value.Token, result.Value.ExpiresAt);

            // El token viaja solo por la cookie httpOnly. El body lleva cuando
            // expira la sesion y nada mas: mandarlo por los dos lados lo deja
            // legible desde JavaScript, que es lo que el contrato prohibe.
            return Results.Ok(new AuthResponse(result.Value.ExpiresAt));
        });

        // Endpoint Login
        group.MapPost("/login", async (
            [FromBody] LoginQuery query,
            ISender sender,
            HttpContext context) =>
        {
            var result = await sender.Send(query);

            if (!result.IsSuccess)
            {
                return result.ToHttpResult();
            }

            context.SetAuthCookie(result.Value.Token, result.Value.ExpiresAt);

            return Results.Ok(new AuthResponse(result.Value.ExpiresAt));
        });

        // Endpoint de Logout
        group.MapPost("/logout", (HttpContext context) =>
        {
            context.ClearAuthCookie();
            return Results.Ok(new { message = "Logged out successfully" });
        });

        // Endpoint de la sesion activa
        group.MapGet("/me", (HttpContext context) =>
        {
            var user = context.User;

            var email = Claim(user, ClaimTypes.Email, "email");
            var role = Claim(user, ClaimTypes.Role, "role");
            var expiresAt = ExpirationOf(user);

            if (email is null || role is null || expiresAt is null)
            {
                return Results.Problem(
                    title: "Auth.Unauthenticated",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(new SessionInfo(email, role, expiresAt.Value.UtcDateTime));
        })
        .RequireAuthorization();
    }

    // El claim se busca por el tipo mapeado y por el nombre crudo del JWT: el
    // mapeo depende de como el handler transforme los claims y los dos nombres
    // son el mismo dato.
    private static string? Claim(ClaimsPrincipal user, string mappedType, string rawType)
        => user.FindFirst(mappedType)?.Value ?? user.FindFirst(rawType)?.Value;

    // El "exp" del JWT es un timestamp unix en segundos.
    private static DateTimeOffset? ExpirationOf(ClaimsPrincipal user)
    {
        var raw = Claim(user, ClaimTypes.Expiration, "exp");

        return long.TryParse(raw, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
    }
}
