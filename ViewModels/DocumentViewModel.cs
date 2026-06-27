using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.Views;

namespace Kronos.ViewModels
{
    public class DocumentViewModel : BaseViewModel
    {
        private readonly IDocumentsService _documents;
        private readonly IClientService _clientsService;
        private readonly IDialogService _dialog;

        public DocumentViewModel(
            IDocumentsService documents,
            IClientService clientsService,
            IDialogService dialog)
        {
            _documents = documents;
            _clientsService = clientsService;
            _dialog = dialog;

            // Το upload είναι I/O-heavy (copy αρχείου), οπότε χρησιμοποιούμε
            // AsyncRelayCommand του CommunityToolkit.Mvvm ώστε το UI να δείχνει IsBusy.
            UploadCommand = new AsyncRelayCommand(ExecuteUploadAsync);
            DeleteCommand = new RelayCommand(ExecuteDelete, _ => SelectedDocument != null);
            OpenCommand = new RelayCommand(ExecuteOpen, _ => SelectedDocument != null);
            SearchCommand = new RelayCommand(_ => FilterDocuments());
            RefreshCommand = new RelayCommand(_ => LoadDocuments());

            LoadClients();
            LoadDocuments();
        }

        public ObservableCollection<Document> Documents { get; } = new();
        public ObservableCollection<Document> FilteredDocuments { get; } = new();
        public ObservableCollection<Client> Clients { get; } = new();

        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set { if (SetProperty(ref _searchText, value)) FilterDocuments(); }
        }

        private int? _selectedClientId;
        public int? SelectedClientId
        {
            get => _selectedClientId;
            set { if (SetProperty(ref _selectedClientId, value)) FilterDocuments(); }
        }

        private Document? _selectedDocument;
        public Document? SelectedDocument
        {
            get => _selectedDocument;
            set
            {
                if (SetProperty(ref _selectedDocument, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public ICommand UploadCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand OpenCommand { get; }
        public ICommand SearchCommand { get; }
        public ICommand RefreshCommand { get; }

        private void LoadClients()
        {
            Clients.Clear();
            Clients.Add(new Client { Id = 0, Name = "Όλοι οι πελάτες" });
            foreach (var client in _clientsService.GetAllClients())
            {
                Clients.Add(client);
            }
        }

        private void LoadDocuments()
        {
            Documents.Clear();
            foreach (var doc in _documents.GetAllDocuments())
            {
                Documents.Add(doc);
            }
            FilterDocuments();
        }

        private void FilterDocuments()
        {
            FilteredDocuments.Clear();
            var filtered = Documents.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filtered = filtered.Where(d =>
                    d.FileName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    (d.Client != null && d.Client.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)));
            }

            if (SelectedClientId.HasValue && SelectedClientId.Value > 0)
            {
                filtered = filtered.Where(d => d.ClientId == SelectedClientId.Value);
            }

            foreach (var doc in filtered.OrderByDescending(d => d.UploadDate))
            {
                FilteredDocuments.Add(doc);
            }
        }

        private async Task ExecuteUploadAsync()
        {
            var openDialog = new OpenFileDialog
            {
                Filter = "Όλα τα αρχεία (*.*)|*.*",
                Multiselect = false
            };

            if (openDialog.ShowDialog() != true) return;

            var uploadDialog = new DocumentUploadDialog();
            if (uploadDialog.ShowDialog() != true || uploadDialog.SelectedClientId <= 0) return;

            IsBusy = true;
            try
            {
                var ok = await _documents.UploadDocumentAsync(
                    uploadDialog.SelectedClientId,
                    openDialog.FileName,
                    uploadDialog.Description);

                if (ok)
                {
                    LoadDocuments();
                    _dialog.ShowInformation("Το αρχείο ανέβηκε επιτυχώς", "Επιτυχία");
                }
                else
                {
                    _dialog.ShowError("Σφάλμα κατά το upload");
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ExecuteDelete(object? parameter)
        {
            if (SelectedDocument == null) return;

            if (_dialog.Confirm($"Είστε σίγουροι ότι θέλετε να διαγράψετε το αρχείο '{SelectedDocument.FileName}';",
                    "Επιβεβαίωση διαγραφής"))
            {
                if (_documents.DeleteDocument(SelectedDocument.Id))
                {
                    LoadDocuments();
                }
                else
                {
                    _dialog.ShowError("Σφάλμα κατά τη διαγραφή");
                }
            }
        }

        private void ExecuteOpen(object? parameter)
        {
            if (SelectedDocument == null) return;
            if (!_documents.OpenDocument(SelectedDocument.Id))
            {
                _dialog.ShowError("Σφάλμα κατά το άνοιγμα του αρχείου");
            }
        }
    }
}
