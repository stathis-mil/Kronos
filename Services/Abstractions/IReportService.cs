using System;
using System.Collections.Generic;
using Kronos.Models;

namespace Kronos.Services.Abstractions
{
    public interface IReportService
    {
        /// <summary>Όλοι οι πελάτες με stats (υποχρεώσεις εκκρεμείς/ολοκληρωμένες, αρχεία).</summary>
        List<ClientReportRow> BuildClientsReport();

        /// <summary>Υποχρεώσεις εντός περιόδου (συμπεριλαμβανομένου). Παραμένει άδειο αν δεν υπάρχουν.</summary>
        List<ObligationReportRow> BuildObligationsReport(DateTime fromInclusive, DateTime toInclusive, int? clientId = null);

        /// <summary>
        /// Γράφει τα rows σε CSV αρχείο (UTF-8 with BOM, separator ';') για συμβατότητα
        /// με Ελληνικό Excel. Επιστρέφει τον αριθμό γραμμών που γράφτηκαν.
        /// </summary>
        int WriteCsv(string filePath, IEnumerable<string[]> rowsIncludingHeader);

        /// <summary>Εξαγωγή Clients Report σε PDF A4 με header/footer.</summary>
        void WriteClientsPdf(string filePath, List<ClientReportRow> rows, string? title = null);

        /// <summary>Εξαγωγή Obligations Report σε PDF A4 με header/footer.</summary>
        void WriteObligationsPdf(string filePath, List<ObligationReportRow> rows,
            DateTime fromInclusive, DateTime toInclusive, string? title = null);
    }

    public sealed class ClientReportRow
    {
        public int ClientId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string AFM { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public int PendingObligations { get; set; }
        public int CompletedObligations { get; set; }
        public int OverdueObligations { get; set; }
        public int DocumentsCount { get; set; }
    }

    public sealed class ObligationReportRow
    {
        public int ObligationId { get; set; }
        public string ClientName { get; set; } = string.Empty;
        public string ClientAFM { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsOverdue { get; set; }
        public string? Notes { get; set; }
    }
}
