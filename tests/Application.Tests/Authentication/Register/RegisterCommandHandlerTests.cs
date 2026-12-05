using Application.Abstractions.Common;
using Application.Authentication.Commands.Register;
using Application.Tests.Fakes;
using Domain.Entities;
using FluentAssertions;
using Xunit;

namespace Application.Tests.Authentication.Register;

public class RegisterCommandHandlerTests
{
    private static ApplicationUser ExistingUser(string email) => new() { Id = Guid.NewGuid(), Email = email, UserName = email };

    [Fact]
    public async Task Handle_WithValidCommand_ReturnsSuccessWithToken()
    {
        var fakeUserRepo = new FakeUserRepository();
        var fakeTokenGen = new FakeJwtTokenGenerator();
        var handler = new RegisterCommandHandler(fakeUserRepo, fakeTokenGen);
        var command = new RegisterCommand("user@example.com", "Password1!");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().Be("fake-token");
        fakeUserRepo.AddCallCount.Should().Be(1);
        fakeUserRepo.Users.Should().HaveCount(1);
        fakeTokenGen.GenerateTokenCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenEmailAlreadyExists_ReturnsEmailAlreadyExists()
    {
        var fakeUserRepo = new FakeUserRepository();
        fakeUserRepo.Seed(ExistingUser("user@example.com"));
        var fakeTokenGen = new FakeJwtTokenGenerator();
        var handler = new RegisterCommandHandler(fakeUserRepo, fakeTokenGen);
        var command = new RegisterCommand("user@example.com", "Password1!");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Auth.EmailAlreadyExists");
        fakeUserRepo.AddCallCount.Should().Be(0);
        fakeUserRepo.Users.Should().HaveCount(1);
        fakeTokenGen.GenerateTokenCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenBootstrapIsAlreadyUsed_ReturnsBootstrapAlreadyUsed()
    {
        // El token de bootstrap es de un solo uso: si ya existe un admin (con otro
        // email), un segundo registro es un 409, no un segundo admin.
        var fakeUserRepo = new FakeUserRepository();
        fakeUserRepo.Seed(ExistingUser("otro@example.com"));
        var fakeTokenGen = new FakeJwtTokenGenerator();
        var handler = new RegisterCommandHandler(fakeUserRepo, fakeTokenGen);
        var command = new RegisterCommand("user@example.com", "Password1!");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Auth.BootstrapAlreadyUsed");
        fakeUserRepo.AddCallCount.Should().Be(0);
        fakeUserRepo.Users.Should().HaveCount(1);
        fakeTokenGen.GenerateTokenCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenIdentityFails_ReturnsIdentityError()
    {
        // Lo que le queda a Identity: una contrasena que no cumple la politica. El
        // codigo tiene que ser el que el mapper de HTTP conoce.
        var fakeUserRepo = new FakeUserRepository();
        fakeUserRepo.AddShouldFail = true;
        var fakeTokenGen = new FakeJwtTokenGenerator();
        var handler = new RegisterCommandHandler(fakeUserRepo, fakeTokenGen);
        var command = new RegisterCommand("user@example.com", "Password1!");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("IdentityError");
        fakeUserRepo.Users.Should().BeEmpty();
        fakeTokenGen.GenerateTokenCallCount.Should().Be(0);
    }
}
