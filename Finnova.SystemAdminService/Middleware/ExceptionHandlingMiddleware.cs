using Finnova.Models.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Finnova.SystemAdminService.Middleware;

/// <summary>
/// Translates domain and validation exceptions into RFC 7807 <see cref="ProblemDetails"/>
/// responses with a stable <c>code</c> extension the frontend branches on.
/// <para>Lookup branch:</para>
/// <list type="bullet">
///   <item><see cref="LookupLockedException"/> -> 409 (ERR-LKP-005)</item>
///   <item><see cref="LookupNotFoundException"/> -> 404 (ERR-LKP-404)</item>
///   <item><see cref="LookupInUseException"/> -> 409 (ERR-LKP-409)</item>
/// </list>
/// <para>Nationality branch:</para>
/// <list type="bullet">
///   <item><see cref="NationalityNotFoundException"/> -> 404 (ERR-NAT-404)</item>
///   <item><see cref="NationalityDuplicateCodeException"/> -> 409 (ERR-NAT-409)</item>
/// </list>
/// <para>Shared branch (both features route validation through the same MediatR
/// <c>ValidationBehavior</c>, so a <see cref="FluentValidation.ValidationException"/> is not
/// distinguishable by type). The <c>code</c> family is selected from the request path so a
/// nationality request yields ERR-NAT-400 / ERR-NAT-500 and every other request keeps the
/// existing ERR-LKP-400 / ERR-LKP-500 behavior):</para>
/// <list type="bullet">
///   <item><see cref="FluentValidation.ValidationException"/> -> 400 (ERR-NAT-400 / ERR-LKP-400)</item>
///   <item>any other exception -> 500 (ERR-NAT-500 / ERR-LKP-500)</item>
/// </list>
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;

    public ExceptionHandlingMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await _next(ctx);
        }
        catch (Exception ex)
        {
            // The shared ValidationException and the unhandled fallback are not distinguishable
            // by exception type across the Lookup and Nationality features (both flow through the
            // same MediatR ValidationBehavior). Select the error-code family from the request path
            // so nationality requests surface ERR-NAT-* while everything else keeps ERR-LKP-*.
            var isNationality = ctx.Request.Path.StartsWithSegments("/api/nationality",
                StringComparison.OrdinalIgnoreCase);
            var isDcn = ctx.Request.Path.StartsWithSegments("/api/dcn",
                StringComparison.OrdinalIgnoreCase);
            var validationCode = isDcn ? "ERR-DCN-400" : isNationality ? "ERR-NAT-400" : "ERR-LKP-400";
            var fallbackCode = isDcn ? "ERR-DCN-500" : isNationality ? "ERR-NAT-500" : "ERR-LKP-500";

            var isCourt = ctx.Request.Path.StartsWithSegments("/api/court", StringComparison.OrdinalIgnoreCase);
            var validationCourtCode = isCourt ? "ERR-CRT-400" : isDcn ? "ERR-DCN-400" : isNationality ? "ERR-NAT-400" : "ERR-LKP-400";
            var fallbackCourtCode = isCourt ? "ERR-CRT-500" : isDcn ? "ERR-DCN-500" : isNationality ? "ERR-NAT-500" : "ERR-LKP-500";
            var isEntity = ctx.Request.Path.StartsWithSegments("/api/entity",    StringComparison.OrdinalIgnoreCase);
            var validationEntityCode = isEntity ? "ERR-ENT-400" : isCourt ? "ERR-CRT-400" : isDcn ? "ERR-DCN-400" : isNationality ? "ERR-NAT-400" : "ERR-LKP-400";
            var fallbackEntityCode = isEntity ? "ERR-ENT-500" : isCourt ? "ERR-CRT-500" : isDcn ? "ERR-DCN-500" : isNationality ? "ERR-NAT-500" : "ERR-LKP-500";
            var isDraweeBank = ctx.Request.Path.StartsWithSegments("/api/draweebank",StringComparison.OrdinalIgnoreCase);
            var validationDraweeBankCode = isDraweeBank ? "ERR-DRB-400" : validationCode;
            var fallbackDraweeBankCode = isDraweeBank ? "ERR-DRB-500" : fallbackCode;
            var isUser = ctx.Request.Path.StartsWithSegments("/api/user", StringComparison.OrdinalIgnoreCase);
            var validationUserCode = isUser ? "ERR-USR-400" : validationEntityCode;
            var fallbackUserCode = isUser ? "ERR-USR-500" : fallbackEntityCode;
            var isAsset = ctx.Request.Path.StartsWithSegments("/api/asset", StringComparison.OrdinalIgnoreCase);
            var validationAssetCode = isAsset ? "ERR-AST-400" : validationUserCode;
            var fallbackAssetCode = isAsset ? "ERR-AST-500" : fallbackUserCode;
            var isDocument = ctx.Request.Path.StartsWithSegments("/api/document", StringComparison.OrdinalIgnoreCase);
            var validationDocumentCode = isDocument ? "ERR-DOC-400" : validationAssetCode;
            var fallbackDocumentCode = isDocument ? "ERR-DOC-500" : fallbackAssetCode;
            var isIdentityVerification = ctx.Request.Path.StartsWithSegments("/api/identity-verification", StringComparison.OrdinalIgnoreCase);
            var isCustomer = ctx.Request.Path.StartsWithSegments(
                "/api/customer-onboarding", StringComparison.OrdinalIgnoreCase);
            var validationCustomerCode = isCustomer ? CustomerErrorCodes.Validation : validationDocumentCode;
            var fallbackCustomerCode = isCustomer ? CustomerErrorCodes.Unexpected : fallbackDocumentCode;
            var validationIdentityCode = isIdentityVerification ? "ERR-IVF-400" : validationCustomerCode;
            var fallbackIdentityCode = isIdentityVerification ? "ERR-IVF-500" : fallbackCustomerCode;

            // ---- Debt collection (FINNOVA-29): path-scoped validation and fallback codes ----
            var path = ctx.Request.Path;
            var (validationCollectionsCode, fallbackCollectionsCode) =
                path.StartsWithSegments("/api/aging-bucket", StringComparison.OrdinalIgnoreCase) ? ("ERR-AGB-400", "ERR-AGB-500")
                : path.StartsWithSegments("/api/debt-collector-assignment", StringComparison.OrdinalIgnoreCase) ? ("ERR-DCA-400", "ERR-DCA-500")
                : path.StartsWithSegments("/api/debt-collector-master", StringComparison.OrdinalIgnoreCase) ? ("ERR-DCM-400", "ERR-DCM-500")
                : path.StartsWithSegments("/api/debt-collector-transfer", StringComparison.OrdinalIgnoreCase) ? ("ERR-DCT-400", "ERR-DCT-500")
                : path.StartsWithSegments("/api/debt-collector-diary", StringComparison.OrdinalIgnoreCase) ? ("ERR-DCD-400", "ERR-DCD-500")
                : path.StartsWithSegments("/api/collections-reports", StringComparison.OrdinalIgnoreCase) ? ("ERR-CRP-400", "ERR-CRP-500")
                : (validationIdentityCode, fallbackIdentityCode);
            var (status, code, detail) = ex switch
            {
                // ---- existing lookup branch (unchanged) ----
                LookupLockedException => (StatusCodes.Status409Conflict, LookupLockedException.ErrorCode, ex.Message),
                LookupNotFoundException => (StatusCodes.Status404NotFound, "ERR-LKP-404", ex.Message),
                LookupInUseException => (StatusCodes.Status409Conflict, "ERR-LKP-409", ex.Message),

                // ---- nationality branch (mapped by dedicated exception type) ----
                NationalityNotFoundException => (StatusCodes.Status404NotFound, "ERR-NAT-404", ex.Message),
                NationalityDuplicateCodeException => (StatusCodes.Status409Conflict, NationalityDuplicateCodeException.ErrorCode, ex.Message),

                // ---- new org-hierarchy branch (typed, no message sniffing) ----
                OrganizationNodeNotFoundException => (404, "ERR-ORG-404", ex.Message),
                OrganizationNodeDuplicateCodeException => (409, "ERR-ORG-409", ex.Message),
                OrganizationNodeHasChildrenException => (409, "ERR-ORG-409", ex.Message),
                OrganizationNodeValidationException => (400, "ERR-ORG-400", ex.Message), // self-parent / cycle / depth / parent-not-exists

                // ---- new DCN branch (typed, no message sniffing) ----
                NumberingSchemeNotFoundException => (404, "ERR-DCN-404", ex.Message),
                NumberingSchemeDuplicateCodeException => (409, "ERR-DCN-409", ex.Message),
                NumberingSchemeScopeConflictException => (409, "ERR-DCN-409", ex.Message),
                NumberingSchemeInactiveException => (409, "ERR-DCN-409", ex.Message),
                NumberSequenceExhaustedException => (409, "ERR-DCN-409", ex.Message),
                NumberingSchemeValidationException => (400, "ERR-DCN-400", ex.Message), // template / scope-id consistency
                KycAggregatorNotConfiguredException => (503, "ERR-KYC-503", ex.Message),
                // ---- new Court branch (typed, no message sniffing) ----
                CourtNotFoundException => (404, "ERR-CRT-404", ex.Message),
                CourtDuplicateCodeException => (409, "ERR-CRT-409", ex.Message),

                // ---- new Entity branch (typed, no message sniffing) ----
                EntityNotFoundException => (404, "ERR-ENT-404", ex.Message),
                EntityDuplicateCodeException => (409, "ERR-ENT-409", ex.Message),
                EntityInvalidAttributesException => (400, "ERR-ENT-400", ex.Message), // inapplicable per-type attribute (R1.6/R4.3)

                // ---- new User Management branch (typed, no message sniffing) ----
                UserNotFoundException => (404, "ERR-USR-404", ex.Message),
                UserDuplicateCodeException => (409, "ERR-USR-409", ex.Message),
                UserInactiveMemberException => (409, "ERR-USR-409", ex.Message),
                AuditEntryImmutableException => (409, "ERR-USR-409", ex.Message),
                UserValidationException => (400, "ERR-USR-400", ex.Message),

                // ---- new Drawee Bank branch (typed, no message sniffing) ----
                DraweeBankNotFoundException => (404, "ERR-DRB-404", ex.Message),
                ChallanRuleNotFoundException => (404, "ERR-DRB-404", ex.Message),
                DraweeBankDuplicateCodeException => (409, "ERR-DRB-409", ex.Message),
                DraweeBranchDuplicatePlaceCodeException => (409, "ERR-DRB-409", ex.Message),
                ChallanRuleDuplicateCodeException => (409, "ERR-DRB-409", ex.Message),
                DraweeBankValidationException => (400, "ERR-DRB-400", ex.Message),
                // ---- new Asset Master branch (typed, no message sniffing) ----
                AssetNotFoundException => (404, "ERR-AST-404", ex.Message),
                CodeNotFoundException => (404, "ERR-AST-404", ex.Message),
                DuplicateCodeException => (409, "ERR-AST-409", ex.Message),
                CodeInUseException => (409, "ERR-AST-409", ex.Message),
                AssetValidationException => (400, "ERR-AST-400", ex.Message),

                               // ---- new Document Master branch (typed, no message sniffing) ----
                DocumentSelfAuthorizationException => (409, DocumentSelfAuthorizationException.ErrorCode, ex.Message), // ERR-DOC-001
                DocumentInUseException            => (409, DocumentInUseException.ErrorCode, ex.Message),              // ERR-DOC-002
                DocumentDuplicateCodeException    => (409, DocumentDuplicateCodeException.ErrorCode, ex.Message),      // ERR-DOC-409
                DocumentConflictException         => (409, "ERR-DOC-409", ex.Message),
                DocumentNotFoundException         => (404, "ERR-DOC-404", ex.Message),

                // ---- new IdentityVerification branch (typed, no message sniffing) ----
                IdentityVerificationDocumentSizeException identity => (StatusCodes.Status413PayloadTooLarge, identity.ErrorCode, identity.Message),
                IdentityVerificationDocumentFormatException identity => (StatusCodes.Status415UnsupportedMediaType, identity.ErrorCode, identity.Message),
                IdentityVerificationImmutableException identity => (StatusCodes.Status409Conflict, identity.ErrorCode, identity.Message),
                IdentityVerificationRecordNotFoundException identity => (StatusCodes.Status404NotFound, identity.ErrorCode, identity.Message),
                IdentityVerificationConfigurationException identity => (StatusCodes.Status503ServiceUnavailable, identity.ErrorCode, identity.Message),
                IdentityVerificationProviderUnavailableException identity => (StatusCodes.Status503ServiceUnavailable, identity.ErrorCode, identity.Message),
                IdentityVerificationPersistenceException identity => (StatusCodes.Status500InternalServerError, identity.ErrorCode, identity.Message),
                IdentityVerificationValidationException identity => (StatusCodes.Status400BadRequest, identity.ErrorCode, identity.Message),
                IdentityVerificationAuthorizationException identity => (StatusCodes.Status403Forbidden, identity.ErrorCode, identity.Message),
                IdentityVerificationException identity => (StatusCodes.Status500InternalServerError, identity.ErrorCode, "Identity verification failed."),

                // ---- new Customer Onboarding branch (typed, no message sniffing) ----
                CustomerNotFoundException =>
                    (StatusCodes.Status404NotFound, CustomerErrorCodes.NotFound, ex.Message),
                CustomerChildRecordNotFoundException =>
                    (StatusCodes.Status404NotFound, CustomerErrorCodes.NotFound, ex.Message),
                CustomerCodeConflictException =>
                    (StatusCodes.Status409Conflict, CustomerErrorCodes.Conflict, ex.Message),
                CustomerImmutableFieldException =>
                    (StatusCodes.Status409Conflict, CustomerErrorCodes.Immutable, ex.Message),
                CustomerLookupReferenceNotFoundException =>
                    (StatusCodes.Status400BadRequest, CustomerErrorCodes.LookupReference, ex.Message),
                CustomerNationalityReferenceNotFoundException =>
                    (StatusCodes.Status400BadRequest, CustomerErrorCodes.NationalityReference, ex.Message),
                CustomerGLPostingGroupInvalidException =>
                    (StatusCodes.Status400BadRequest, CustomerErrorCodes.GLReference, ex.Message),
                CustomerDocumentDefinitionUnavailableException =>
                    (StatusCodes.Status400BadRequest, CustomerErrorCodes.DocumentReference, ex.Message),
                CustomerAddressControlValidationException =>
                    (StatusCodes.Status400BadRequest, CustomerErrorCodes.AddressReference, ex.Message),
                CustomerConditionalApplicabilityException =>
                    (StatusCodes.Status400BadRequest, CustomerErrorCodes.Validation, ex.Message),
                CustomerDuplicateReferenceException =>
                    (StatusCodes.Status409Conflict, CustomerErrorCodes.DuplicateReference, ex.Message),
                CustomerDuplicateIdentityException =>
                    (StatusCodes.Status409Conflict, CustomerErrorCodes.Duplicate, ex.Message),
                CustomerDuplicateBankAccountException =>
                    (StatusCodes.Status409Conflict, CustomerErrorCodes.Duplicate, ex.Message),
                CustomerDefaultBankAccountException =>
                    (StatusCodes.Status409Conflict, CustomerErrorCodes.DefaultBank, ex.Message),
                CustomerBoundaryUnavailableException =>
                    (StatusCodes.Status503ServiceUnavailable, CustomerErrorCodes.BoundaryUnavailable, ex.Message),
                Finnova.Models.Domain.Exceptions.AppropriationLogicException a => (a.ErrorCode switch
                {
                    "ERR-APPROP-RULE-NOT-FOUND" => StatusCodes.Status404NotFound,
                    "ERR-APPROP-RULE-403" => StatusCodes.Status403Forbidden,
                    "ERR-APPROP-RULE-AMBIGUOUS" or "ERR-APPROP-RULE-STALE" or "ERR-APPROP-IDEMPOTENCY-CONFLICT" => StatusCodes.Status409Conflict,
                    "ERR-APPROP-RULE-DEPENDENCY" => StatusCodes.Status503ServiceUnavailable,
                    _ => StatusCodes.Status422UnprocessableEntity
                }, a.ErrorCode, a.Message),
                ChallanRuleSetValidationException ruleValidation => (StatusCodes.Status400BadRequest, ruleValidation.Code, ruleValidation.Message),
                ChallanRuleSetNotFoundException ruleNotFound => (StatusCodes.Status404NotFound, ruleNotFound.Code, ruleNotFound.Message),
                ChallanRuleSetConflictException ruleConflict => (StatusCodes.Status409Conflict, ruleConflict.Code, ruleConflict.Message),
                ChallanRuleSetConcurrencyException ruleConcurrency => (StatusCodes.Status412PreconditionFailed, ruleConcurrency.Code, ruleConcurrency.Message),
                ChallanRuleSetConfigurationException ruleConfiguration => (StatusCodes.Status422UnprocessableEntity, ruleConfiguration.Code, ruleConfiguration.Message),
                ChallanRuleSetDependencyException ruleDependency => (StatusCodes.Status503ServiceUnavailable, ruleDependency.Code, ruleDependency.Message),

                ChallanProcessingNotFoundException challanNotFound => (StatusCodes.Status404NotFound, challanNotFound.Code, challanNotFound.Message),
                ChallanProcessingConflictException challanConflict => (StatusCodes.Status409Conflict, challanConflict.Code, challanConflict.Message),
                ChallanProcessingValidationException challanValidation => (StatusCodes.Status400BadRequest, challanValidation.Code, challanValidation.Message),
                ChallanProcessingConfigurationException challanConfiguration => (StatusCodes.Status422UnprocessableEntity, challanConfiguration.Code, challanConfiguration.Message),
                ChallanProcessingDependencyException challanDependency => (StatusCodes.Status503ServiceUnavailable, challanDependency.Code, challanDependency.Message),

                // ---- Debt collection (typed, no message sniffing) ----
                AgingBucketNotConfiguredException => (404, "ERR-AGB-404", ex.Message),
                AgingBucketVersionNotFoundException => (404, "ERR-AGB-404", ex.Message),
                AgingBucketConcurrencyException => (409, "ERR-AGB-409", ex.Message),
                DebtCollectionNotFoundException => (404, "ERR-DCA-404", ex.Message),
                DebtCollectionConflictException => (409, "ERR-DCA-409", ex.Message),
                DebtCollectionValidationException => (400, "ERR-DCA-400", ex.Message),
                DebtCollectorMasterNotFoundException => (404, "ERR-DCM-404", ex.Message),
                DebtCollectorMasterConflictException => (409, "ERR-DCM-409", ex.Message),
                DebtCollectorMasterValidationException => (400, "ERR-DCM-400", ex.Message),
                DueTransferNotFoundException => (404, "ERR-DCT-404", ex.Message),
                DueTransferConflictException => (409, "ERR-DCT-409", ex.Message),
                DueTransferValidationException => (400, "ERR-DCT-400", ex.Message),
                DebtCollectorDiaryNotFoundException => (404, "ERR-DCD-404", ex.Message),
                DebtCollectorDiaryConflictException => (409, "ERR-DCD-409", ex.Message),
                DebtCollectorDiaryValidationException => (400, "ERR-DCD-400", ex.Message),
                DebtCollectorDiaryForbiddenException => (403, "ERR-DCD-403", ex.Message),
                DebtCollectorDiaryNumberingException => (503, "ERR-DCD-503", ex.Message),
                DebtCollectorDiaryStorageException => (503, "ERR-DCD-503", ex.Message),

            CollectionsReportNotFoundException => (404, "ERR-CRP-404", ex.Message),
            CollectionsReportConflictException => (409, "ERR-CRP-409", ex.Message),
            CollectionsReportValidationException => (400, "ERR-CRP-400", ex.Message),

                // ---- shared: validation failures and unhandled fallback (path-scoped code) ----
                FluentValidation.ValidationException v => (StatusCodes.Status400BadRequest, validationCollectionsCode, v.Message),
                _ => (StatusCodes.Status500InternalServerError, fallbackCollectionsCode, "Unexpected error.")

            };

            var problem = new ProblemDetails { Status = status, Title = code, Detail = detail };
            problem.Extensions["code"] = code;
            problem.Extensions["correlationId"] = ctx.TraceIdentifier;
            ctx.Response.StatusCode = status;
            ctx.Response.Headers["X-Correlation-Id"] = ctx.TraceIdentifier;
            await ctx.Response.WriteAsJsonAsync(problem);
        }
    }
}


