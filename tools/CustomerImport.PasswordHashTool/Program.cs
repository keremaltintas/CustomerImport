using CustomerImport.Infrastructure.Security;

// Kullanım:
//   dotnet run --project tools/CustomerImport.PasswordHashTool -- "YeniParola123!"
// Çıktıyı appsettings.json → Security:Users[].PasswordHash alanına yapıştırın.

string password;
if (args.Length > 0)
{
    password = args[0];
}
else
{
    Console.Write("Parola: ");
    password = Console.ReadLine() ?? string.Empty;
}

if (password.Length < 8)
{
    Console.Error.WriteLine("Parola en az 8 karakter olmalıdır.");
    return 1;
}

Console.WriteLine(new Pbkdf2PasswordHasher().Hash(password));
return 0;
