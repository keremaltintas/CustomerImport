using CustomerImport.Application.Abstractions.Csv;
using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Abstractions.Queue;
using CustomerImport.Application.Abstractions.Reporting;
using CustomerImport.Application.Abstractions.Security;
using CustomerImport.Application.Abstractions.Storage;
using CustomerImport.Infrastructure.BackgroundJobs;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.Infrastructure.Persistence;
using CustomerImport.Infrastructure.Persistence.Repositories;
using CustomerImport.Infrastructure.Queue;
using CustomerImport.Infrastructure.Reporting;
using CustomerImport.Infrastructure.Security;
using CustomerImport.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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

        // Kimlik doğrulama (JWT)
        services.AddJwtAuthentication(configuration);

        return services;
    }

    private static void AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // Ayarlar açılışta doğrulanır; eksik/hatalı ayarla uygulama başlamaz.
        services.AddOptions<SecurityOptions>()
            .Bind(configuration.GetSection(SecurityOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SecurityOptions>, SecurityOptionsValidator>();

        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IUserStore, ConfigurationUserStore>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        // Doğrulama parametreleri, doğrulanmış SecurityOptions'tan çalışma anında okunur.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<SecurityOptions>>((options, security) =>
            {
                options.MapInboundClaims = false; // "role", "name" taleplerini olduğu gibi kullan
                options.TokenValidationParameters = JwtTokenService.CreateValidationParameters(security.Value.Jwt);
            });

        services.AddAuthorization();
    }
}
