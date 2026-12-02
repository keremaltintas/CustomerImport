using System.Net;
using System.Net.Http.Json;
using CustomerImport.Application.Dtos;
using CustomerImport.IntegrationTests.Infrastructure;

namespace CustomerImport.IntegrationTests;

/// <summary>Kimlik doğrulama ve rol bazlı yetkilendirme, gerçek HTTP pipeline'ı üzerinden.</summary>
[Collection(IntegrationTestCollection.Name)]
public sealed class AuthEndpointsTests(SqlServerFixture sql) : IAsyncLifetime
{
    private ApiTestHost _api = null!;

    public Task InitializeAsync()
    {
        _api = sql.StartApi();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Dogru_bilgilerle_giris_token_doner_ve_token_ile_oturum_bilgisi_alinir()
    {
        var client = _api.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(TestUsers.AdminUserName, TestUsers.AdminPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResultDto>(Json.Options);
        Assert.False(string.IsNullOrWhiteSpace(login!.AccessToken));
        Assert.Equal("Bearer", login.TokenType);
        Assert.Equal("Admin", login.Role);

        var authorized = await _api.CreateAdminClientAsync();
        var me = await authorized.GetJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.Equal(TestUsers.AdminUserName, me.UserName);
        Assert.Equal("Admin", me.Role);
    }

    [Theory]
    [InlineData("admin", "YanlisParola1!")]
    [InlineData("olmayan-kullanici", "Admin123!")]
    public async Task Hatali_bilgilerle_giris_401_doner(string userName, string password)
    {
        var client = _api.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(userName, password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/imports")]
    [InlineData("/api/customers")]
    [InlineData("/api/auth/me")]
    public async Task Token_olmadan_korumali_uc_noktalar_401_doner(string url)
    {
        var response = await _api.CreateAnonymousClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task User_rolu_aktarimlari_gorebilir_ama_musteri_verisine_erisemez()
    {
        var client = await _api.CreateUserClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/imports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/customers")).StatusCode);
    }
}
