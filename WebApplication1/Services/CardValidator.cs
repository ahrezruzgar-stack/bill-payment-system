using Microsoft.Extensions.Localization;
using System.Text.RegularExpressions;

namespace WebApplication1.Services;

public enum ExpiryOutcome { Valid, Expired, Missing, Malformed }

public class CardValidator(IStringLocalizer<Shared> L)
{
    public static ExpiryOutcome CheckExpiry(string? expiry, DateTime today)
    {
        if (string.IsNullOrWhiteSpace(expiry))
            return ExpiryOutcome.Missing;
        if (!Regex.IsMatch(expiry, @"\A(0[1-9]|1[0-2])/[0-9]{2}\z"))
            return ExpiryOutcome.Malformed;

        var month = int.Parse(expiry[..2]);
        var year = 2000 + int.Parse(expiry[3..]);
        if (year < today.Year || (year == today.Year && month < today.Month))
            return ExpiryOutcome.Expired;

        return ExpiryOutcome.Valid;
    }

    private string? ExpiryError(ExpiryOutcome outcome) => outcome switch
    {
        ExpiryOutcome.Valid => null,
        ExpiryOutcome.Expired => L["Expired"].Value,
        _ => L["InvalidExpiry"].Value
    };

    public string? ValidateExpiry(string? expiry) => ExpiryError(CheckExpiry(expiry, DateTime.Today));

    public string? Validate(string digits, string? expiry, string? cvv) =>
        Validate(digits, expiry, cvv, out _);

    public string? Validate(string digits, string? expiry, string? cvv, out ExpiryOutcome outcome)
    {
        outcome = CheckExpiry(expiry, DateTime.Today);
        if (!IsValid(digits))
            return L["InvalidCard"].Value;

        var error = ExpiryError(outcome);
        if (error != null)
            return error;

        var amex = digits.StartsWith("34", StringComparison.Ordinal) ||
                   digits.StartsWith("37", StringComparison.Ordinal);
        int length = amex ? 4 : 3;
        if (cvv == null || cvv.Length != length || !cvv.All(char.IsAsciiDigit))
            return L["InvalidCvv", length];

        return null;
    }

    public bool IsValid(string cardNumber)
    {    
        if (cardNumber == null || cardNumber.Length is < 13 or > 19 ||
            !cardNumber.All(char.IsAsciiDigit))
            return false;

        int sum = 0;
        bool doubleIt = false;

        // 3. Sağdan sola git
        for (int i = cardNumber.Length - 1; i >= 0; i--)
        {   
            int digit = cardNumber[i] - '0';   // '7' karakterini 7 sayısına çevirir

            if (doubleIt)
            {
                digit *= 2;
                if (digit > 9) digit -= 9;
            }

            sum += digit;
            doubleIt = !doubleIt;   // double'ın bir sonraki durumda calışması için.
        }

        //  Toplam 10'a tam bölünüyorsa geçerli
        return sum % 10 == 0;
    }
}
