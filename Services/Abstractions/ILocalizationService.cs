using System.Collections.Generic;
using System.ComponentModel;

namespace Kronos.Services.Abstractions
{
    public enum AppLanguage
    {
        El,
        En
    }

    /// <summary>
    /// Localization service με runtime language switching.
    /// Χρησιμοποιείται από XAML μέσω <c>TrExtension</c> markup extension.
    /// </summary>
    public interface ILocalizationService : INotifyPropertyChanged
    {
        AppLanguage CurrentLanguage { get; }

        /// <summary>Όλες οι διαθέσιμες γλώσσες (για το Settings UI).</summary>
        IReadOnlyList<AppLanguage> SupportedLanguages { get; }

        /// <summary>Indexer για XAML bindings: <c>{Binding [Menu.Dashboard], Source={x:Static ...}}</c>.</summary>
        string this[string key] { get; }

        /// <summary>Lookup με fallback στη default γλώσσα (EL) και τελικά στο key.</summary>
        string Get(string key);

        /// <summary>Format με παραμέτρους (<see cref="string.Format(string, object?[])"/>).</summary>
        string Format(string key, params object?[] args);

        /// <summary>Αλλαγή γλώσσας runtime. Εκπέμπει PropertyChanged σε όλα τα keys.</summary>
        void SetLanguage(AppLanguage language);

        /// <summary>Αρχικοποίηση από persisted preference ή config default.</summary>
        void InitializeFromSettings(string defaultLanguageFromConfig);
    }
}
