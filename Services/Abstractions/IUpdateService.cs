using System.Threading;
using System.Threading.Tasks;

namespace Kronos.Services.Abstractions
{
    public sealed class UpdateInfoResult
    {
        public bool UpdateAvailable { get; init; }
        public string? NewVersion { get; init; }
        public string? ReleaseNotesMarkdown { get; init; }
    }

    /// <summary>
    /// Έλεγχος και εφαρμογή updates μέσω Velopack channel.
    /// </summary>
    public interface IUpdateService
    {
        /// <summary>Ελέγχει για διαθέσιμη έκδοση. Ασφαλές για offline (επιστρέφει false).</summary>
        Task<UpdateInfoResult> CheckForUpdateAsync(CancellationToken ct = default);

        /// <summary>Κατεβάζει το update στο background. Απαιτεί προηγούμενο CheckForUpdate.</summary>
        Task<bool> DownloadUpdateAsync(CancellationToken ct = default);

        /// <summary>Επανεκκίνηση και εφαρμογή του update. Τερματίζει την εφαρμογή.</summary>
        void ApplyAndRestart();

        /// <summary>True αν το feed URL είναι ρυθμισμένο.</summary>
        bool IsConfigured { get; }
    }
}
