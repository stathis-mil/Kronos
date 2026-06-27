using Kronos.Services;
using Xunit;

namespace Kronos.Tests
{
    /// <summary>
    /// Tests για το <see cref="SqlLikeEscaper"/>. Εξασφαλίζουν ότι wildcards
    /// στα user inputs δεν γίνονται "μαγικά" ώστε το search να μείνει ασφαλές
    /// και με αναμενόμενη συμπεριφορά.
    /// </summary>
    public class SqlLikeEscaperTests
    {
        [Theory]
        [InlineData("",          "")]
        [InlineData(null,        "")]
        [InlineData("plain",     "plain")]
        [InlineData("a%b",       @"a\%b")]
        [InlineData("a_b",       @"a\_b")]
        [InlineData(@"a\b",      @"a\\b")]
        [InlineData(@"50%_off",  @"50\%\_off")]
        [InlineData(@"\%_",      @"\\\%\_")]
        public void Escape_EscapesWildcards(string? input, string expected)
        {
            Assert.Equal(expected, SqlLikeEscaper.Escape(input));
        }

        [Fact]
        public void ToContainsPattern_WrapsWithPercent()
        {
            Assert.Equal("%plain%",    SqlLikeEscaper.ToContainsPattern("plain"));
            Assert.Equal(@"%a\%b%",    SqlLikeEscaper.ToContainsPattern("a%b"));
            Assert.Equal("%%",         SqlLikeEscaper.ToContainsPattern(""));
            Assert.Equal("%%",         SqlLikeEscaper.ToContainsPattern(null));
        }

        [Fact]
        public void Escape_BackslashHandledFirst()
        {
            // Το backslash πρέπει να διπλασιαστεί ΠΡΩΤΟ, αλλιώς τα escapes των
            // % / _ θα συντηχθούν με τα δικά τους backslashes (double-escape bug).
            Assert.Equal(@"\\\%", SqlLikeEscaper.Escape(@"\%"));
            Assert.Equal(@"\\\_", SqlLikeEscaper.Escape(@"\_"));
        }
    }
}
