using System.Runtime.InteropServices;
using Kronos.Services;

namespace Kronos.Tests;

/// <summary>
/// Tests για την DPAPI-based κρυπτογράφηση credentials.
/// Τα round-trip tests τρέχουν μόνο σε Windows γιατί το
/// <see cref="System.Security.Cryptography.ProtectedData"/> υποστηρίζεται μόνο εκεί.
/// </summary>
public class DpapiCredentialProtectorTests
{
    private readonly DpapiCredentialProtector _protector = new();

    [WindowsOnlyFact]
    public void ProtectThenUnprotect_RoundTripsPlaintext()
    {
        const string plaintext = "TopSecret!Password#123";
        var protectedValue = _protector.Protect(plaintext);

        Assert.NotNull(protectedValue);
        Assert.NotEqual(plaintext, protectedValue);
        Assert.StartsWith(_protector.EncryptedPrefix, protectedValue);

        var unprotected = _protector.Unprotect(protectedValue);
        Assert.Equal(plaintext, unprotected);
    }

    [WindowsOnlyFact]
    public void Protect_WithUnicode_RoundTrips()
    {
        const string plaintext = "Ελληνικά-Αγγλικά-😀-mixed";
        var protectedValue = _protector.Protect(plaintext);
        Assert.NotNull(protectedValue);

        var unprotected = _protector.Unprotect(protectedValue);
        Assert.Equal(plaintext, unprotected);
    }

    [WindowsOnlyFact]
    public void Protect_DifferentCallsProduceDifferentCipherTexts()
    {
        // DPAPI χρησιμοποιεί random salt, άρα δύο διαδοχικά protects ίδιου plaintext
        // παράγουν διαφορετικά ciphertexts.
        const string plaintext = "same-input";
        var a = _protector.Protect(plaintext);
        var b = _protector.Protect(plaintext);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Protect_WithNullOrEmpty_ReturnsAsIs()
    {
        Assert.Null(_protector.Protect(null));
        Assert.Equal(string.Empty, _protector.Protect(string.Empty));
    }

    [Fact]
    public void Unprotect_WithPlainText_ReturnsUnchanged()
    {
        // Τιμές χωρίς prefix θεωρούνται μη κρυπτογραφημένες (legacy) και
        // επιστρέφονται ως έχουν, ώστε να λειτουργεί η σταδιακή μετάβαση.
        const string plain = "legacy-value";
        Assert.Equal(plain, _protector.Unprotect(plain));
    }

    [Fact]
    public void IsProtected_DetectsPrefix()
    {
        Assert.False(_protector.IsProtected(null));
        Assert.False(_protector.IsProtected(string.Empty));
        Assert.False(_protector.IsProtected("plaintext"));
        Assert.True(_protector.IsProtected(_protector.EncryptedPrefix + "abc123"));
    }

    [Fact]
    public void EncryptedPrefix_IsStable()
    {
        // Αν αλλάξει αυτό, πρέπει να γραφτεί migration για το ήδη αποθηκευμένο cipher text.
        Assert.Equal("enc:v1:", _protector.EncryptedPrefix);
    }
}

/// <summary>
/// Fact που τρέχει μόνο σε Windows (το DPAPI δεν είναι διαθέσιμο σε άλλα OS).
/// </summary>
public sealed class WindowsOnlyFactAttribute : FactAttribute
{
    public WindowsOnlyFactAttribute()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Skip = "DPAPI is Windows-only.";
        }
    }
}
