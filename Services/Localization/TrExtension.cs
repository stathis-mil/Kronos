using System;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Localization
{
    /// <summary>
    /// XAML markup extension για localized strings.
    ///
    /// <code>
    ///   xmlns:loc="clr-namespace:Kronos.Services.Localization"
    ///   &lt;TextBlock Text="{loc:Tr Menu.Dashboard}"/&gt;
    /// </code>
    ///
    /// Επιστρέφει ένα <see cref="Binding"/> στον static <c>LocalizationHost</c>
    /// ώστε τα texts να ανανεώνονται όταν αλλάξει runtime η γλώσσα.
    /// </summary>
    [MarkupExtensionReturnType(typeof(object))]
    public sealed class TrExtension : MarkupExtension
    {
        [ConstructorArgument("key")]
        public string Key { get; set; } = string.Empty;

        public TrExtension() { }
        public TrExtension(string key) { Key = key; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            var binding = new Binding($"[{Key}]")
            {
                Source = LocalizationHost.Instance,
                Mode   = BindingMode.OneWay,
            };
            return binding.ProvideValue(serviceProvider);
        }
    }

    /// <summary>
    /// Static holder του τρέχοντος <see cref="ILocalizationService"/>.
    /// Χρησιμοποιείται από το <see cref="TrExtension"/> ως Binding source,
    /// επειδή τα XAML markup extensions δεν μπορούν να χρησιμοποιήσουν το
    /// Microsoft DI container άμεσα.
    ///
    /// Αρχικοποιείται στο <c>App.OnStartup</c> (μετά τη δημιουργία του host).
    /// </summary>
    public sealed class LocalizationHost : INotifyPropertyChanged
    {
        public static LocalizationHost Instance { get; } = new();
        private LocalizationHost() { }

        private ILocalizationService? _service;
        public ILocalizationService? Service
        {
            get => _service;
            set
            {
                if (_service is not null)
                    _service.PropertyChanged -= OnServiceChanged;

                _service = value;

                if (_service is not null)
                    _service.PropertyChanged += OnServiceChanged;

                OnPropertyChanged(string.Empty);
                OnPropertyChanged("Item[]");
            }
        }

        public string this[string key] => _service?.Get(key) ?? $"[{key}]";

        private void OnServiceChanged(object? sender, PropertyChangedEventArgs e)
        {
            // Προωθούμε τις ενημερώσεις του εσωτερικού service στο indexer του host
            OnPropertyChanged(string.Empty);
            OnPropertyChanged("Item[]");
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
