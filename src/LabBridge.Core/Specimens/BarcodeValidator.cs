namespace LabBridge.Core.Specimens;

/// <summary>
/// LabBridge specimen barcodes look like "LB" followed by 9 digits, where the last digit is a
/// Luhn check digit over the first 8. Example: LB123456782.
/// </summary>
public static class BarcodeValidator
{
    public static bool IsValid(string? barcode)
    {
        if (barcode is null || barcode.Length != 11 || !barcode.StartsWith("LB", StringComparison.Ordinal))
            return false;
        var digits = barcode.Substring(2);
        if (!digits.All(char.IsDigit)) return false;
        return LuhnCheckDigit(digits.Substring(0, 8)) == digits[8] - '0';
    }

    /// <summary>Builds a valid barcode from 8 digits by appending the Luhn check digit.</summary>
    public static string Create(string eightDigits)
    {
        if (eightDigits.Length != 8 || !eightDigits.All(char.IsDigit))
            throw new ArgumentException("Expected exactly 8 digits", nameof(eightDigits));
        return "LB" + eightDigits + LuhnCheckDigit(eightDigits);
    }

    public static int LuhnCheckDigit(string digits)
    {
        var sum = 0;
        var doubleIt = true; // rightmost payload digit is doubled
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }
            sum += d;
            doubleIt = !doubleIt;
        }
        return (10 - sum % 10) % 10;
    }
}
