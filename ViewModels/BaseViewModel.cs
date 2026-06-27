using CommunityToolkit.Mvvm.ComponentModel;

namespace Kronos.ViewModels
{
    /// <summary>
    /// Κοινή βάση όλων των ViewModels. Χρησιμοποιεί τον <see cref="ObservableObject"/>
    /// του CommunityToolkit.Mvvm για να παρέχει έτοιμη INotifyPropertyChanged/Changing
    /// υλοποίηση, <c>SetProperty</c> helpers, και source-generator υποστήριξη για
    /// <c>[ObservableProperty]</c> / <c>[RelayCommand]</c> attributes σε partial classes.
    /// </summary>
    public abstract class BaseViewModel : ObservableObject
    {
        private bool _isBusy;

        /// <summary>
        /// Κοινή προεπιλογή για progress indicators. Οι ViewModels που τρέχουν
        /// μεγάλες (π.χ. async) εργασίες θέτουν το flag ώστε το UI να δείξει spinner.
        /// </summary>
        public bool IsBusy
        {
            get => _isBusy;
            set => SetProperty(ref _isBusy, value);
        }
    }
}
