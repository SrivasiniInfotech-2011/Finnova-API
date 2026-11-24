using Finnova.Models.Contracts.ReceiptAuthorization;
using MediatR;

namespace Finnova.Service.ReceiptAuthorization.Commands;

public sealed record AuthorizeReceiptCommand(Guid ReceiptId, AuthorizeReceiptRequest Request, string ActorId, string CorrelationId) : IRequest<ReceiptAuthorizationDecisionResponse>;
public sealed record RejectReceiptCommand(Guid ReceiptId, RejectReceiptRequest Request, string ActorId, string CorrelationId) : IRequest<ReceiptAuthorizationDecisionResponse>;
public sealed record ReconcileReceiptPostingStatusCommand(Guid ReceiptId, ReceiptAuthorizationPostStatusRequest Request, string InternalActor, string CorrelationId) : IRequest<ReceiptPostingStatusResponse>;