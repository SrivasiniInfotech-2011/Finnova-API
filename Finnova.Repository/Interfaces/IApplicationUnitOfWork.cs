using Microsoft.EntityFrameworkCore.Storage;
using Finnova.Repository.Context;

namespace Finnova.Repository.Interfaces;

public interface IApplicationUnitOfWork
{
    FinnovaDbContext Context { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = default);
}