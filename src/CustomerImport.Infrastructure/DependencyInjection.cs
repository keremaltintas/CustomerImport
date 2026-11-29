using CustomerImport.Application.Abstractions.Csv;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Abstractions.Queue;
using CustomerImport.Application.Abstractions.Reporting;
using CustomerImport.Application.Abstractions.Storage;
using CustomerImport.Infrastructure.BackgroundJobs;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.Infrastructure.Persistence;
using CustomerImport.Infrastructure.Persistence.Repositories;
using CustomerImport.Infrastructure.Queue;
using CustomerImport.Infrastructure.Reporting;
using CustomerImport.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerImport.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("'ConnectionStrings:DefaultConnection' ayarı bulunamadı.");

        services.AddDbContext<AppDbContext>(options =>
            options
                .UseSqlServer(connectionString, sql =>
                {
                    sql.CommandTimeout(300);
                    sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                })
                // Model ile migration arasında fark varsa uygulamayı durdurmak yerine uyarı logla.
                .ConfigureWarnings(w => w.Log(RelationalEventId.PendingModelChangesWarning)));

        // Persistence
        services.AddScoped<SqlBulkWriter>();
        services.AddScoped<IImportJobRepository, ImportJobRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IImportErrorRepository, ImportErrorRepository>();

        // Dosya, CSV ve raporlama
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<ICsvReader, StreamingCsvReader>();
        services.AddScoped<IErrorReportWriter, CsvErrorReportWriter>();

        // Kuyruk ve arka plan işleyici
        services.AddSingleton<IImportQueue, ChannelImportQueue>();
        services.AddHostedService<ImportWorker>();

        return services;
    }
}
