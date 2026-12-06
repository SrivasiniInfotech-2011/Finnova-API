using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Repository.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
namespace Finnova.Repository;

public static class DependencyInjection
{
    /// <summary>
    /// Registers FinnovaDbContext and all repositories with the DI container.
    /// </summary>
    public static IServiceCollection AddFinnovaRepository(this IServiceCollection services, string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Connection string 'FinnovaConnection' is missing or empty.");

        services.AddDbContext<FinnovaDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<ILookupRepository, LookupRepository>();
        services.AddScoped<INationalityRepository, NationalityRepository>();
        services.AddScoped<INationalityAuditRepository, NationalityAuditRepository>();
        services.AddScoped<IOrganizationNodeRepository, OrganizationNodeRepository>();
        services.AddScoped<IOrganizationNodeAuditRepository, OrganizationNodeAuditRepository>();
        services.AddScoped<INumberingSchemeRepository, NumberingSchemeRepository>();
        services.AddScoped<INumberingSchemeAuditRepository, NumberingSchemeAuditRepository>();
        services.AddScoped<ICourtRepository, CourtRepository>();
        services.AddScoped<ICourtAuditRepository, CourtAuditRepository>();
        services.AddScoped<IEntityRepository, EntityRepository>();
        services.AddScoped<IEntityAuditRepository, EntityAuditRepository>();
        services.AddScoped<IDraweeBankRepository, DraweeBankRepository>();
        services.AddScoped<IDraweeBankAuditRepository, DraweeBankAuditRepository>();
        services.AddScoped<IUserManagementRepository, UserManagementRepository>();
        services.AddScoped<IClassCodeRepository, ClassCodeRepository>();
        services.AddScoped<IMakeCodeRepository, MakeCodeRepository>();
        services.AddScoped<ITypeCodeRepository, TypeCodeRepository>();
        services.AddScoped<IModelCodeRepository, ModelCodeRepository>();
        services.AddScoped<IAssetRepository, AssetRepository>();
        services.AddScoped<IGLAccountRepository, GLAccountRepository>();
        services.AddScoped<IGLSystemAccountMappingRepository, GLSystemAccountMappingRepository>();
        services.AddScoped<ICompanyPostingStateRepository, CompanyPostingStateRepository>();
        services.AddScoped<IGLAuditRepository, GLAuditRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IDocumentAuditRepository, DocumentAuditRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<ICustomerAuditRepository, CustomerAuditRepository>();
        services.AddScoped<ICustomerReadRepository, CustomerReadRepository>();
        services.AddScoped<ICustomerUnitOfWork, CustomerUnitOfWork>();
        services.AddScoped<IIdentityVerificationRepository, IdentityVerificationRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<IApplicationScheduleRepository, ApplicationScheduleRepository>();
        services.AddScoped<IApplicationStatusAuditRepository, ApplicationStatusAuditRepository>();
        services.AddScoped<IApplicationUnitOfWork, ApplicationUnitOfWork>();
        services.AddScoped<ILineOfBusinessReferencePort, LineOfBusinessReferenceAdapter>();
        services.AddScoped<ICustomerReferencePort, CustomerReferenceAdapter>();
        services.AddScoped<IBranchReferencePort, BranchReferenceAdapter>();
        services.AddScoped<ILookupReferencePort, LookupReferenceAdapter>();
        services.AddScoped<ILoanAccountRepository, LoanAccountRepository>();
        services.AddScoped<IAccountCreationRequestRepository, AccountCreationRequestRepository>();
        services.AddScoped<IAccountKycJobRepository, AccountKycJobRepository>();
        services.AddScoped<IAccountKycHistoryRepository, AccountKycHistoryRepository>();
        services.AddScoped<IAccountKycResolutionRepository, AccountKycResolutionRepository>();
        services.AddScoped<IAccountAuditRepository, AccountAuditRepository>();
        services.AddScoped<IAppRoleRepository, AppRoleRepository>();
        services.AddScoped<INumberingReferenceRepository, NumberingReferenceRepository>();
        services.AddScoped<IDemandRepository, DemandRepository>();
        services.AddScoped<IAppropriationLogicRepository, AppropriationLogicRepository>();
        services.AddScoped<IReceiptAppropriationRepository, ReceiptAppropriationRepository>();
        services.AddScoped<IDemandRepository, DemandRepository>();
        services.AddScoped<IReceiptRepository, ReceiptRepository>();
        services.AddScoped<IReceiptAuditRepository, ReceiptAuditRepository>();
        services.AddScoped<IReceiptReferenceRepository, ReceiptReferenceRepository>();
        services.AddScoped<IChallanRuleSetRepository, ChallanRuleSetRepository>();
        services.AddScoped<IChallanRuleSetAuditRepository, ChallanRuleSetAuditRepository>();
        services.AddScoped<IChallanRuleSetIdempotencyRepository, ChallanRuleSetIdempotencyRepository>();
        services.AddScoped<IChallanProcessingRepository, ChallanProcessingRepository>();
        services.AddScoped<IChallanGenerationUnitOfWork, ChallanGenerationUnitOfWork>();
        services.AddScoped<IChallanAuditWriter, ChallanAuditRepository>();
        services.AddScoped<IChallanProcessingRepository, ChallanProcessingRepository>();
        // ---- Debt collection (FINNOVA-29) ----
        services.AddScoped<IAgingBucketRepository, AgingBucketRepository>();
        services.AddScoped<IDebtCollectorMasterRepository, DebtCollectorMasterRepository>();
        services.AddScoped<IDebtCollectionRepository, DebtCollectionRepository>();
        services.AddScoped<IOverdueAccountSource, OverdueAccountSource>();
        services.AddScoped<IDebtCollectorTransferRepository, DebtCollectorTransferRepository>();
        services.AddScoped<IDebtCollectorDiaryRepository, DebtCollectorDiaryRepository>();
        // ---- Collections reports (FINNOVA-73) ----
        services.AddScoped<ICollectionsReportRepository, CollectionsReportRepository>();
        services.AddScoped<IReportScheduleRepository, ReportScheduleRepository>();
        return services;
    }
}
