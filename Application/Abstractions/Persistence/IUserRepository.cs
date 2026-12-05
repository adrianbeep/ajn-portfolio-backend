using Application.Abstractions.Common;
using Domain.Entities;

namespace Application.Abstractions.Persistence
{
    public interface IUserRepository
    {
        Task<ApplicationUser?> GetByEmailAsync(string email, CancellationToken ct = default);

        Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default);

        /// <summary>
        /// Si hay algun usuario registrado. El token de bootstrap es de un solo uso:
        /// en cuanto existe el primer admin, el endpoint de register queda inutil.
        /// </summary>
        Task<bool> ExistsAnyAsync(CancellationToken ct = default);

        Task<Result> AddAsync(ApplicationUser applicationUser, string password, CancellationToken ct = default);

        Task<bool> CheckPasswordAsync(ApplicationUser applicationUser, string password, CancellationToken ct = default);

        Task<Result> AddToRoleAsync(ApplicationUser applicationUser, string role, CancellationToken ct = default);
    }
}
