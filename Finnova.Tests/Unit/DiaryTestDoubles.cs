using System.Collections.Concurrent;
using Finnova.Models.Contracts.Lookups;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectorDiary.Images;

namespace Finnova.Tests.Unit;

/// <summary>Lookup Master stand-in holding the seeded diary catalogue; a test may add, remove or deactivate entries.</summary>
public sealed class FakeDiaryLookups : ILookupReferencePort
{
    private readonly List<(string Type, string Code, string Label)> _items = new();

    public FakeDiaryLookups()
    {
        foreach (var (type, subs) in DiaryRules.DefaultCatalogue)
        {
            _items.Add((DiaryRules.TypeLookupType, type, type));
            foreach (var sub in subs) _items.Add((DiaryRules.SubTypeLookupType, DiaryRules.SubTypeLookupCode(type, sub), sub));
        }
    }

    public void Add(string lookupType, string code, string label) => _items.Add((lookupType, code, label));
    public void Remove(string lookupType, string code) => _items.RemoveAll(x => x.Type == lookupType && x.Code == code);

    public Task<List<LookupDropdownItemResponse>> GetActiveAsync(string module, string type, CancellationToken ct) =>
        Task.FromResult(module != DiaryRules.LookupModule
            ? new List<LookupDropdownItemResponse>()
            : _items.Where(x => x.Type == type).Select(x => new LookupDropdownItemResponse(Guid.NewGuid(), x.Code, x.Label)).ToList());

    public Task<bool> ExistsActiveAsync(string module, string type, string code, CancellationToken ct) =>
        Task.FromResult(module == DiaryRules.LookupModule && _items.Any(x => x.Type == type && x.Code == code));
}

/// <summary>In-memory image store for tests.</summary>
public sealed class InMemoryDiaryImageStore : IDiaryImageStore
{
    public ConcurrentDictionary<string, byte[]> Blobs { get; } = new();
    public bool FailPuts { get; set; }

    public Task<string> PutAsync(Guid remarkId, byte[] content, string contentType, CancellationToken ct)
    {
        if (FailPuts) throw new Finnova.Models.Domain.Exceptions.DebtCollectorDiaryStorageException("storage down");
        var key = $"{remarkId:N}/{Guid.NewGuid():N}.bin";
        Blobs[key] = content;
        return Task.FromResult(key);
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct) =>
        Task.FromResult<Stream?>(Blobs.TryGetValue(storageKey, out var b) ? new MemoryStream(b) : null);

    public Task DeleteAsync(string storageKey, CancellationToken ct)
    {
        Blobs.TryRemove(storageKey, out _);
        return Task.CompletedTask;
    }
}

/// <summary>
/// The EF InMemory provider does not generate rowversion values. This interceptor stamps a new value on every added or modified
/// row that has a RowVersion byte[] property, as SQL Server does, so optimistic concurrency can be tested.
/// </summary>
public sealed class RowVersionStampInterceptor : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
{
    private static long _counter;

    public override Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> SavingChanges(
        Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return result;
    }

    public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
        Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void Stamp(Microsoft.EntityFrameworkCore.DbContext? db)
    {
        if (db is null) return;
        foreach (var e in db.ChangeTracker.Entries().Where(x => x.State is Microsoft.EntityFrameworkCore.EntityState.Added or Microsoft.EntityFrameworkCore.EntityState.Modified))
        {
            var p = e.Metadata.FindProperty("RowVersion");
            if (p is null || p.ClrType != typeof(byte[])) continue;
            e.Property("RowVersion").CurrentValue = BitConverter.GetBytes(Interlocked.Increment(ref _counter));
        }
    }
}
