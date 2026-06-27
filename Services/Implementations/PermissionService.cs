using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    /// <summary>
    /// Role-based permission resolver.
    ///
    /// Πίνακας ρόλων (μπορεί να επεκταθεί):
    ///   • admin       → όλα τα permissions.
    ///   • accountant  → καθημερινή διαχείριση πελατών/υποχρεώσεων/εγγράφων.
    ///   • viewer      → read-only access (βλέπει αλλά δεν τροποποιεί τίποτα).
    ///
    /// Η κλάση εκπέμπει <see cref="PropertyChanged"/> στο <c>""</c> (indexer refresh)
    /// ώστε οι XAML bindings με <c>[Permission.Xxx]</c> να ξανα-υπολογίζονται.
    /// </summary>
    public sealed class PermissionService : IPermissionService
    {
        private readonly IAuthService _auth;

        public PermissionService(IAuthService auth)
        {
            _auth = auth;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string? CurrentRole => _auth.CurrentUser?.Role;

        public bool IsAdmin => string.Equals(CurrentRole, Roles.Admin, StringComparison.OrdinalIgnoreCase);

        /// <summary>Indexer συντομογραφία για XAML bindings: <c>{Binding [ClientsEdit]}</c>.</summary>
        public bool this[Permission permission] => Can(permission);

        public bool Can(Permission permission)
        {
            var role = (CurrentRole ?? string.Empty).ToLowerInvariant();
            return role switch
            {
                Roles.Admin      => true,
                Roles.Accountant => _accountantAllowed.Contains(permission),
                Roles.Viewer     => _viewerAllowed.Contains(permission),
                _                => false,
            };
        }

        public void Refresh()
        {
            OnPropertyChanged(nameof(CurrentRole));
            OnPropertyChanged(nameof(IsAdmin));
            // Ενημερώνουμε όλα τα bindings: empty string = "all properties changed"
            OnPropertyChanged(string.Empty);
            OnPropertyChanged("Item[]");
        }

        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        // --- Role permission matrices ---

        private static readonly HashSet<Permission> _accountantAllowed = new()
        {
            Permission.ClientsView,
            Permission.ClientsCreate,
            Permission.ClientsEdit,
            Permission.ObligationsView,
            Permission.ObligationsCreate,
            Permission.ObligationsEdit,
            Permission.DocumentsView,
            Permission.DocumentsUpload,
            Permission.DocumentsDelete,
            Permission.BackupsExport,
            Permission.ReportsView,
            Permission.ReportsExport,
            Permission.SettingsChange,
        };

        private static readonly HashSet<Permission> _viewerAllowed = new()
        {
            Permission.ClientsView,
            Permission.ObligationsView,
            Permission.DocumentsView,
            Permission.ReportsView,
        };
    }
}
