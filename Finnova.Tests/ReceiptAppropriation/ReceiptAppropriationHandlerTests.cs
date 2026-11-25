using Finnova.Models.Contracts.ReceiptAppropriation;
using Finnova.Models.Domain.Entities;
using ReceiptAppropriationEntity = Finnova.Models.Domain.Entities.ReceiptAppropriation;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ReceiptAppropriation;
using Finnova.Service.ReceiptAppropriation.Ports;
using Microsoft.AspNetCore.Mvc.Testing;
using Moq;
using System.Net;
using System.Security.Claims;
using Xunit;

namespace Finnova.Tests.ReceiptAppropriation;

public sealed class ReceiptAppropriationHandlerTests
{
    [Fact]
    public async Task ConfirmRejectsTotalAboveReceiptWithoutWriting()
    {
        var receipt = Receipt();
        var receiptPort = ReceiptPort(receipt);
        var due = Due(receipt.CustomerId, 40000m);
        var duePort = DuePort(receipt, due);
        var scope = Scope(receipt);
        var request = new ConfirmAppropriationRequest(Guid.NewGuid(), AppropriationMode.Manual,
            new[] { new ConfirmAllocationRequest(due.Id, 35000.01m) }, false,
            $"{receipt.Version}|{due.Id}:{due.Version}");
        var handler = Handler(receiptPort, duePort, scope);

        await Assert.ThrowsAsync<ReceiptAppropriationReconciliationException>(() => handler.Handle(
            new ConfirmAppropriationCommand(receipt.Id, request, User(), "tester", "corr"), CancellationToken.None));
        duePort.Verify(x => x.ReserveAsync(It.IsAny<IReadOnlyList<DueReservation>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmRequiresAnAdvanceAccountForPositiveResidual()
    {
        var receipt = Receipt(amount: 100m);
        var due = Due(receipt.CustomerId, 40m);
        var receiptPort = ReceiptPort(receipt);
        var duePort = DuePort(receipt, due);
        var scope = Scope(receipt);
        var request = new ConfirmAppropriationRequest(Guid.NewGuid(), AppropriationMode.Manual,
            new[] { new ConfirmAllocationRequest(due.Id, 40m) }, true,
            $"{receipt.Version}|{due.Id}:{due.Version}");
        var handler = Handler(receiptPort, duePort, scope);

        await Assert.ThrowsAsync<ReceiptAppropriationAdvanceAccountException>(() => handler.Handle(
            new ConfirmAppropriationCommand(receipt.Id, request, User(), "tester", "corr"), CancellationToken.None));
    }

    [Fact]
    public async Task ConfirmRejectsAStalePreviewFingerprintBeforeReservation()
    {
        var receipt = Receipt();
        var due = Due(receipt.CustomerId, 100m);
        var request = new ConfirmAppropriationRequest(Guid.NewGuid(), AppropriationMode.Manual,
            new[] { new ConfirmAllocationRequest(due.Id, 10m) }, true, "stale-fingerprint");
        var duePort = DuePort(receipt, due);
        var handler = Handler(ReceiptPort(receipt), duePort, Scope(receipt));

        var error = await Assert.ThrowsAsync<ReceiptAppropriationConflictException>(() => handler.Handle(
            new ConfirmAppropriationCommand(receipt.Id, request, User(), "tester", "corr"), CancellationToken.None));
        Assert.Equal(ReceiptAppropriationErrorCodes.StaleData, error.ErrorCode);
        duePort.Verify(x => x.ReserveAsync(It.IsAny<IReadOnlyList<DueReservation>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RepeatingTheSameClientRequestReturnsTheStoredAppropriation()
    {
        var receipt = Receipt(amount: 100m);
        var due = Due(receipt.CustomerId, 100m);
        var requestId = Guid.NewGuid();
        var stored = new ReceiptAppropriationEntity
        {
            ReceiptId = receipt.Id,
            ClientRequestId = requestId,
            Mode = AppropriationMode.Manual,
            ReceiptAmount = 100m,
            DueAllocationTotal = 100m,
            CustomerId = receipt.CustomerId,
            CompanyId = receipt.CompanyId,
            LineOfBusinessId = receipt.LineOfBusinessId,
            ConfirmedBy = "original"
        };
        stored.Allocations.Add(new ReceiptAllocation
        {
            PendingDueId = due.Id,
            AccountId = due.AccountId,
            AccountNumber = due.AccountNumber,
            CustomerId = due.CustomerId,
            CashFlowDueType = due.DueType,
            DueDate = due.DueDate,
            AllocatedAmount = 100m,
            OutstandingAmountAtConfirm = 100m,
            DueRowVersionAtConfirm = due.Version
        });
        var repository = new Mock<IReceiptAppropriationRepository>();
        repository.Setup(x => x.FindByClientRequestIdAsync(requestId, It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        var request = new ConfirmAppropriationRequest(requestId, AppropriationMode.Manual,
            new[] { new ConfirmAllocationRequest(due.Id, 100m) }, false);
        var handler = Handler(ReceiptPort(receipt), DuePort(receipt, due), Scope(receipt), repository.Object);

        var response = await handler.Handle(new ConfirmAppropriationCommand(receipt.Id, request, User(), "replay", "corr"), CancellationToken.None);

        Assert.Equal(stored.Id, response.AppropriationId);
        Assert.Equal("original", response.Actor);
    }

    [Fact]
    public async Task UnauthenticatedAppropriationRequestReturns401()
    {
        await using var factory = new WebApplicationFactory<Finnova.AccountsService.Controllers.ReceiptAppropriationController>();
        using var client = factory.CreateClient();
        var response = await client.GetAsync($"/api/receipt-appropriation/{Guid.NewGuid()}/dues");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static ConfirmAppropriationCommandHandler Handler(
        Mock<IReceiptContextPort> receipts,
        Mock<IPendingDuePort> dues,
        Mock<IAppropriationScopeResolver> scope,
        IReceiptAppropriationRepository? repository = null)
        => new(receipts.Object, dues.Object, Mock.Of<IAppropriationRuleResolver>(), Mock.Of<IAdvanceAccountPort>(),
            scope.Object, repository ?? Mock.Of<IReceiptAppropriationRepository>(), Mock.Of<IApplicationUnitOfWork>());

    private static Mock<IReceiptContextPort> ReceiptPort(ReceiptContext receipt)
    {
        var port = new Mock<IReceiptContextPort>();
        port.Setup(x => x.GetAsync(receipt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(receipt);
        port.Setup(x => x.CanAppropriateAsync(receipt, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return port;
    }

    private static Mock<IPendingDuePort> DuePort(ReceiptContext receipt, params PendingDueProjection[] dues)
    {
        var port = new Mock<IPendingDuePort>();
        port.Setup(x => x.GetEligibleAsync(receipt, It.IsAny<CancellationToken>())).ReturnsAsync(dues);
        return port;
    }

    private static Mock<IAppropriationScopeResolver> Scope(ReceiptContext receipt)
    {
        var scope = new Mock<IAppropriationScopeResolver>();
        scope.Setup(x => x.ResolveAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthorizationScope(new[] { receipt.CompanyId }.ToHashSet(),
                new[] { receipt.LineOfBusinessId }.ToHashSet(), new HashSet<Guid>(), true));
        scope.Setup(x => x.CanAccess(It.IsAny<AuthorizationScope>(), receipt)).Returns(true);
        return scope;
    }

    private static ReceiptContext Receipt(decimal amount = 35000m)
        => new(Guid.NewGuid(), Guid.NewGuid(), "CUST-1", Guid.NewGuid(), Guid.NewGuid(), amount, "INR", "PendingAuthorization", "1");

    private static PendingDueProjection Due(Guid customerId, decimal amount)
        => new(Guid.NewGuid(), Guid.NewGuid(), "ACC-1", customerId, CashFlowDueType.Installment,
            new DateOnly(2026, 1, 1), amount, "Collectible", "1");

    private static ClaimsPrincipal User()
        => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "tester") }, "test"));
}
