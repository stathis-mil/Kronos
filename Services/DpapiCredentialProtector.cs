using System;
using System.Security.Cryptography;
using System.Text;

namespace Kronos.Services
{
    /// <summary>
    /// Υλοποίηση του <see cref="ICredentialProtector"/> βασισμένη στο
    /// Windows Data Protection API (DPAPI), με scope <see cref="DataProtectionScope.CurrentUser"/>.
    ///
    /// Η κρυπτογράφηση είναι δεμένη με τον τρέχοντα Windows user account:
    /// μόνο αυτός ο χρήστης μπορεί να αποκρυπτογραφήσει τις τιμές στο ίδιο μηχάνημα.
    /// Αυτό σημαίνει ότι αν αντιγραφεί η βάση σε άλλο PC/χρήστη, τα credentials
    /// πελατών παραμένουν αναγνώσιμα ΜΟΝΟ από τον αρχικό Windows χρήστη — σωστή
    /// συμπεριφορά για λογιστικό γραφείο με προσωπικό σταθμό εργασίας.
    ///
    /// Για μετακίνηση σε άλλο μηχάνημα: χρήση του Backup/Restore flow, το οποίο
    /// θα πρέπει στη Φάση 2 να ξανα-κρυπτογραφεί τα credentials στη μηχανή
    /// προορισμού (π.χ. ζητώντας τα ξανά από τον χρήστη ή με master password).
    /// </summary>
    public sealed class DpapiCredentialProtector : ICredentialProtector
    {
        public string EncryptedPrefix => "enc:v1:";

        // Προαιρετικό entropy (salt) για επιπλέον απομόνωση του namespace της εφαρμογής
        // από άλλες εφαρμογές που χρησιμοποιούν DPAPI στον ίδιο χρήστη.
        private static readonly byte[] _entropy =
            Encoding.UTF8.GetBytes("Kronos.Credentials.v1");

        public string? Protect(string? plaintext)
        {
            if (string.IsNullOrEmpty(plaintext))
                return plaintext;

            if (IsProtected(plaintext))
                return plaintext;

            try
            {
                var data = Encoding.UTF8.GetBytes(plaintext);
                var encrypted = ProtectedData.Protect(data, _entropy, DataProtectionScope.CurrentUser);
                return EncryptedPrefix + Convert.ToBase64String(encrypted);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "DPAPI Protect failed");
                // Καλύτερα να αποθηκευτεί κρυπτογραφημένο ή καθόλου παρά σε plaintext.
                throw;
            }
        }

        public string? Unprotect(string? stored)
        {
            if (string.IsNullOrEmpty(stored))
                return stored;

            if (!IsProtected(stored))
                return stored;

            try
            {
                var base64 = stored.Substring(EncryptedPrefix.Length);
                var encrypted = Convert.FromBase64String(base64);
                var data = ProtectedData.Unprotect(encrypted, _entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(data);
            }
            catch (Exception ex)
            {
                // Συνήθης αιτία: η βάση αντιγράφηκε από άλλο Windows user.
                // Επιστρέφουμε null ώστε να μην εκτεθεί corrupt/mis-decrypted τιμή.
                AppLog.Warn("DPAPI Unprotect failed (DB possibly copied from another Windows user): {Error}", ex.Message);
                return null;
            }
        }

        public bool IsProtected(string? stored)
        {
            return !string.IsNullOrEmpty(stored)
                && stored.StartsWith(EncryptedPrefix, StringComparison.Ordinal);
        }
    }
}
