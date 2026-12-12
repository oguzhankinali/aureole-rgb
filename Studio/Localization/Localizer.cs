using System.ComponentModel;
using System.Globalization;

namespace Biostar.Studio.Localization;

/// <summary>
/// Looks up interface text for the current language. English is the fallback, so a missing
/// translation shows English text instead of a blank label. Bindings use the indexer, which
/// refreshes every label at once when the language changes.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    public static Localizer Instance { get; } = new();

    private IReadOnlyDictionary<string, string> texts = EnglishTexts.All;

    private Localizer()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The active language code, "en" or "tr".</summary>
    public string Language { get; private set; } = "en";

    public string this[string key] => Find(texts, key) ?? Find(EnglishTexts.All, key) ?? key;

    /// <summary>The language to use for a stored setting; an empty setting follows the Windows language.</summary>
    public static string Resolve(string setting) =>
        setting is "en" or "tr" ? setting
        : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr"
        : "en";

    public void SetLanguage(string code)
    {
        if (code == Language) return;

        Language = code;
        texts = code == "tr" ? TurkishTexts.All : EnglishTexts.All;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
    }

    public string Format(string key, params object[] arguments) => string.Format(CultureInfo.CurrentCulture, this[key], arguments);

    /// <summary>Translates a message written in English by lower layers; unknown messages stay as they are.</summary>
    public string Translate(string english) => Find(texts, english) ?? english;

    private static string? Find(IReadOnlyDictionary<string, string> source, string key) =>
        source.TryGetValue(key, out var value) ? value : null;
}
