using System.ComponentModel;

namespace Kronos.Services.Abstractions
{
    /// <summary>
    /// Κανονικοποιημένοι ρόλοι χρηστών. Αποθηκεύονται ως lowercase string
    /// στη στήλη <c>Users.Role</c>.
    /// </summary>
    public static class Roles
    {
        public const string Admin      = "admin";
        public const string Accountant = "accountant";
        public const string Viewer     = "viewer";
    }

    /// <summary>
    /// Οι διακριτές ενέργειες που ελέγχονται από το σύστημα εξουσιοδότησης.
    /// Προτιμάται enum αντί για string keys ώστε να αποφεύγονται typos
    /// και να υποστηρίζεται compile-time completeness στο PermissionService.
    /// </summary>
    public enum Permission
    {
        // Clients
        ClientsView,
        ClientsCreate,
        ClientsEdit,
        ClientsDelete,

        // Obligations
        ObligationsView,
        ObligationsCreate,
        ObligationsEdit,
        ObligationsDelete,

        // Documents
        DocumentsView,
        DocumentsUpload,
        DocumentsDelete,

        // Backups
        BackupsExport,
        BackupsImport,

        // Administration
        DatabaseExplorer,
        UserManagement,
        AuditLogView,
        SettingsChange,

        // Reports
        ReportsView,
        ReportsExport,
    }

    /// <summary>
    /// Υπηρεσία ελέγχου εξουσιοδότησης. Οι views συνδέονται μέσω binding
    /// στη <see cref="Can(Permission)"/> και ενημερώνονται όταν αλλάζει ο χρήστης.
    /// </summary>
    public interface IPermissionService : INotifyPropertyChanged
    {
        /// <summary>Επιστρέφει true αν ο τρέχων χρήστης έχει το δικαίωμα.</summary>
        bool Can(Permission permission);

        /// <summary>Ο τρέχων ρόλος (ή <c>null</c> αν δεν υπάρχει login).</summary>
        string? CurrentRole { get; }

        /// <summary>Συντόμευση: true αν ο χρήστης είναι διαχειριστής.</summary>
        bool IsAdmin { get; }

        /// <summary>Επανεκτίμηση της κατάστασης μετά από login/logout/role change.</summary>
        void Refresh();
    }
}
