using Finnova.Repository.Interfaces;
using Finnova.Service.Applications;
using Finnova.Service.Applications.Financial;
using Finnova.Service.Applications.Ports;
using Finnova.Service.Applications.References;
using Finnova.Service.AppropriationLogic.Ports;
using Finnova.Service.Assets.CodeGeneration;
using Finnova.Service.Auth;
using Finnova.Service.Authorization;
using Finnova.Service.Behaviors;
using Finnova.Service.Customers;
using Finnova.Service.DemandProcessing.Adapters;
using Finnova.Service.DemandProcessing.Billing;
using Finnova.Service.DemandProcessing.Configuration;
using Finnova.Service.DemandProcessing.PdfExport;
using Finnova.Service.DemandProcessing.Ports;
using Finnova.Service.DemandProcessing.Processing;
using Finnova.Service.Document.Ports;
using Finnova.Service.GL.Ports;
using Finnova.Service.IdentityVerification;
using Finnova.Service.UserManagement.Abstractions;
using Finnova.Service.ReceiptAuthorization.Ports;
using Finnova.Service.ReceiptAppropriation.Ports;
using Finnova.Service.ChallanProcessing.Adapters;
using Finnova.Service.ChallanProcessing;
using Finnova.Service.ChallanProcessing.Ports;
using Finnova.Service.ChallanRuleSet.Adapters;
using Finnova.Service.ChallanRuleSet.Ports;
using Finnova.Service.ChallanRuleSet;
using Finnova.Repository.Repositories;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using MediatR;
using Finnova.Models.Contracts.ChallanRuleSets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization;
namespace Finnova.Service;

/// <summary>Optional service-layer feature areas. A host enables only the areas it serves.</summary>
[Flags]
public enum FinnovaServiceModules
{
    None = 0,

    /// <summary>Application Processing handlers and their ports (hosted by Finnova.AccountsService).</summary>
    ApplicationProcessing = 1,

    /// <summary>Identity Verification handlers, providers and document storage (hosted by Finnova.SystemAdminService).</summary>
    IdentityVerification = 2
}

/// <summary>
/// Service-layer composition entry point, the counterpart of
/// <c>Finnova.Repository.DependencyInjection.AddFinnovaRepository</c>. Hosts call both.
/// </summary>
public static class DependencyInjection
{
    private const string ApplicationsNamespace = "Finnova.Service.Applications";
    private const string IdentityVerificationNamespace = "Finnova.Service.IdentityVerification";
    private const string AppropriationLogicNamespace = "Finnova.Service.AppropriationLogic";

    /// <summary>
    /// Registers the core service layer (MediatR handlers, validators, validation pipeline, auth token
    /// service, shared ports) plus the optional <paramref name="modules"/>. MediatR only scans the
    /// handler namespaces of enabled modules, so a host never registers a handler whose
    /// dependencies it does not provide.
    /// </summary>
    public static IServiceCollection AddFinnovaServices(
        this IServiceCollection services,
        IConfiguration configuration,
        FinnovaServiceModules modules = FinnovaServiceModules.None)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var serviceAssembly = typeof(DependencyInjection).Assembly;
        var includeApplications = modules.HasFlag(FinnovaServiceModules.ApplicationProcessing);
        var includeIdentity = modules.HasFlag(FinnovaServiceModules.IdentityVerification);

