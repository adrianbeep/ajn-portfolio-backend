namespace Application.Authentication.Dtos;

/// <summary>
/// El material de la sesion que el endpoint necesita para setear la cookie.
/// No es la forma de la respuesta: el token nunca sale por el cable.
/// </summary>
public sealed record AuthSession(string Token, DateTime ExpiresAt);
