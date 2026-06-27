using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Microsoft.Win32;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;

namespace Kronos.ViewModels
{
    public class ReportsViewModel : BaseViewModel
    {
        private readonly IReportService _reports;
        private readonly IClientService _clients;
        private readonly IDialogService _dialog;

        public ReportsViewModel(
            IReportService reports,
            IClientService clients,
            IDialogService dialog)
        {
            _reports = reports;
            _clients = clients;
            _dialog = dialog;

            GenerateCommand = new RelayCommand(_ => Generate());
            ExportCsvCommand = new RelayCommand(_ => ExportCsv(), _ => HasResults);

            Clients.Add(new Client { Id = 0, Name = "Όλοι οι πελάτες" });
            foreach (var c in _clients.GetAllClients()) Clients.Add(c);

            SelectedClientId = 0;

            // Default range: last 90 ημέρες έως σήμερα + 30 ημέρες μπροστά.
            var today = DateTime.Today;
            FromDate = today.AddDays(-90);
            ToDate = today.AddDays(30);
        }

        public string[] ReportTypes { get; } = { "Υποχρεώσεις ανά περίοδο", "Πελάτες (συνοπτικά)" };

        public ObservableCollection<Client> Clients { get; } = new();
        public ObservableCollection<ObligationReportRow> ObligationRows { get; } = new();
        public ObservableCollection<ClientReportRow> ClientRows { get; } = new();

        private string _selectedReportType = "Υποχρεώσεις ανά περίοδο";
        public string SelectedReportType
        {
            get => _selectedReportType;
            set
            {
                if (SetProperty(ref _selectedReportType, value))
                {
                    OnPropertyChanged(nameof(IsObligationsReport));
                    OnPropertyChanged(nameof(IsClientsReport));
                }
            }
        }

        public bool IsObligationsReport => SelectedReportType == "Υποχρεώσεις ανά περίοδο";
        public bool IsClientsReport => SelectedReportType == "Πελάτες (συνοπτικά)";

        private DateTime _fromDate = DateTime.Today.AddDays(-90);
        public DateTime FromDate
        {
            get => _fromDate;
            set => SetProperty(ref _fromDate, value);
        }

        private DateTime _toDate = DateTime.Today.AddDays(30);
        public DateTime ToDate
        {
            get => _toDate;
            set => SetProperty(ref _toDate, value);
        }

        private int _selectedClientId;
        public int SelectedClientId
        {
            get => _selectedClientId;
            set => SetProperty(ref _selectedClientId, value);
        }

        private string _status = string.Empty;
        public string Status
        {
            get => _status;
            set => SetProperty(ref _status, value);
        }

        public bool HasResults => ObligationRows.Count > 0 || ClientRows.Count > 0;

        public ICommand GenerateCommand { get; }
        public ICommand ExportCsvCommand { get; }

        private void Generate()
        {
            try
            {
                ObligationRows.Clear();
                ClientRows.Clear();

                if (IsObligationsReport)
                {
                    var rows = _reports.BuildObligationsReport(FromDate, ToDate,
                        SelectedClientId > 0 ? SelectedClientId : null);
                    foreach (var r in rows) ObligationRows.Add(r);
                    Status = $"{rows.Count} εγγραφές • {FromDate:dd/MM/yyyy} – {ToDate:dd/MM/yyyy}";
                }
                else
                {
                    var rows = _reports.BuildClientsReport();
                    foreach (var r in rows) ClientRows.Add(r);
                    Status = $"{rows.Count} πελάτες";
                }

                OnPropertyChanged(nameof(HasResults));
                System.Windows.Input.CommandManager.InvalidateRequerySuggested();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Report generation failed");
                _dialog.ShowError($"Σφάλμα κατά τη δημιουργία αναφοράς:\n{ex.Message}");
            }
        }

        private void ExportCsv()
        {
            var defaultName = IsObligationsReport
                ? $"obligations_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                : $"clients_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

            var save = new SaveFileDialog
            {
                Filter = "CSV (;)|*.csv",
                FileName = defaultName
            };
            if (save.ShowDialog() != true) return;

            try
            {
                int count;
                if (IsObligationsReport)
                {
                    count = _reports.WriteCsv(save.FileName, BuildObligationRows());
                }
                else
                {
                    count = _reports.WriteCsv(save.FileName, BuildClientRows());
                }

                _dialog.ShowInformation(
                    $"Αποθηκεύτηκαν {count} γραμμές (συμπεριλ. κεφαλίδας).\n{save.FileName}",
                    "Εξαγωγή αναφοράς");
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "CSV export failed for {Path}", save.FileName);
                _dialog.ShowError($"Σφάλμα εξαγωγής:\n{ex.Message}");
            }
        }

        private IEnumerable<string[]> BuildObligationRows()
        {
            yield return new[]
            {
                "Id", "Πελάτης", "ΑΦΜ", "Τίτλος", "Κατηγορία",
                "Λήξη", "Κατάσταση", "Ληξιπρόθεσμη", "Σημειώσεις"
            };

            var el = CultureInfo.GetCultureInfo("el-GR");
            foreach (var r in ObligationRows)
            {
                yield return new[]
                {
                    r.ObligationId.ToString(el),
                    r.ClientName,
                    r.ClientAFM,
                    r.Title,
                    r.Category,
                    r.DueDate.ToString("dd/MM/yyyy", el),
                    r.Status,
                    r.IsOverdue ? "Ναι" : "Όχι",
                    r.Notes ?? string.Empty
                };
            }
        }

        private IEnumerable<string[]> BuildClientRows()
        {
            yield return new[]
            {
                "Id", "Επωνυμία", "ΑΦΜ", "Email", "Τηλέφωνο",
                "Εκκρεμείς", "Ολοκληρωμένες", "Ληξιπρόθεσμες", "Έγγραφα"
            };

            var el = CultureInfo.GetCultureInfo("el-GR");
            foreach (var r in ClientRows)
            {
                yield return new[]
                {
                    r.ClientId.ToString(el),
                    r.Name,
                    r.AFM,
                    r.Email ?? string.Empty,
                    r.Phone ?? string.Empty,
                    r.PendingObligations.ToString(el),
                    r.CompletedObligations.ToString(el),
                    r.OverdueObligations.ToString(el),
                    r.DocumentsCount.ToString(el)
                };
            }
        }
    }
}
