using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.Views;

namespace Kronos.ViewModels
{
    public class ObligationViewModel : BaseViewModel
    {
        private readonly IObligationsService _obligations;
        private readonly IClientService _clientsService;
        private readonly IDialogService _dialog;

        public ObligationViewModel(
            IObligationsService obligations,
            IClientService clientsService,
            IDialogService dialog)
        {
            _obligations = obligations;
            _clientsService = clientsService;
            _dialog = dialog;

            AddCommand = new RelayCommand(_ => OpenObligationDialog(null));
            EditCommand = new RelayCommand(ExecuteEdit, _ => SelectedObligation != null);
            DeleteCommand = new RelayCommand(ExecuteDelete, _ => SelectedObligation != null);
            ToggleStatusCommand = new RelayCommand(ExecuteToggleStatus, _ => SelectedObligation != null);
            SearchCommand = new RelayCommand(_ => FilterObligations());
            RefreshCommand = new RelayCommand(_ => LoadObligations());

            LoadClients();
            LoadObligations();
        }

        public ObservableCollection<Obligation> Obligations { get; } = new();
        public ObservableCollection<Obligation> FilteredObligations { get; } = new();
        public ObservableCollection<Client> Clients { get; } = new();

        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set { if (SetProperty(ref _searchText, value)) FilterObligations(); }
        }

        private string _selectedCategory = "Όλες";
        public string SelectedCategory
        {
            get => _selectedCategory;
            set { if (SetProperty(ref _selectedCategory, value)) FilterObligations(); }
        }

        private int? _selectedClientId;
        public int? SelectedClientId
        {
            get => _selectedClientId;
            set { if (SetProperty(ref _selectedClientId, value)) FilterObligations(); }
        }

        private Obligation? _selectedObligation;
        public Obligation? SelectedObligation
        {
            get => _selectedObligation;
            set
            {
                if (SetProperty(ref _selectedObligation, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string[] Categories { get; } = { "Όλες", "ΦΠΑ", "Ε3", "ΦΜΥ", "Άλλο" };

        public ICommand AddCommand { get; }
        public ICommand EditCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand ToggleStatusCommand { get; }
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

        private void LoadObligations()
        {
            Obligations.Clear();
            foreach (var o in _obligations.GetAllObligations())
            {
                Obligations.Add(o);
            }
            FilterObligations();
        }

        private void FilterObligations()
        {
            FilteredObligations.Clear();
            var filtered = Obligations.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filtered = filtered.Where(o =>
                    o.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    (o.Client != null && o.Client.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)));
            }

            if (SelectedCategory != "Όλες")
            {
                filtered = filtered.Where(o => o.Category == SelectedCategory);
            }

            if (SelectedClientId.HasValue && SelectedClientId.Value > 0)
            {
                filtered = filtered.Where(o => o.ClientId == SelectedClientId.Value);
            }

            foreach (var o in filtered.OrderBy(o => o.DueDate))
            {
                FilteredObligations.Add(o);
            }
        }

        private void OpenObligationDialog(Obligation? obligation)
        {
            var dialog = new ObligationDialog(obligation);
            if (dialog.ShowDialog() == true)
            {
                LoadObligations();
            }
        }

        private void ExecuteEdit(object? parameter)
        {
            if (SelectedObligation != null)
            {
                OpenObligationDialog(SelectedObligation);
            }
        }

        private void ExecuteDelete(object? parameter)
        {
            if (SelectedObligation == null) return;

            if (_dialog.Confirm($"Είστε σίγουροι ότι θέλετε να διαγράψετε την υποχρέωση '{SelectedObligation.Title}';",
                    "Επιβεβαίωση διαγραφής"))
            {
                if (_obligations.DeleteObligation(SelectedObligation.Id))
                {
                    LoadObligations();
                }
                else
                {
                    _dialog.ShowError("Σφάλμα κατά τη διαγραφή");
                }
            }
        }

        private void ExecuteToggleStatus(object? parameter)
        {
            if (SelectedObligation == null) return;
            var newStatus = SelectedObligation.Status == "pending" ? "completed" : "pending";
            if (_obligations.UpdateStatus(SelectedObligation.Id, newStatus))
            {
                LoadObligations();
            }
        }
    }
}
