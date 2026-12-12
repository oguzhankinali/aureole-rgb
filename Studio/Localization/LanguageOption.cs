namespace Aureole.Studio.Localization;

/// <summary>A language in the settings drop-down. Names are written in their own language.</summary>
public sealed record LanguageOption(string Code, string Name)
{
    public static IReadOnlyList<LanguageOption> All { get; } = [new("en", "English"), new("tr", "Türkçe")];
}
