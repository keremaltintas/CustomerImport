using CustomerImport.Domain.Rules;
using CustomerImport.Tests.TestHelpers;

namespace CustomerImport.Tests.Domain;

public sealed class TurkishNationalIdTests
{
    [Theory]
    [InlineData("10000000146")]
    [InlineData("11111111110")]
    public void Gecerli_numaralar_kabul_edilir(string value)
        => Assert.Equal(NationalIdCheckResult.Valid, TurkishNationalId.Check(value));

    [Theory]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(123456)]
    [InlineData(987654321)]
    public void Uretilen_numaralar_algoritmaya_uygundur(int seed)
        => Assert.True(TurkishNationalId.IsValid(TestData.NationalId(seed)));

    [Theory]
    [InlineData("", NationalIdCheckResult.Empty)]
    [InlineData("   ", NationalIdCheckResult.Empty)]
    [InlineData("1234567890", NationalIdCheckResult.InvalidLength)]
    [InlineData("123456789012", NationalIdCheckResult.InvalidLength)]
    [InlineData("1234567890A", NationalIdCheckResult.NotNumeric)]
    [InlineData("01234567890", NationalIdCheckResult.StartsWithZero)]
    [InlineData("10000000147", NationalIdCheckResult.InvalidChecksum)]
    [InlineData("12345678901", NationalIdCheckResult.InvalidChecksum)]
    public void Gecersiz_numaralar_reddedilir(string value, NationalIdCheckResult expected)
        => Assert.Equal(expected, TurkishNationalId.Check(value));
}
