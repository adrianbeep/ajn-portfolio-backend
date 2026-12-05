namespace Application.Authentication.Dtos;

/// <summary>
/// La forma de la respuesta de login y register. El token viaja solo por la
/// cookie httpOnly: mandarlo tambien por el body lo deja legible desde
/// JavaScript, que es justo lo que el contrato prohibe.
/// </summary>
public sealed record AuthResponse(DateTime ExpiresAt);
