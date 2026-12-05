namespace Application.Authentication.Dtos;

/// <summary>
/// La sesion activa, leida de los claims del JWT. No incluye el token: la
/// cookie es httpOnly y el body tampoco lo expone.
/// </summary>
public sealed record SessionInfo(string Email, string Role, DateTime ExpiresAt);
