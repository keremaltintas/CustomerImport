using System.Net.Http.Headers;
using System.Net.Http.Json;
using CustomerImport.Application.Dtos;
using Microsoft.Data.SqlClient;

namespace CustomerImport.IntegrationTests.Infrastructure;

/// <summary>
/// Bir test için çalışan API örneği. Dispose edildiğinde uygulama durdurulur,
/// test veritabanı ve yüklenen dosyalar silinir.
/// </summary>
public sealed class ApiTestHost(
    CustomerImportApiFactory factory,
    string serverConnectionString,
    string databaseName,
    string uploadRoot) : IAsyncDisposable
{
    public HttpClient CreateAnonymousClient() => factory.CreateClient();

    public async Task<HttpClient> CreateClientAsync(string userName, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(userName, password));
        response.EnsureSuccessStatusCode();

        var login = await response.Content.ReadFromJsonAsync<LoginResultDto>(Json.Options);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }

    public Task<HttpClient> CreateAdminClientAsync() => CreateClientAsync(TestUsers.AdminUserName, TestUsers.AdminPassword);

    public Task<HttpClient> CreateUserClientAsync() => CreateClientAsync(TestUsers.UserUserName, TestUsers.UserPassword);

    public async ValueTask DisposeAsync()
    {
        await factory.DisposeAsync();

        try
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(
                new SqlConnectionStringBuilder(serverConnectionString) { InitialCatalog = "master" }.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"IF DB_ID(N'{databaseName}') IS NOT NULL BEGIN " +
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
            await command.ExecuteNonQueryAsync();
        }
        catch
        {
            // Temizlik hatası testi başarısız saymamalı (konteyner zaten test sonunda silinir).
        }

        try
        {
            if (Directory.Exists(uploadRoot)) Directory.Delete(uploadRoot, recursive: true);
        }
        catch
        {
            // yoksay
        }
    }
}
