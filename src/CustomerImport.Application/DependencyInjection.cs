using CustomerImport.Application.Import.Processing;
using CustomerImport.Application.Import.Upload;
using CustomerImport.Application.Import.Validation;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CustomerImport.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ImportOptions>(configuration.GetSection(ImportOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);

        // Validasyon kuralları durumsuz (stateless) olduğundan singleton kaydedilir.
        // Yeni kural eklemek için RecordValidationRule'dan türetip buraya eklemek yeterlidir.
        foreach (var rule in DefaultValidationRules.Create())
            services.AddSingleton(typeof(RecordValidationRule), rule);

        services.AddSingleton<ICustomerRecordValidator, CustomerRecordValidator>();
        services.AddSingleton<UploadedFileValidator>();

        services.AddScoped<IImportProcessor, ImportProcessor>();
        services.AddScoped<IImportJobRecovery, ImportJobRecovery>();
        services.AddScoped<IImportJobService, ImportJobService>();
        services.AddScoped<ICustomerQueryService, CustomerQueryService>();
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }
}
