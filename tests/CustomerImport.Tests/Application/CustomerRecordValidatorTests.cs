using CustomerImport.Application.Import.Validation;
using CustomerImport.Application.Import.Validation.Rules;
using CustomerImport.Tests.TestHelpers;

namespace CustomerImport.Tests.Application;

public sealed class CustomerRecordValidatorTests
{
    private readonly CustomerRecordValidator _validator = new(DefaultValidationRules.Create(), FixedTimeProvider.Default);

    [Fact]
    public void Gecerli_kayit_normalize_edilerek_kabul_edilir()
    {
        var result = _validator.Validate(TestData.Record(email: "Ayse.Yilmaz@Example.COM"));

        Assert.True(result.IsValid, string.Join(", ", result.Errors));
        Assert.Equal("ayse.yilmaz@example.com", result.Customer!.Email);
        Assert.Equal("+905321234567", result.Customer.Phone);
        Assert.Equal(new DateOnly(1990, 5, 15), result.Customer.BirthDate);
    }

    [Fact]
    public void Telefon_bos_olabilir()
    {
        var result = _validator.Validate(TestData.Record(phone: ""));
        Assert.True(result.IsValid);
        Assert.Null(result.Customer!.Phone);
    }

    [Fact]
    public void Zorunlu_alanlar_eksikse_hepsi_raporlanir_ve_tekrar_hata_uretilmez()
    {
        var result = _validator.Validate(TestData.Record(customerId: "", firstName: "", nationalId: "", email: ""));

        Assert.False(result.IsValid);
        Assert.Equal(4, result.Errors.Count);
        Assert.All(result.Errors, e => Assert.Contains("zorunludur", e));
    }

    [Theory]
    [InlineData("ayse")]
    [InlineData("ayse@")]
    [InlineData("ayse@example")]
    [InlineData("ay se@example.com")]
    [InlineData("ayse..yilmaz@example.com")]
    [InlineData("ayse@example.c")]
    public void Gecersiz_eposta_reddedilir(string email)
    {
        var result = _validator.Validate(TestData.Record(email: email));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("E-posta"));
    }

    [Fact]
    public void Gecersiz_tc_kimlik_reddedilir()
    {
        var result = _validator.Validate(TestData.Record(nationalId: "12345678901"));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("T.C. kimlik"));
    }

    [Theory]
    [InlineData("2027-01-01", "Doğum tarihi gelecekte")]
    [InlineData("1800-01-01", "120 yıldan")]
    [InlineData("31.02.1990", "geçersiz formatta")]
    public void Gecersiz_dogum_tarihi_reddedilir(string birthDate, string expectedMessagePart)
    {
        var result = _validator.Validate(TestData.Record(birthDate: birthDate));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains(expectedMessagePart));
    }

    [Fact]
    public void Kayit_tarihi_dogum_tarihinden_once_olamaz()
    {
        var result = _validator.Validate(TestData.Record(birthDate: "2000-01-01", createdDate: "1999-12-31"));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("doğum tarihinden önce"));
    }

    [Fact]
    public void Birden_fazla_hata_tek_seferde_raporlanir()
    {
        var result = _validator.Validate(TestData.Record(nationalId: "123", email: "hatali", phone: "12"));
        Assert.Equal(3, result.Errors.Count);
    }

    [Theory]
    [InlineData("5321234567", "+905321234567")]
    [InlineData("05321234567", "+905321234567")]
    [InlineData("905321234567", "+905321234567")]
    [InlineData("+90 (532) 123-45-67", "+905321234567")]
    [InlineData("0212 123 45 67", "+902121234567")]
    public void Telefon_numaralari_normalize_edilir(string input, string expected)
    {
        Assert.True(PhoneRule.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("0612 123 45 67")]
    [InlineData("0532-ABC-4567")]
    public void Gecersiz_telefon_reddedilir(string input)
        => Assert.False(PhoneRule.TryNormalize(input, out _));
}
