using System.Windows;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    public sealed class WpfDialogService : IDialogService
    {
        public void ShowInformation(string message, string? title = null)
        {
            MessageBox.Show(message, title ?? "Πληροφορία",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public void ShowWarning(string message, string? title = null)
        {
            MessageBox.Show(message, title ?? "Προσοχή",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public void ShowError(string message, string? title = null)
        {
            MessageBox.Show(message, title ?? "Σφάλμα",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public bool Confirm(string message, string? title = null)
        {
            var result = MessageBox.Show(message, title ?? "Επιβεβαίωση",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            return result == MessageBoxResult.Yes;
        }
    }
}
