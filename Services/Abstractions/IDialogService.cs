namespace Kronos.Services.Abstractions
{
    /// <summary>
    /// Ενιαίο abstraction για modal UI επικοινωνία (MessageBox κλπ).
    /// Επιτρέπει στους ViewModels να ειδοποιούν τον χρήστη χωρίς να
    /// εξαρτώνται απευθείας από <c>System.Windows.MessageBox</c> — κρίσιμο
    /// για unit testing με mocks.
    /// </summary>
    public interface IDialogService
    {
        void ShowInformation(string message, string? title = null);
        void ShowWarning(string message, string? title = null);
        void ShowError(string message, string? title = null);

        /// <summary>
        /// Εμφανίζει ναι/όχι dialog. Επιστρέφει <c>true</c> αν ο χρήστης επιβεβαίωσε.
        /// </summary>
        bool Confirm(string message, string? title = null);
    }
}
