using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Views;

namespace Kronos.ViewModels
{
    public class ClientViewModel : BaseViewModel
    {
        private readonly IClientService _clients;
        private readonly IDialogService _dialog;
        private readonly AppSettings _app;

        public ClientViewModel(IClientService clients, IDialogService dialog, AppSettings appSettings)
        {
            _clients = clients;
            _dialog = dialog;
            _app = appSettings;

            AddCommand = new RelayCommand(_ => OpenClientDialog(null));
            EditCommand = new RelayCommand(ExecuteEdit, _ => SelectedClient != null);
            DeleteCommand = new RelayCommand(ExecuteDelete, _ => SelectedClient != null);
            SearchCommand = new RelayCommand(_ => { PageIndex = 0; LoadPage(); });
            RefreshCommand = new RelayCommand(_ => LoadPage());
            NextPageCommand = new RelayCommand(_ => { if (HasNextPage) { PageIndex++; LoadPage(); } }, _ => HasNextPage);
            PrevPageCommand = new RelayCommand(_ => { if (HasPrevPage) { PageIndex--; LoadPage(); } }, _ => HasPrevPage);

            try
            {
                LoadPage();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error initializing ClientViewModel");
                _dialog.ShowError($"Σφάλμα κατά την προετοιμασία των δεδομένων:\n{ex.Message}");
                throw;
            }
        }

        public ObservableCollection<Client> Clients { get; } = new();
        public ObservableCollection<Client> FilteredClients { get; } = new();

        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    PageIndex = 0;
                    LoadPage();
                }
            }
        }

        private int _pageIndex;
        public int PageIndex
        {
            get => _pageIndex;
            set
            {
                if (SetProperty(ref _pageIndex, value))
                {
                    OnPropertyChanged(nameof(HasNextPage));
                    OnPropertyChanged(nameof(HasPrevPage));
                    OnPropertyChanged(nameof(PageDisplay));
                }
            }
        }

        public int PageSize => Math.Clamp(_app.UI.ClientsPageSize, 5, 500);

        private int _totalCount;
        public int TotalCount
        {
            get => _totalCount;
            set
            {
                if (SetProperty(ref _totalCount, value))
                {
                    OnPropertyChanged(nameof(TotalPages));
                    OnPropertyChanged(nameof(HasNextPage));
                    OnPropertyChanged(nameof(HasPrevPage));
                    OnPropertyChanged(nameof(PageDisplay));
                }
            }
        }

        public int TotalPages => TotalCount == 0 ? 1 : (int)Math.Ceiling((double)TotalCount / PageSize);

        public string PageDisplay => $"Σελίδα {PageIndex + 1} / {TotalPages} · {TotalCount} πελάτες";

        public bool HasNextPage => PageIndex + 1 < TotalPages;
        public bool HasPrevPage => PageIndex > 0;

        private Client? _selectedClient;
        public Client? SelectedClient
        {
            get => _selectedClient;
            set
            {
                if (SetProperty(ref _selectedClient, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public ICommand AddCommand { get; }
        public ICommand EditCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand SearchCommand { get; }
        public ICommand RefreshCommand { get; }
        public ICommand NextPageCommand { get; }
        public ICommand PrevPageCommand { get; }

        private void LoadPage()
        {
            try
            {
                var term = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText;
                var (items, total) = _clients.GetClientsPage(PageIndex, PageSize, term);
                if (total > 0 && PageIndex * PageSize >= total)
                {
                    _pageIndex = Math.Max(0, (int)Math.Ceiling(total / (double)PageSize) - 1);
                    OnPropertyChanged(nameof(PageIndex));
                    (items, total) = _clients.GetClientsPage(_pageIndex, PageSize, term);
                }
                TotalCount = total;
                FilteredClients.Clear();
                foreach (var c in items) FilteredClients.Add(c);
                OnPropertyChanged(nameof(HasNextPage));
                OnPropertyChanged(nameof(HasPrevPage));
                OnPropertyChanged(nameof(PageDisplay));
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error loading client page");
                _dialog.ShowError($"Σφάλμα κατά τη φόρτωση των πελατών:\n{ex.Message}");
            }
        }

        private void OpenClientDialog(Client? client)
        {
            var dialog = new ClientDialog(client);
            if (dialog.ShowDialog() == true)
            {
                PageIndex = 0;
                LoadPage();
            }
        }

        private void ExecuteEdit(object? parameter)
        {
            if (SelectedClient == null) return;
            var freshClient = _clients.GetClientById(SelectedClient.Id);
            if (freshClient != null)
            {
                OpenClientDialog(freshClient);
            }
            else
            {
                _dialog.ShowError("Δεν ήταν δυνατή η φόρτωση των δεδομένων του πελάτη");
            }
        }

        private void ExecuteDelete(object? parameter)
        {
            if (SelectedClient == null) return;

            if (_dialog.Confirm($"Είστε σίγουροι ότι θέλετε να διαγράψετε τον πελάτη '{SelectedClient.Name}';",
                    "Επιβεβαίωση διαγραφής"))
            {
                if (_clients.DeleteClient(SelectedClient.Id))
                {
                    PageIndex = 0;
                    LoadPage();
                }
                else
                {
                    _dialog.ShowError("Σφάλμα κατά τη διαγραφή");
                }
            }
        }
    }
}
