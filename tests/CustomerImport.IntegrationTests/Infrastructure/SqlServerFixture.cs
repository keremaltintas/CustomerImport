using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace CustomerImport.IntegrationTests.Infrastructure;

/// <summary>
/// Tüm integration testleri için tek bir SQL Server örneği sağlar.
/// <list type="bullet">
/// <item>Varsayılan: Testcontainers ile Docker'da SQL Server 2022 konteyneri başlatılır (testler bitince silinir).</item>
/// <item><c>CUSTOMERIMPORT_TEST_SQL</c> ortam değişkeni tanımlıysa Docker kullanılmaz, o sunucuya bağlanılır
/// (ör. <c>Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True</c>).</item>
/// </list>
/// Her test kendi boş veritabanını oluşturur (<see cref="StartApi"/>), bu yüzden testler birbirini etkilemez.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string ConnectionStringVariable = "CUSTOMERIMPORT_TEST_SQL";
    private const string SqlServerImage = "mcr.microsoft.com/mssql/server:2022-latest";

    private MsSqlContainer? _container;
    private string _serverConnectionString = string.Empty;

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (!string.IsNullOrWhiteSpace(external))
        {
            _serverConnectionString = external;
            return;
        }

        _container = new MsSqlBuilder().WithImage(SqlServerImage).Build();
        try
        {
            await _container.StartAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Integration testleri için SQL Server konteyneri başlatılamadı. Docker Desktop'ın çalıştığından emin olun " +
                $"veya '{ConnectionStringVariable}' ortam değişkeniyle mevcut bir SQL Server bağlantı cümlesi verin.", ex);
        }

        _serverConnectionString = _container.GetConnectionString();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }

    /// <summary>
    /// Benzersiz adlı yeni bir veritabanı ve geçici yükleme klasörüyle API'yi başlatır.
    /// Veritabanı, uygulama açılışında migration'larla oluşturulur (gerçek akışla aynı).
    /// </summary>
    public ApiTestHost StartApi()
    {
        var databaseName = $"CustomerImport_IT_{Guid.NewGuid():N}";
        var connectionString = new SqlConnectionStringBuilder(_serverConnectionString)
        {
            InitialCatalog = databaseName,
            TrustServerCertificate = true
        }.ConnectionString;

        var uploadRoot = Path.Combine(Path.GetTempPath(), "customerimport-it", databaseName);
        var factory = new CustomerImportApiFactory(connectionString, uploadRoot);
        _ = factory.Server; // sunucu başlar, migration'lar burada uygulanır

        return new ApiTestHost(factory, _serverConnectionString, databaseName, uploadRoot);
    }
}

/// <summary>Tüm integration test sınıfları aynı SQL Server'ı paylaşır ve sırayla çalışır.</summary>
[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "Integration";
}
