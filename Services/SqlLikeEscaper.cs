namespace Kronos.Services
{
    /// <summary>
    /// Escape-άρει wildcard characters του SQL <c>LIKE</c> operator (<c>%</c>, <c>_</c>, <c>\</c>)
    /// ώστε τα δεδομένα του χρήστη να αντιμετωπίζονται ως literals. Συνδυάζεται με
    /// <c>ESCAPE '\'</c> στο query.
    /// </summary>
    public static class SqlLikeEscaper
    {
        /// <summary>Escape με backslash. Η σειρά είναι σημαντική — πρώτα το <c>\</c>.</summary>
        public static string Escape(string? term)
        {
            if (string.IsNullOrEmpty(term)) return string.Empty;
            return term
                .Replace(@"\", @"\\")
                .Replace("%",  @"\%")
                .Replace("_",  @"\_");
        }

        /// <summary>Προσαρτά wildcards και των δύο πλευρών (contains-match).</summary>
        public static string ToContainsPattern(string? term)
            => "%" + Escape(term) + "%";
    }
}
