using System.Security.Cryptography;
using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectorDiary.Images;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;

namespace Finnova.Service.CollectorDiary.Commands;

/// <summary>One uploaded file: client name, declared content type and the bytes (already read, at most the size limit).</summary>
public sealed record DiaryImageUpload(string FileName, string? ContentType, byte[] Content);

public sealed record AddRemarkImagesCommand(Guid RemarkId, IReadOnlyList<DiaryImageUpload> Files, Guid ActorUserId)
    : IRequest<List<RemarkImageResponse>>;

public sealed record DeleteRemarkImageCommand(Guid RemarkId, Guid ImageId, Guid ActorUserId) : IRequest;

public sealed record DiaryImageContent(Stream Content, string ContentType, string FileName);

public sealed record GetRemarkImageQuery(Guid RemarkId, Guid ImageId, Guid ActorUserId) : IRequest<DiaryImageContent>;

/// <summary>
/// The author attaches jpg or png images (max 5 MB each, max 5 per remark, A19) to an open remark. Type and size are checked
/// against the declared content type and the magic bytes before anything is stored. The bytes go to blob storage, the database
/// keeps metadata and the key.
/// </summary>
public sealed class AddRemarkImagesCommandHandler(IDebtCollectorDiaryRepository repo, IDiaryImageStore store, IClock clock)
    : IRequestHandler<AddRemarkImagesCommand, List<RemarkImageResponse>>
{
    public async Task<List<RemarkImageResponse>> Handle(AddRemarkImagesCommand cmd, CancellationToken ct)
    {
        if (cmd.Files.Count == 0) throw new DebtCollectorDiaryValidationException("Select at least one image.");
        var remark = await DiaryMapper.GetVisibleAsync(repo, cmd.RemarkId, cmd.ActorUserId, ct);
        await DiaryMapper.EnsureAuthorMayChangeAsync(repo, remark, cmd.ActorUserId, ct);

        // shortcut: the 5-image limit is checked, not locked; two parallel uploads could pass 5. Upgrade to a row lock if that matters.
        var existing = (await repo.GetImagesAsync(remark.Id, ct)).Count;
        if (existing + cmd.Files.Count > DiaryRules.MaxImagesPerRemark)
            throw new DebtCollectorDiaryValidationException(
                $"A remark can have at most {DiaryRules.MaxImagesPerRemark} images ({existing} already attached).");

        var checkedFiles = new List<(DiaryImageUpload File, string Type, string Name)>();
        foreach (var f in cmd.Files)
        {
            var name = DiaryRules.SanitizeFileName(f.FileName);
            if (f.Content.Length == 0) throw new DebtCollectorDiaryValidationException($"{name} is empty.");
            if (f.Content.Length > DiaryRules.MaxImageBytes)
                throw new DebtCollectorDiaryValidationException($"{name} is larger than {DiaryRules.MaxImageBytes / (1024 * 1024)} MB.");
            var declared = DiaryRules.NormalizeImageContentType(f.ContentType)
                ?? throw new DebtCollectorDiaryValidationException($"{name} must be a jpg or png image.");
            if (DiaryRules.DetectImageType(f.Content) != declared)
                throw new DebtCollectorDiaryValidationException($"{name} is not a valid {(declared == DiaryRules.Png ? "png" : "jpg")} image.");
            checkedFiles.Add((f, declared, name));
        }

        var now = clock.UtcNow;
        var stored = new List<DebtCollectorRemarkImage>();
        try
        {
            foreach (var (file, type, name) in checkedFiles)
            {
                var key = await store.PutAsync(remark.Id, file.Content, type, ct);
                var row = new DebtCollectorRemarkImage
                {
                    RemarkId = remark.Id, DiaryId = remark.DiaryId, FileName = name, ContentType = type, SizeBytes = file.Content.Length,
                    StorageKey = key, ContentHash = Convert.ToHexString(SHA256.HashData(file.Content)).ToLowerInvariant(),
                    UploadedByUserId = cmd.ActorUserId, UploadedAtUtc = now,
                };
                stored.Add(row);
                repo.AddImage(row);
            }
            await repo.SaveAsync(ct);
        }
        catch
        {
            foreach (var s in stored)
            {
                try { await store.DeleteAsync(s.StorageKey, CancellationToken.None); } catch { /* keep the original failure */ }
            }
            throw;
        }

        var users = await repo.GetUserNamesAsync(new[] { cmd.ActorUserId }, ct);
        return stored.Select(i => DiaryMapper.MapImage(i, users)).ToList();
    }
}

/// <summary>Soft delete by the author while the task is open. The blob is kept.</summary>
public sealed class DeleteRemarkImageCommandHandler(IDebtCollectorDiaryRepository repo, IClock clock)
    : IRequestHandler<DeleteRemarkImageCommand>
{
    public async Task Handle(DeleteRemarkImageCommand cmd, CancellationToken ct)
    {
        var remark = await DiaryMapper.GetVisibleAsync(repo, cmd.RemarkId, cmd.ActorUserId, ct);
        var image = await repo.GetImageAsync(remark.Id, cmd.ImageId, ct)
            ?? throw new DebtCollectorDiaryNotFoundException("The image was not found.");
        await DiaryMapper.EnsureAuthorMayChangeAsync(repo, remark, cmd.ActorUserId, ct);
        image.IsDeleted = true;
        image.DeletedAtUtc = clock.UtcNow;
        image.DeletedByUserId = cmd.ActorUserId;
        await repo.SaveAsync(ct);
    }
}

/// <summary>An image is as visible as its remark: a Confidential remark's images are only for the sender and the assignee (404 otherwise).</summary>
public sealed class GetRemarkImageQueryHandler(IDebtCollectorDiaryRepository repo, IDiaryImageStore store)
    : IRequestHandler<GetRemarkImageQuery, DiaryImageContent>
{
    public async Task<DiaryImageContent> Handle(GetRemarkImageQuery q, CancellationToken ct)
    {
        var remark = await DiaryMapper.GetVisibleAsync(repo, q.RemarkId, q.ActorUserId, ct);
        var image = await repo.GetImageAsync(remark.Id, q.ImageId, ct)
            ?? throw new DebtCollectorDiaryNotFoundException("The image was not found.");
        var stream = await store.OpenReadAsync(image.StorageKey, ct)
            ?? throw new DebtCollectorDiaryNotFoundException("The image file was not found.");
        return new DiaryImageContent(stream, image.ContentType, image.FileName);
    }
}
