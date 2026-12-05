using Domain.Entities;
using Application.Projects.Commands.CreateProject;
using Application.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Application.Tests.Projects.CreateProject;

public class CreateProjectCommandHandlerTests
{
    [Fact]
    public async Task Handle_WithValidCommand_ReturnsSuccessWithNewId()
    {
        var fakeRepo = new FakeProjectRepository();
        var fakeUow = new FakeUnitOfWork();
        var handler = new CreateProjectCommandHandler(fakeRepo, fakeUow);
        var command = new CreateProjectCommand(
            "Title", "my-slug", "https://img.png", "Desc", "Content");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBe(Guid.Empty);
        fakeRepo.AddCallCount.Should().Be(1);
        fakeRepo.Projects.Should().HaveCount(1);
        fakeUow.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenRepoFails_ReturnsFailureAndDoesNotSave()
    {
        var fakeRepo = new FakeProjectRepository();
        fakeRepo.AddShouldFail = true;
        var fakeUow = new FakeUnitOfWork();
        var handler = new CreateProjectCommandHandler(fakeRepo, fakeUow);
        var command = new CreateProjectCommand(
            "Title", "my-slug", "https://img.png", "Desc", "Content");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("AddFailed");
        fakeRepo.Projects.Should().BeEmpty();
        fakeUow.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenSlugAlreadyExists_ReturnsFailureAndDoesNotSave()
    {
        var fakeRepo = new FakeProjectRepository();
        fakeRepo.Seed(new Project(
            "Otro", "my-slug", "https://img.png", "Desc", "Content"));
        var fakeUow = new FakeUnitOfWork();
        var handler = new CreateProjectCommandHandler(fakeRepo, fakeUow);
        var command = new CreateProjectCommand(
            "Title", "my-slug", "https://img.png", "Desc", "Content");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Project.SlugAlreadyExists");
        fakeRepo.AddCallCount.Should().Be(0);
        fakeUow.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenTheSlugOfASoftDeletedProjectExists_StillReturnsFailure()
    {
        // El indice unico de la base cubre las filas soft-deleted: el slug de
        // algo que se borro sigue ocupado.
        var fakeRepo = new FakeProjectRepository();
        var deleted = new Project(
            "Borrado", "my-slug", "https://img.png", "Desc", "Content");
        deleted.MarkAsDeleted();
        fakeRepo.Seed(deleted);
        var fakeUow = new FakeUnitOfWork();
        var handler = new CreateProjectCommandHandler(fakeRepo, fakeUow);
        var command = new CreateProjectCommand(
            "Title", "my-slug", "https://img.png", "Desc", "Content");

        var result = await handler.Handle(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Project.SlugAlreadyExists");
        fakeUow.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithTechnologies_StoresThemInTheAuthorOrder()
    {
        var fakeRepo = new FakeProjectRepository();
        var fakeUow = new FakeUnitOfWork();
        var handler = new CreateProjectCommandHandler(fakeRepo, fakeUow);
        var command = new CreateProjectCommand(
            "Title", "my-slug", "https://img.png", "Desc", "Content",
            new[] { "Astro", "TypeScript" });

        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        fakeRepo.Projects.Should().ContainSingle();
        fakeRepo.Projects[0].Technologies.Should().Equal("Astro", "TypeScript");
    }

    [Fact]
    public async Task Handle_WithoutTechnologies_StoresAnEmptyList()
    {
        var fakeRepo = new FakeProjectRepository();
        var fakeUow = new FakeUnitOfWork();
        var handler = new CreateProjectCommandHandler(fakeRepo, fakeUow);
        var command = new CreateProjectCommand(
            "Title", "my-slug", "https://img.png", "Desc", "Content");

        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        fakeRepo.Projects.Should().ContainSingle();
        fakeRepo.Projects[0].Technologies.Should().BeEmpty();
    }
}
