using Application.Abstractions.Authentication;
using Application.Abstractions.Common;
using Application.Abstractions.Persistence;
using Application.Authentication.Dtos;
using Domain.Entities;
using MediatR;

namespace Application.Authentication.Commands.Register;

public class RegisterCommandHandler : IRequestHandler<RegisterCommand, Result<AuthResponse>>
{
    private readonly IUserRepository _repository;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    public RegisterCommandHandler(
        IUserRepository repository,
        IJwtTokenGenerator jwtTokenGenerator)
    {
        _repository = repository;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    public async Task<Result<AuthResponse>> Handle(
        RegisterCommand command,
        CancellationToken ct = default)
    {
        // Los dos errores de cliente del register, y los dos son 409. El chequeo del
        // email va primero porque es el mas especifico: es el que el formulario del
        // admin puede mostrar ("ese email ya esta registrado").
        if (await _repository.ExistsByEmailAsync(command.Email, ct))
        {
            return Result<AuthResponse>.Failure(
                new Error("Auth.EmailAlreadyExists", $"Email '{command.Email}' is already registered."));
        }

        // El token de bootstrap es de un solo uso: en cuanto existe el primer admin, el
        // endpoint queda inutil. No hace falta estado nuevo para enforcearlo: la
        // consulta al repositorio ES el estado.
        if (await _repository.ExistsAnyAsync(ct))
        {
            return Result<AuthResponse>.Failure(
                new Error("Auth.BootstrapAlreadyUsed",
                    "The bootstrap token has already been used to create the first admin."));
        }

        var user = new ApplicationUser { UserName = command.Email, Email = command.Email};

        var userResult = await _repository.AddAsync(user, command.Password, ct);

        if (!userResult.IsSuccess)
            return Result<AuthResponse>.Failure(userResult.Error);

        var roleResult = await _repository.AddToRoleAsync(user, "Admin", ct);
        if (!roleResult.IsSuccess)
            return Result<AuthResponse>.Failure(roleResult.Error);

        var token = _jwtTokenGenerator.GenerateToken(user, ct);

        return Result<AuthResponse>.Success(new AuthResponse(token.Token, token.ExpiresAt));
    }
}
