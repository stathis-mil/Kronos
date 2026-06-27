using System.Text;

namespace Kronos.Services
{
    /// <summary>
    /// Πολιτική πολυπλοκότητας κωδικών πρόσβασης για λογαριασμούς χρηστών της
    /// εφαρμογής (όχι για credentials πελατών προς Taxisnet κ.λπ.).
    /// </summary>
    public static class PasswordPolicy
    {
        public const int MinLength = 8;
        public const int MaxLength = 128;

        /// <summary>
        /// Επαληθεύει τον κωδικό. Αν αποτύχει, επιστρέφει false και
        /// μήνυμα εξήγησης (προς εμφάνιση στο UI).
        /// </summary>
        public static bool Validate(string? password, out string error)
        {
            if (string.IsNullOrEmpty(password))
            {
                error = "Ο κωδικός δεν μπορεί να είναι κενός.";
                return false;
            }

            if (password.Length < MinLength)
            {
                error = $"Ο κωδικός πρέπει να έχει τουλάχιστον {MinLength} χαρακτήρες.";
                return false;
            }

            if (password.Length > MaxLength)
            {
                error = $"Ο κωδικός δεν μπορεί να ξεπερνά τους {MaxLength} χαρακτήρες.";
                return false;
            }

            // Banned list — ελέγχεται πριν το complexity, ώστε ο χρήστης να δει
            // ξεκάθαρο μήνυμα όταν προσπαθεί να χρησιμοποιήσει προεπιλεγμένο κωδικό.
            if (password.Equals("admin123", System.StringComparison.Ordinal))
            {
                error = "Δεν επιτρέπεται ο προεπιλεγμένος κωδικός.";
                return false;
            }

            bool hasUpper = false, hasLower = false, hasDigit = false;
            foreach (var c in password)
            {
                if (char.IsUpper(c)) hasUpper = true;
                else if (char.IsLower(c)) hasLower = true;
                else if (char.IsDigit(c)) hasDigit = true;
            }

            if (!hasUpper || !hasLower || !hasDigit)
            {
                var sb = new StringBuilder("Ο κωδικός πρέπει να περιέχει: ");
                if (!hasUpper) sb.Append("ένα κεφαλαίο, ");
                if (!hasLower) sb.Append("ένα πεζό, ");
                if (!hasDigit) sb.Append("ένα ψηφίο, ");
                error = sb.ToString().TrimEnd(' ', ',') + ".";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
