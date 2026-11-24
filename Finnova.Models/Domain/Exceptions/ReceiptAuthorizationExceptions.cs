namespace Finnova.Models.Domain.Exceptions;

public static class ReceiptAuthorizationRuleKeys
{
    public const string MakerCannotAuthorizeOwnReceipt = "MAKER_CANNOT_AUTHORIZE_OWN_RECEIPT";
    public const string InvalidAuthorizationState = "INVALID_AUTHORIZATION_STATE";
    public const string WorkflowConfigurationMissing = "WORKFLOW_CONFIGURATION_MISSING";
    public const string WorkflowConfigurationConflict = "WORKFLOW_CONFIGURATION_CONFLICT";
    public const string AccountBranchUnresolved = "ACCOUNT_BRANCH_UNRESOLVED";
    public const string InterBranchConfigurationMissing = "INTER_BRANCH_CONFIGURATION_MISSING";
    public const string PostingIdentityMismatch = "POSTING_IDENTITY_MISMATCH";
    public const string PrintingNotAvailable = "PRINTING_NOT_AVAILABLE";
    public const string IdempotencyConflict = "IDEMPOTENCY_CONFLICT";
    public const string ScopeDenied = "SCOPE_DENIED";
}

public abstract class ReceiptAuthorizationException : Exception
{
    protected ReceiptAuthorizationException(string message, string? rule = null) : base(message) => Rule = rule;
    public abstract string ErrorCode { get; }
    public abstract int StatusCode { get; }
    public string? Rule { get; }
}

public sealed class ReceiptAuthorizationValidationException : ReceiptAuthorizationException
{
    public ReceiptAuthorizationValidationException(string message) : base(message) { }
    public override string ErrorCode => "ERR-RCA-400";
    public override int StatusCode => 400;
}

public sealed class ReceiptAuthorizationNotFoundException : ReceiptAuthorizationException
{
    public ReceiptAuthorizationNotFoundException(string message) : base(message) { }
    public static ReceiptAuthorizationNotFoundException ForReceipt(Guid id) => new($"Receipt '{id}' was not found.");
    public override string ErrorCode => "ERR-RCA-404";
    public override int StatusCode => 404;
}

public sealed class ReceiptAuthorizationForbiddenException : ReceiptAuthorizationException
{
    public ReceiptAuthorizationForbiddenException(string message) : base(message, ReceiptAuthorizationRuleKeys.ScopeDenied) { }
    public override string ErrorCode => "ERR-RCA-403";
    public override int StatusCode => 403;
}

public sealed class ReceiptAuthorizationConflictException : ReceiptAuthorizationException
{
    public ReceiptAuthorizationConflictException(string message, string rule) : base(message, rule) { }
    public override string ErrorCode => "ERR-RCA-409";
    public override int StatusCode => 409;
}

public sealed class ReceiptAuthorizationBusinessRuleException : ReceiptAuthorizationException
{
    public ReceiptAuthorizationBusinessRuleException(string message, string rule) : base(message, rule) { }
    public override string ErrorCode => "ERR-RCA-422";
    public override int StatusCode => 422;
}

public sealed class ReceiptAuthorizationDependencyException : ReceiptAuthorizationException
{
    public ReceiptAuthorizationDependencyException(string message) : base(message) { }
    public override string ErrorCode => "ERR-RCA-503";
    public override int StatusCode => 503;
}

public static class ReceiptAuthorizationMessages
{
    public const string MakerCannotAuthorizeOwnReceipt = "Maker cannot authorize their own receipt";
    public const string Unexpected = "Unexpected error.";
}