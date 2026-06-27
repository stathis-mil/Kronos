namespace Kronos.Services
{
    /// <summary>
    /// Κρυπτογράφηση/αποκρυπτογράφηση ευαίσθητων credentials που
    /// αποθηκεύονται στη βάση (π.χ. κωδικοί Taxisnet, ΕΦΚΑ, ΓΕΜΗ πελατών).
    /// 
    /// Τα κρυπτογραφημένα strings φέρουν πάντα συγκεκριμένο prefix, ώστε
    /// κατά την ανάγνωση να διακρίνουμε κρυπτογραφημένες τιμές από
    /// legacy plaintext δεδομένα και να γίνεται σταδιακή αναβάθμιση.
    /// </summary>
    public interface ICredentialProtector
    {
        /// <summary>Prefix που ταυτοποιεί κρυπτογραφημένο string.</summary>
        string EncryptedPrefix { get; }

        /// <summary>
        /// Κρυπτογραφεί plaintext. null/κενό παραμένει ως έχει (δεν έχει νόημα).
        /// Αν το input είναι ήδη κρυπτογραφημένο (φέρει prefix), επιστρέφεται ως έχει.
        /// </summary>
        string? Protect(string? plaintext);

        /// <summary>
        /// Αποκρυπτογραφεί. Αν η τιμή είναι legacy plaintext (χωρίς prefix),
        /// επιστρέφεται ως έχει για backward compatibility.
        /// </summary>
        string? Unprotect(string? stored);

        /// <summary>Επιστρέφει true αν η τιμή είναι ήδη κρυπτογραφημένη.</summary>
        bool IsProtected(string? stored);
    }
}
