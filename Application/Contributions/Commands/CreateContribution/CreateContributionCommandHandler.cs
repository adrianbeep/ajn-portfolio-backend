using Application.Abstractions.Common;
using Application.Abstractions.Persistence;
using Domain.Entities;
using MediatR;

namespace Application.Contributions.Commands.CreateContribution;

public class CreateContributionCommandHandler 
    : IRequestHandler<CreateContributionCommand, Result<Guid>>
{
    private readonly IContributionRepository _repository;
    private readonly IUnitOfWork _uow;

    public CreateContributionCommandHandler(IContributionRepository repository,
        IUnitOfWork uow)
    {
        _repository = repository;
        _uow = uow;
    }

    public async Task<Result<Guid>> Handle(
        CreateContributionCommand command,
        CancellationToken ct = default)
    {
        // El slug es la clave del dominio y el indice unico de la base lo
        // cubre. Sin este chequeo, un slug repetido llega al insert y revienta
        // como un 500 de servidor, cuando es un error del cliente.
        if (await _repository.ExistsBySlugAsync(command.Slug, ct))
        {
            return Result<Guid>.Failure(
                new Error("Contribution.SlugAlreadyExists", $"Slug '{command.Slug}' is already in use."));
        }

        var contribution = new Contribution(
            command.Title,
            command.Slug,
            command.UrlThumbnail,
            command.UrlPrContribution,
            command.Description,
            command.Content);

        var addResult = await _repository.AddAsync(contribution, ct);
        
        if (!addResult.IsSuccess)
            return Result<Guid>.Failure(addResult.Error);

        await _uow.SaveChangesAsync(ct);
        return Result<Guid>.Success(contribution.Id);
    }
}
