using Application.Abstractions.Common;
using Domain.Entities;

namespace Application.Abstractions.Persistence
{
    public interface IProjectRepository
    {
        Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default);

        Task<Project?> GetBySlugAsync(string slug, CancellationToken ct = default);

        // Si el slug esta tomado. Incluye las filas soft-deleted: el indice
        // unico de la base las cubre, asi que el slug de un project borrado
        // sigue ocupado.
        Task<bool> ExistsBySlugAsync(string slug, CancellationToken ct = default);

        Task<IReadOnlyList<Project>> GetAllNotDeletedAsync(CancellationToken ct = default);

        Task<IReadOnlyList<Project>> GetPagedNotDeletedAsync(int page, int pageSize, CancellationToken ct = default);

        Task<int> CountNotDeletedAsync(CancellationToken ct = default);

        Task<IReadOnlyList<Project>> GetAllAndDeletedAsync(CancellationToken ct = default);

        Task<Result> AddAsync(Project project, CancellationToken ct = default);

        Task<Result> UpdateAsync(Project project, CancellationToken ct = default);

        Task<Result> SoftDeleteAsync(Project project, CancellationToken ct = default);
        
        Task<Result> RestoreAsync(Project project, CancellationToken ct = default);
        
        Task<Result> HardDeleteAsync(Project project, CancellationToken ct = default);
    }
}
