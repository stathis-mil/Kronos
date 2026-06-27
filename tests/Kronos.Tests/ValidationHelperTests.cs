using Kronos.Services;

namespace Kronos.Tests;

public class ValidationHelperTests
{
    // ───── ΑΦΜ ─────
    // Τα ΑΦΜ παρακάτω έχουν υπολογιστεί με τον επίσημο αλγόριθμο ΑΑΔΕ
    // (sum of digits * 2^(8-i) for i=0..7, then mod 11 mod 10).
    [Theory]
    [InlineData("123456783")]
    [InlineData("000000012")]
    [InlineData("876543210")]
    [InlineData("111111114")]
    public void IsValidAFM_WithCorrectChecksum_ReturnsTrue(string afm)
    {
        Assert.True(ValidationHelper.IsValidAFM(afm));
    }

    [Theory]
    [InlineData("123456789")] // λάθος check digit
    [InlineData("000000000")] // ρητά απαγορευμένο
    [InlineData("12345678")]  // λιγότερα ψηφία
    [InlineData("1234567890")] // περισσότερα ψηφία
    [InlineData("12345678A")] // περιέχει γράμμα
    [InlineData("")]
    [InlineData(null)]
    public void IsValidAFM_WithInvalidInput_ReturnsFalse(string? afm)
    {
        Assert.False(ValidationHelper.IsValidAFM(afm));
    }

    [Fact]
    public void IsValidAFM_TrimsWhitespace()
    {
        Assert.True(ValidationHelper.IsValidAFM("  123456783  "));
    }

    // ───── IBAN ─────
    [Theory]
    [InlineData("GR1601101250000000012300695")]          // Ελληνικό παράδειγμα από την τεκμηρίωση ΕΚΤ
    [InlineData("DE89370400440532013000")]                // Γερμανικό παράδειγμα
    [InlineData("GB82WEST12345698765432")]                // Βρετανικό παράδειγμα
    [InlineData("gr16 0110 1250 0000 0001 2300 695")]     // lowercase + spaces επιτρέπονται (normalize)
    public void IsValidIBAN_WithValidCode_ReturnsTrue(string iban)
    {
        Assert.True(ValidationHelper.IsValidIBAN(iban));
    }

    [Theory]
    [InlineData("GR1601101250000000012300696")] // αλλαγμένο check digit
    [InlineData("DE89370400440532013001")]       // αλλαγμένο check digit
    [InlineData("GR16011012500000000123006")]    // λάθος μήκος για GR (πρέπει 27)
    [InlineData("XX123456789012345")]            // δεν αρχίζει με γράμματα + 2 ψηφία + valid
    [InlineData("GR@@0110125000000001230069*")]  // μη αλφαριθμητικοί χαρακτήρες
    [InlineData("AB")]                           // πολύ μικρό
    public void IsValidIBAN_WithInvalidCode_ReturnsFalse(string iban)
    {
        Assert.False(ValidationHelper.IsValidIBAN(iban));
    }

    [Theory]
    [InlineData("")]    // κενό
    [InlineData(null)]  // null
    [InlineData("  ")]  // μόνο whitespace
    public void IsValidIBAN_WithEmpty_ReturnsTrue(string? iban)
    {
        // Το IBAN είναι προαιρετικό — κενή τιμή περνάει.
        Assert.True(ValidationHelper.IsValidIBAN(iban));
    }

    // ───── Email ─────
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("first.last+tag@sub.example.co.uk")]
    [InlineData("USER@EXAMPLE.COM")]
    public void IsValidEmail_WithValid_ReturnsTrue(string email)
    {
        Assert.True(ValidationHelper.IsValidEmail(email));
    }

    [Theory]
    [InlineData("user@")]
    [InlineData("@example.com")]
    [InlineData("user@example")]
    [InlineData("user name@example.com")]
    public void IsValidEmail_WithInvalid_ReturnsFalse(string email)
    {
        Assert.False(ValidationHelper.IsValidEmail(email));
    }

    [Fact]
    public void IsValidEmail_WithEmpty_ReturnsTrue()
    {
        // Email είναι προαιρετικό.
        Assert.True(ValidationHelper.IsValidEmail(""));
        Assert.True(ValidationHelper.IsValidEmail(null));
    }

    // ───── Τηλέφωνο ─────
    [Theory]
    [InlineData("2101234567")]
    [InlineData("6901234567")]
    [InlineData("+302101234567")]
    public void IsValidPhone_WithValid_ReturnsTrue(string phone)
    {
        Assert.True(ValidationHelper.IsValidPhone(phone));
    }

    [Theory]
    [InlineData("1234567890")]      // αρχίζει με 1 (όχι έγκυρο για ΕΛ)
    [InlineData("12345")]            // πολύ μικρό
    [InlineData("+312101234567")]    // λάθος κωδικός χώρας
    public void IsValidPhone_WithInvalid_ReturnsFalse(string phone)
    {
        Assert.False(ValidationHelper.IsValidPhone(phone));
    }

    [Fact]
    public void IsValidPhone_WithEmpty_ReturnsTrue()
    {
        Assert.True(ValidationHelper.IsValidPhone(""));
        Assert.True(ValidationHelper.IsValidPhone(null));
    }
}
