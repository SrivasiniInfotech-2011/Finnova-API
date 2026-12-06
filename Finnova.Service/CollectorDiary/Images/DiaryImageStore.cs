using Finnova.Models.Domain.Exceptions;
using Finnova.Service.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectorDiary.Images;

/// <summary>Settings for diary remark images, section "DebtCollectorDiary:Images".</summary>
public sealed class DiaryImageOptions
{
    public const string SectionName = "DebtCollectorDiary:Images";

    /// <summary>Blob container (Azure) or bucket (AWS) that holds the image bytes.</summary>
    public string Container { get; set; } = "debt-collector-diary-images";
}

/// <summary>Stores the bytes of remark images. The database keeps only the returned key.</summary>
public interface IDiaryImageStore
{
    /// <summary>Stores the bytes and returns the storage key (never derived from the client file name).</summary>
    Task<string> PutAsync(Guid remarkId, byte[] content, string contentType, CancellationToken ct);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct);
    Task DeleteAsync(string storageKey, CancellationToken ct);
}

/// <summary>
/// <see cref="IDiaryImageStore"/> on the platform blob storage abstraction (<see cref="IBlobStorageService"/>, Azure or AWS
/// by configuration). The service is resolved on first use so a host without blob settings still serves every other endpoint;
/// a missing or failing storage becomes <see cref="DebtCollectorDiaryStorageException"/> (503).
/// </summary>
public sealed class BlobDiaryImageStore(IServiceProvider services, IOptions<DiaryImageOptions> options) : IDiaryImageStore
{
    private string Container => options.Value.Container;

    private IBlobStorageService Blobs()
    {
        try { return services.GetRequiredService<IBlobStorageService>(); }
        catch (Exception ex) when (ex is InvalidOperationException)
        {
            throw new DebtCollectorDiaryStorageException("Image storage is not configured. Ask an administrator to configure BlobStorage.", ex);
        }
    }

    public async Task<string> PutAsync(Guid remarkId, byte[] content, string contentType, CancellationToken ct)
    {
        var key = $"{remarkId:N}/{Guid.NewGuid():N}.bin";
        try
        {
            await using var ms = new MemoryStream(content, writable: false);
            await Blobs().UploadAsync(Container, key, ms, contentType, ct);
            return key;
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or DebtCollectorDiaryStorageException))
        {
            throw new DebtCollectorDiaryStorageException("The image could not be stored. Try again later.", ex);
        }
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct)
    {
        try { return await Blobs().DownloadAsync(Container, storageKey, ct); }
        catch (FileNotFoundException) { return null; }
        catch (Exception ex) when (ex is not (OperationCanceledException or DebtCollectorDiaryStorageException))
        {
            throw new DebtCollectorDiaryStorageException("The image could not be read. Try again later.", ex);
        }
    }

    public async Task DeleteAsync(string storageKey, CancellationToken ct)
    {
        try { await Blobs().DeleteAsync(Container, storageKey, ct); }
        catch (Exception ex) when (ex is not (OperationCanceledException or DebtCollectorDiaryStorageException))
        {
            throw new DebtCollectorDiaryStorageException("The image could not be removed from storage.", ex);
        }
    }
}
