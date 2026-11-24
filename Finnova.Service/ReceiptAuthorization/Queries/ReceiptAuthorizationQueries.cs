using Finnova.Models.Contracts.ReceiptAuthorization;
using MediatR;

namespace Finnova.Service.ReceiptAuthorization.Queries;

public sealed record GetReceiptAuthorizationReviewPageQuery(ReceiptAuthorizationReviewFilter Filter, string ActorId) : IRequest<ReceiptAuthorizationPageResponse>;
public sealed record GetReceiptAuthorizationReviewQuery(Guid ReceiptId, string ActorId) : IRequest<ReceiptAuthorizationReviewResponse>;
public sealed record GetReceiptAuthorizationAuditQuery(Guid ReceiptId, string ActorId) : IRequest<IReadOnlyList<ReceiptAuthorizationAuditEntryResponse>>;
public sealed record GetReceiptPostingStatusQuery(Guid ReceiptId, string ActorId) : IRequest<ReceiptPostingStatusResponse>;
public sealed record GetReceiptTraceQuery(Guid ReceiptId, string ActorId) : IRequest<ReceiptTraceResponse>;
public sealed record GetReceiptPrintEligibilityQuery(Guid ReceiptId, string ActorId) : IRequest<ReceiptPrintEligibilityResponse>;