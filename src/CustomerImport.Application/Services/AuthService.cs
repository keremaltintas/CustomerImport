using CustomerImport.Application.Abstractions.Security;
using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Application.Services;

public interface IAuthService
{
    LoginResultDto Login(LoginRequest request);
}

public sealed class AuthService(
    IUserStore users,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentials = "Kullanıcı adı veya parola hatalı.";

    public LoginResultDto Login(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrEmpty(request.Password))
            throw new UnauthorizedException("Kullanıcı adı ve parola zorunludur.");

        var user = users.FindByUserName(request.UserName.Trim());

        // Kullanıcı bulunamasa bile parola doğrulaması yapılır; böylece yanıt süresinden
        // kullanıcı adının var olup olmadığı anlaşılamaz.
        var passwordValid = passwordHasher.Verify(request.Password, user?.PasswordHash ?? string.Empty);

        if (user is null || !passwordValid)
        {
            logger.LogWarning("Başarısız giriş denemesi: {UserName}", request.UserName);
            throw new UnauthorizedException(InvalidCredentials);
        }

        var token = tokenService.CreateToken(user);
        logger.LogInformation("Kullanıcı giriş yaptı: {UserName}", user.UserName);

        return new LoginResultDto(token.Token, "Bearer", token.ExpiresAt, user.UserName, user.DisplayName, user.Role);
    }
}
