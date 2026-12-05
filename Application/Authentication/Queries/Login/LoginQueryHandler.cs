using Application.Abstractions.Authentication;
using Application.Abstractions.Common;
using Application.Abstractions.Persistence;
using Application.Authentication.Dtos;
using MediatR;

namespace Application.Authentication.Queries.Login;

public class LoginQueryHandler : IRequestHandler<LoginQuery, Result<AuthSession>>
{
    private readonly IUserRepository _repository;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    public LoginQueryHandler(
        IUserRepository repository,
        IJwtTokenGenerator jwtTokenGenerator)
    {
        _repository = repository;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    public async Task<Result<AuthSession>> Handle(
        LoginQuery query,
        CancellationToken ct = default)
    {
        var user = await _repository.GetByEmailAsync(query.Email, ct);

        if (user is null)
            return Result<AuthSession>.Failure(
                new Error(
                    "Auth.InvalidCredentials", "Invalid email or password"));

        bool pass = await _repository.CheckPasswordAsync(user, query.Password, ct);

        if (!pass)
            return Result<AuthSession>.Failure(
                new Error(
                    "Auth.InvalidCredentials", "Invalid email or password"));

        var token = _jwtTokenGenerator.GenerateToken(user, ct);

        return Result<AuthSession>.Success(new AuthSession(token.Token, token.ExpiresAt));
    }
}