        // MediatR handlers (module namespaces are skipped unless enabled).
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(serviceAssembly);
            cfg.TypeEvaluator = t =>
                (includeApplications || !InNamespace(t, ApplicationsNamespace)) &&
                (includeIdentity || !InNamespace(t, IdentityVerificationNamespace)) &&
                !InNamespace(t, AppropriationLogicNamespace);
        });

        // FluentValidation + the pipeline that runs it before each handler.
        services.AddValidatorsFromAssembly(serviceAssembly);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        // Auth token service (LoginCommandHandler depends on ITokenService).
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IPasswordPolicy, DefaultPasswordPolicy>();
        services.AddScoped<IAssetCodeGenerator, AssetCodeGenerator>();

        // ---- Debt collection (FINNOVA-29) ----
        services.AddScoped<Finnova.Service.DebtCollection.AllocationRuleGuard>();
        services.AddScoped<Finnova.Service.CollectorMaster.CollectorChecks>();
        services.AddScoped<Finnova.Repository.Interfaces.ILocationRegionPort>(sp =>
            new Finnova.Repository.Repositories.LocationRegionPort(
                sp.GetRequiredService<Finnova.Repository.Context.FinnovaDbContext>(),
                sp.GetService<Microsoft.Extensions.Options.IOptions<Finnova.Service.DebtCollection.DebtCollectionOptions>>()?.Value.RegionLevel ?? 1));

        // ---- Collections reports (FINNOVA-73) ----
        services.Configure<Finnova.Service.CollectionsReports.CollectionsReportOptions>(
            configuration.GetSection(Finnova.Service.CollectionsReports.CollectionsReportOptions.SectionName));
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.OdReportData>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.OdStatusReport>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.OdSummaryReport>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.DaysPastDueReport>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.ChequeReturnDailyReport>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.ChequeReturnDcWiseReport>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportDefinition, Finnova.Service.CollectionsReports.Reports.NpaMovementReport>();
        services.AddScoped<Finnova.Service.CollectionsReports.Reports.IReportGenerator, Finnova.Service.CollectionsReports.Reports.ReportGenerator>();
        services.AddSingleton<Finnova.Service.CollectionsReports.Export.IReportExporter, Finnova.Service.CollectionsReports.Export.CsvReportExporter>();
        services.AddSingleton<Finnova.Service.CollectionsReports.Export.IReportExporter, Finnova.Service.CollectionsReports.Export.XlsxReportExporter>();
        services.AddSingleton<Finnova.Service.CollectionsReports.Export.IReportExporter, Finnova.Service.CollectionsReports.Export.PdfReportExporter>();
        services.AddScoped<Finnova.Service.CollectionsReports.Export.IReportExportService, Finnova.Service.CollectionsReports.Export.ReportExportService>();
        services.AddScoped<Finnova.Service.CollectionsReports.Snapshots.OdSnapshotBuilder>();
        services.AddScoped<Finnova.Service.CollectionsReports.Schedules.ReportScheduleRunner>();
        // Deferred sources (Assumption A15; e-mail delivery is a separate story): replace these three registrations when a real source exists.
        services.AddScoped<Finnova.Service.CollectionsReports.Ports.IProvisionAmountSource, Finnova.Service.CollectionsReports.Ports.NullProvisionAmountSource>();
        services.AddScoped<Finnova.Service.CollectionsReports.Ports.IReportMailer, Finnova.Service.CollectionsReports.Ports.NotConfiguredReportMailer>();

        // Debt collector diary images (FINNOVA-70): bytes go through IBlobStorageService, which a host registers with AddBlobStorage.
        // It is resolved on first use, so hosts without blob settings still start.
        services.Configure<Finnova.Service.CollectorDiary.Images.DiaryImageOptions>(
            configuration.GetSection(Finnova.Service.CollectorDiary.Images.DiaryImageOptions.SectionName));
        services.AddScoped<Finnova.Service.CollectorDiary.Images.IDiaryImageStore, Finnova.Service.CollectorDiary.Images.BlobDiaryImageStore>();

        // Feature graphs shared by every host that scans their handlers.
        services.AddCustomerServices();
        services.AddGLPorts();
        services.AddScoped<ILookupValidationPort, LookupValidationAdapter>();
        services.AddScoped<IDocumentUsageChecker, StubDocumentUsageChecker>();

        if (includeApplications) services.AddApplicationProcessingServices();
        if (includeIdentity) services.AddIdentityVerificationServices(configuration);
        services.Configure<DemandProcessingOptions>(configuration.GetSection(DemandProcessingOptions.SectionName));
        services.AddScoped<IAuthorizationScopeResolver, AuthorizationScopeResolver>();
        services.AddHttpContextAccessor();
        services.AddScoped<IProgramAccessService, ProgramAccessService>();
        services.AddScoped<IAuthorizationHandler, ProgramAccessHandler>();
        services.AddScoped<IFinalizedSchedulePort, ConfiguredScheduleAdapter>();
        services.AddScoped<IAccountSourcePort, DependencyAccountSourcePort>();
        services.AddScoped<IAllocationEventPort, DependencyAllocationEventPort>();
        services.AddScoped<IDemandLeaseStore, DemandLeaseStore>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IAllocationPolicy, AllocationPolicy>();
        services.AddScoped<IChargePolicyAdapter, DefaultChargePolicyAdapter>();
        services.AddScoped<IReceiptWorkflowRulePort, UnconfiguredReceiptWorkflowRulePort>();
        services.AddScoped<IReceiptAccountBranchPort, UnconfiguredReceiptAccountBranchPort>();
        services.AddScoped<IInterBranchConfigurationPort, UnconfiguredInterBranchConfigurationPort>();
        services.AddScoped<IApprovedJveSubmissionPort, UnconfiguredApprovedJveSubmissionPort>();
        services.AddScoped<IReceiptPostingReconciliationPort, UnconfiguredReceiptPostingReconciliationPort>();
        services.AddScoped<IReceiptAuthorizationRepository, ReceiptAuthorizationRepository>();
        services.AddScoped<IReceiptAuthorizationRequestRepository, ReceiptAuthorizationRequestRepository>();
        services.AddScoped<IReceiptAuthorizationAuditRepository, ReceiptAuthorizationAuditRepository>();
        services.AddScoped<IReceiptPostingReconciliationRepository, ReceiptPostingReconciliationRepository>();
        services.AddScoped<IReceiptScopePort, UnconfiguredReceiptScopePort>();
        services.AddScoped<IJournalPort, ConfiguredJournalPort>();
        services.AddScoped<IDemandProcessor, DemandProcessor>();
        services.AddSingleton<DemandWorkQueue>();
        services.AddSingleton<IDemandWorkQueue>(sp => sp.GetRequiredService<DemandWorkQueue>());
        services.AddScoped<IDemandPdfExportService, DemandPdfExportService>();
        services.AddSingleton<IPdfRenderer, Finnova.Service.DemandProcessing.PdfExport.QuestPdfRenderer>();
        services.AddScoped<IPreviousDemandPort, NullPreviousDemandPort>();
        services.AddScoped<Repository.Interfaces.IAppropriationLogicRepository, Finnova.Repository.Repositories.AppropriationLogicRepository>();
        services.AddReceiptAppropriationAdapters();
        services.AddScoped<IJournalPort, ConfiguredJournalPort>();
        services.AddScoped<IDemandProcessor, DemandProcessor>();
        services.AddScoped<ILineOfBusinessReference, Finnova.Service.ChallanRuleSet.Adapters.LineOfBusinessReferenceAdapter>();
        services.AddScoped<ILocationReference, Finnova.Service.ChallanRuleSet.Adapters.LocationReferenceAdapter>();
        services.AddScoped<IDraweeBankReference, Finnova.Service.ChallanRuleSet.Adapters.DraweeBankReferenceAdapter>();
        services.AddScoped<IDepositBankAccountReference, Finnova.Service.ChallanRuleSet.Adapters.DepositBankAccountReferenceAdapter>();
        services.AddScoped<IChallanRuleSetLookupService, ChallanRuleSetLookupService>();
        services.AddScoped<IChallanRoutingResolver, ChallanRoutingResolverService>();
        services.AddScoped<IReceiptChallanRoutingAdapter, ReceiptChallanRoutingAdapter>();
        services.AddScoped<IReceiptPostingStateReader, ReceiptPostingStateReader>();
        services.AddScoped<ChallanProcessingService>();
        services.AddScoped<IReceiptEligibilityReader, ReceiptEligibilityReader>();
        services.AddScoped<IChallanLookupReader, ChallanLookupReader>();
        services.AddScoped<IReceiptLockBoundary, ReceiptLockBoundary>();
        services.AddScoped<IChallanNumberSource, ChallanNumberSource>();
        services.AddScoped<ICompanyContext, CompanyContextAdapter>();
        services.AddScoped<IJveStatusReader, JveStatusReader>();
        services.AddScoped<IJveChallanSubmissionAdapter, JveChallanSubmissionAdapter>();
        services.AddScoped<Finnova.Service.JVPosting.JvPostingSubmissionService>();
        services.AddScoped<IPayInSlipRenderer, PayInSlipRenderer>();
        return services;
    }

    /// <summary>Application Processing ports and calculators. Called by <see cref="AddFinnovaServices"/> when enabled.</summary>
    public static IServiceCollection AddApplicationProcessingServices(this IServiceCollection services)
    {
        services.AddScoped<AmortizationCalculator>();
        services.AddScoped<IApplicationReferenceValidator, ApplicationReferenceValidator>();
        services.AddSingleton<IApplicationNumberGenerator, ApplicationNumberGenerator>();
        return services;
    }

    private static bool InNamespace(Type type, string ns)
        => type.Namespace is { } typeNamespace &&
           (typeNamespace == ns || typeNamespace.StartsWith(ns + ".", StringComparison.Ordinal));
}
