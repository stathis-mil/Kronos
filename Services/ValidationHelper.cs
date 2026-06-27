using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace Kronos.Services
{
    public static class ValidationHelper
    {
        // Email validation
        private static readonly Regex EmailPattern = new Regex(
            @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        
        // Phone validation (Ελληνικοί αριθμοί: 10 ψηφία, μπορεί να ξεκινάει με +30)
        private static readonly Regex PhonePattern = new Regex(
            @"^(\+30)?[2-9]\d{9}$",
            RegexOptions.Compiled);

        /// <summary>
        /// Επικυρώνει ΑΦΜ με τον επίσημο αλγόριθμο ΑΑΔΕ (checksum mod 11).
        /// Δέχεται ακριβώς 9 ψηφία. Απορρίπτει "000000000".
        /// </summary>
        public static bool IsValidAFM(string? afm)
        {
            if (string.IsNullOrWhiteSpace(afm))
                return false;

            afm = afm.Trim();
            if (afm.Length != 9)
                return false;

            for (int i = 0; i < 9; i++)
            {
                if (!char.IsDigit(afm[i]))
                    return false;
            }

            if (afm == "000000000")
                return false;

            // Άθροισμα των 8 πρώτων ψηφίων επί δυνάμεις του 2 (2^1 ... 2^8)
            int sum = 0;
            for (int i = 0; i < 8; i++)
            {
                int digit = afm[i] - '0';
                sum += digit << (8 - i); // ισοδύναμο με digit * 2^(8-i)
            }

            int checkDigit = (sum % 11) % 10;
            return checkDigit == (afm[8] - '0');
        }

        /// <summary>
        /// Επικυρώνει email address
        /// </summary>
        public static bool IsValidEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return true; // Email είναι optional
            
            email = email.Trim();
            
            if (email.Length > 254) // Max email length
                return false;
            
            return EmailPattern.IsMatch(email);
        }

        /// <summary>
        /// Επικυρώνει τηλεφωνικό αριθμό
        /// </summary>
        public static bool IsValidPhone(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return true; // Phone είναι optional
            
            phone = phone.Trim();
            
            // Αφαίρεση διαστημάτων και παύλων
            phone = phone.Replace(" ", "").Replace("-", "");
            
            return PhonePattern.IsMatch(phone);
        }

        /// <summary>
        /// Επικυρώνει IBAN με έλεγχο μήκους ανά χώρα + checksum mod-97 (ISO 13616).
        /// Το πεδίο είναι optional (κενό → true).
        /// </summary>
        public static bool IsValidIBAN(string? iban)
        {
            if (string.IsNullOrWhiteSpace(iban))
                return true;

            iban = iban.Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();

            if (iban.Length < 15 || iban.Length > 34)
                return false;

            // Τα πρώτα 2 chars κωδικός χώρας, τα επόμενα 2 ψηφία ελέγχου
            if (!char.IsLetter(iban[0]) || !char.IsLetter(iban[1]))
                return false;
            if (!char.IsDigit(iban[2]) || !char.IsDigit(iban[3]))
                return false;

            // Ειδικός έλεγχος μήκους για Ελλάδα (GR = 27 χαρακτήρες)
            if (iban.StartsWith("GR") && iban.Length != 27)
                return false;

            foreach (char c in iban)
            {
                if (!char.IsLetterOrDigit(c))
                    return false;
            }

            // Μετακίνηση των 4 πρώτων στο τέλος
            string rearranged = iban.Substring(4) + iban.Substring(0, 4);

            // Μετατροπή γραμμάτων σε αριθμούς (A=10, B=11, ..., Z=35)
            var sb = new StringBuilder(rearranged.Length * 2);
            foreach (char c in rearranged)
            {
                if (char.IsDigit(c))
                    sb.Append(c);
                else
                    sb.Append((c - 'A' + 10).ToString());
            }

            // Υπολογισμός mod 97 με BigInteger (το string είναι πολύ μεγάλο για long)
            if (!BigInteger.TryParse(sb.ToString(), out var numeric))
                return false;

            return numeric % 97 == 1;
        }

        /// <summary>
        /// Επικυρώνει όνομα πίνακα για SQL (whitelist validation)
        /// </summary>
        public static bool IsValidTableName(string? tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return false;
            
            // Επιτρέπουμε μόνο alphanumeric, underscore, και brackets
            var tableNamePattern = new Regex(@"^[a-zA-Z0-9_\[\]]+$", RegexOptions.Compiled);
            
            if (!tableNamePattern.IsMatch(tableName))
                return false;
            
            // Ελέγχουμε ότι δεν περιέχει SQL keywords που μπορούν να προκαλέσουν injection
            var dangerousKeywords = new[] { "DROP", "DELETE", "UPDATE", "INSERT", "ALTER", "CREATE", "EXEC", "EXECUTE", "--", "/*", "*/", ";" };
            var upperTableName = tableName.ToUpperInvariant();
            
            foreach (var keyword in dangerousKeywords)
            {
                if (upperTableName.Contains(keyword))
                    return false;
            }
            
            return true;
        }

        /// <summary>
        /// Επικυρώνει SQL query για SELECT statements μόνο
        /// </summary>
        public static bool IsValidSelectQuery(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return false;
            
            var trimmedQuery = query.Trim();
            var upperQuery = trimmedQuery.ToUpperInvariant();
            
            // Πρέπει να ξεκινάει με SELECT
            if (!upperQuery.StartsWith("SELECT"))
                return false;
            
            // Απαγορεύουμε dangerous keywords
            var dangerousKeywords = new[] { "DROP", "DELETE", "UPDATE", "INSERT", "ALTER", "CREATE", "EXEC", "EXECUTE", "TRUNCATE" };
            foreach (var keyword in dangerousKeywords)
            {
                if (upperQuery.Contains(keyword))
                    return false;
            }
            
            // Απαγορεύουμε SQL comments και semicolons που μπορούν να προκαλέσουν injection
            if (trimmedQuery.Contains("--") || trimmedQuery.Contains("/*") || trimmedQuery.Contains("*/"))
                return false;
            
            return true;
        }

        /// <summary>
        /// Επικυρώνει filename για ασφάλεια
        /// </summary>
        public static bool IsValidFileName(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return false;
            
            // Μέγιστο μήκος filename
            if (fileName.Length > 255)
                return false;
            
            // Απαγορευμένοι χαρακτήρες
            var invalidChars = System.IO.Path.GetInvalidFileNameChars();
            if (fileName.IndexOfAny(invalidChars) >= 0)
                return false;
            
            // Απαγορεύουμε reserved names
            var reservedNames = new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
            var fileNameUpper = Path.GetFileNameWithoutExtension(fileName).ToUpperInvariant();
            if (Array.IndexOf(reservedNames, fileNameUpper) >= 0)
                return false;
            
            return true;
        }

        /// <summary>
        /// Επικυρώνει file path για path traversal attacks
        /// </summary>
        public static bool IsValidFilePath(string? filePath, string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;
            
            try
            {
                var fullPath = Path.GetFullPath(filePath);
                var basePath = Path.GetFullPath(baseDirectory);
                
                // Ελέγχουμε ότι το path είναι μέσα στο base directory
                return fullPath.StartsWith(basePath, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}
