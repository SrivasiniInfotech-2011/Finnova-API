using Finnova.Models.Domain.ValueObjects;

namespace Finnova.Service.CollectionsReports.Ports;

// ---- Deferred data sources (Assumption A15). Defaults are empty; replace the registration when a source exists. ----

/// <summary>Provision held for the NPA accounts, by Line of Business. FINNOVA-15 is a spec only today.</summary>
public interface IProvisionAmountSource
{
    bool IsConfigured { get; }
    Task<IReadOnlyDictionary<Guid, decimal>> GetByLineOfBusinessAsync(
        IReadOnlyCollection<NpaPosition> closingPositions, DateOnly asOn, CancellationToken ct);
}

public sealed class NullProvisionAmountSource : IProvisionAmountSource
{
    public bool IsConfigured => false;
    public Task<IReadOnlyDictionary<Guid, decimal>> GetByLineOfBusinessAsync(
        IReadOnlyCollection<NpaPosition> closingPositions, DateOnly asOn, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, decimal>>(new Dictionary<Guid, decimal>());
}

// ---- E-mail (delivery is deferred to a separate story; no SMTP code in this build) ----

public sealed record MailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>Port for a future e-mail delivery story. Nothing calls it yet.</summary>
public interface IReportMailer
{
    Task SendAsync(IReadOnlyList<string> recipients, string subject, string body,
        IReadOnlyList<MailAttachment> attachments, CancellationToken ct);
}

/// <summary>Raised by the default mailer. E-mail delivery is not configured.</summary>
public sealed class ReportMailNotConfiguredException(string message) : Exception(message);

public sealed class NotConfiguredReportMailer : IReportMailer
{
    public Task SendAsync(IReadOnlyList<string> recipients, string subject, string body,
        IReadOnlyList<MailAttachment> attachments, CancellationToken ct) =>
        throw new ReportMailNotConfiguredException("E-mail delivery is not configured.");
}
