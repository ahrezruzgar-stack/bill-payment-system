using WebApplication1.Services;

namespace WebApplication1.Tests;

public class CardValidatorTests(LocalizedServices services) : IClassFixture<LocalizedServices>
{
    private readonly CardValidator validator = services.Turkish<CardValidator>();
    private const string Visa = "4111111111111111";
    private const string Mastercard = "5555555555554444";
    private const string Amex = "378282246310005";

    [Theory]
    [InlineData("4111111111119")]
    [InlineData("41111111111114")]
    [InlineData(Visa)]
    public void ValidLuhnNumberIsAccepted(string number)
    {
        Assert.True(validator.IsValid(number));
    }

    [Fact]
    public void ChangingTheCheckDigitInvalidatesTheCard()
    {
        Assert.False(validator.IsValid("4111111111111112"));
    }

    // The controller removes separators before calling the digits-only validator.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("000000000000")]
    [InlineData("411111111117")]
    [InlineData("4111")]
    [InlineData("4111abcd11111111")]
    [InlineData("00000000000000000000")]
    [InlineData("411111111111111X")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("4111-1111-1111-1111")]
    public void InvalidOrUnnormalizedCardNumbersAreRejected(string? number)
    {
        Assert.False(validator.IsValid(number!));
    }

    [Theory]
    [InlineData("11/26", ExpiryOutcome.Expired)]
    [InlineData("12/25", ExpiryOutcome.Expired)]
    [InlineData("12/26", ExpiryOutcome.Valid)]
    [InlineData("01/27", ExpiryOutcome.Valid)]
    [InlineData("00/27", ExpiryOutcome.Malformed)]
    [InlineData("13/27", ExpiryOutcome.Malformed)]
    [InlineData("1/27", ExpiryOutcome.Malformed)]
    [InlineData("12/2027", ExpiryOutcome.Malformed)]
    [InlineData("12-27", ExpiryOutcome.Malformed)]
    [InlineData("12/2a", ExpiryOutcome.Malformed)]
    [InlineData("12/27 ", ExpiryOutcome.Malformed)]
    [InlineData("", ExpiryOutcome.Missing)]
    [InlineData(null, ExpiryOutcome.Missing)]
    public void ExpiryUsesStrictMonthYearFormatAndTheSuppliedDate(string? expiry, ExpiryOutcome expected)
    {
        var today = new DateTime(2026, 12, 15);

        Assert.Equal(expected, CardValidator.CheckExpiry(expiry, today));
    }

    [Fact]
    public void DecemberCardExpiresAtTheStartOfJanuary()
    {
        var january = new DateTime(2027, 1, 1);

        Assert.Equal(ExpiryOutcome.Valid, CardValidator.CheckExpiry("12/26", january.AddTicks(-1)));
        Assert.Equal(ExpiryOutcome.Expired, CardValidator.CheckExpiry("12/26", january));
        Assert.Equal(ExpiryOutcome.Valid, CardValidator.CheckExpiry("01/27", january));
    }

    [Theory]
    [InlineData(Visa, "001")]
    [InlineData(Mastercard, "123")]
    [InlineData(Amex, "0012")]
    [InlineData("340000000000009", "1234")]
    public void ValidCardSpecificCvvIsAccepted(string card, string cvv)
    {
        Assert.Null(validator.Validate(card, "12/99", cvv));
    }

    [Theory]
    [InlineData(Visa, null, 3)]
    [InlineData(Visa, "", 3)]
    [InlineData(Visa, "12", 3)]
    [InlineData(Visa, "1234", 3)]
    [InlineData(Visa, "1a3", 3)]
    [InlineData(Visa, "1 3", 3)]
    [InlineData(Visa, "１２３", 3)]
    [InlineData(Mastercard, "1234", 3)]
    [InlineData(Amex, "123", 4)]
    [InlineData(Amex, "12345", 4)]
    [InlineData(Amex, "123!", 4)]
    public void InvalidCvvReturnsCardSpecificError(string card, string? cvv, int length)
    {
        var error = validator.Validate(card, "12/99", cvv);

        Assert.Equal($"CVV {length} rakamdan oluşmalıdır.", error);
    }
}
