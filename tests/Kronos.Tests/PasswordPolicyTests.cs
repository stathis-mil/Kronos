using Kronos.Services;

namespace Kronos.Tests;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Str0ngPass")]
    [InlineData("Abc12345")]
    [InlineData("MyP@ssw0rd")]
    [InlineData("LongEnough1Password")]
    public void Validate_WithCompliantPassword_Succeeds(string password)
    {
        var ok = PasswordPolicy.Validate(password, out var error);
        Assert.True(ok, $"Expected valid but got error: {error}");
        Assert.Equal(string.Empty, error);
    }

    [Theory]
    [InlineData("", "κενός")]
    [InlineData("Abc1", "χαρακτήρες")]                       // πολύ μικρό
    [InlineData("lowercase1", "κεφαλαίο")]                   // λείπει κεφαλαίο
    [InlineData("UPPERCASE1", "πεζό")]                       // λείπει πεζό
    [InlineData("NoDigitHere", "ψηφίο")]                     // λείπει αριθμός
    [InlineData("admin123", "προεπιλεγμένος")]              // banned
    public void Validate_WithInvalidPassword_Fails(string password, string expectedHint)
    {
        var ok = PasswordPolicy.Validate(password, out var error);
        Assert.False(ok);
        Assert.Contains(expectedHint, error);
    }

    [Fact]
    public void Validate_WithTooLongPassword_Fails()
    {
        var tooLong = new string('a', PasswordPolicy.MaxLength + 1);
        var ok = PasswordPolicy.Validate(tooLong, out var error);
        Assert.False(ok);
        Assert.Contains(PasswordPolicy.MaxLength.ToString(), error);
    }

    [Fact]
    public void Validate_WithNullPassword_Fails()
    {
        var ok = PasswordPolicy.Validate(null, out var error);
        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void MinLength_IsAtLeast8()
    {
        // Ρητή απαίτηση: δεν επιτρέπουμε χαλάρωση σε <8.
        Assert.True(PasswordPolicy.MinLength >= 8);
    }
}
