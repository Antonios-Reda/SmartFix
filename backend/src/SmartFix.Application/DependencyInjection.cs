using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SmartFix.Application.Services;

namespace SmartFix.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddMemoryCache();

        services.AddScoped<PlatformSettingsService>();
        services.AddScoped<IPlatformSettingsProvider>(sp => sp.GetRequiredService<PlatformSettingsService>());
        services.AddScoped<PricingService>();
        services.AddScoped<AuthService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<ServiceRequestService>();
        services.AddScoped<AiAnalysisService>();
        services.AddScoped<TechnicianSuggestionService>();
        services.AddScoped<FavoriteService>();
        services.AddScoped<BookingService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<PayoutService>();
        services.AddScoped<TechnicianPayoutDetailsService>();
        services.AddScoped<CommissionSettlementService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<ComplaintService>();
        services.AddScoped<MessageService>();
        services.AddScoped<TrackingService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<TechnicianService>();
        services.AddScoped<AdminService>();
        services.AddScoped<CommunityService>();
        services.AddScoped<ChatService>();
        services.AddScoped<FileAccessService>();
        services.AddScoped<IdempotencyService>();
        return services;
    }
}
