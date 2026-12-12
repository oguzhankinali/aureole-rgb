using System.Windows.Data;
using System.Windows.Markup;

namespace Biostar.Studio.Localization;

/// <summary>XAML shortcut: Text="{loc:T speed}" binds to the translated text and follows language changes.</summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{key}]") { Source = Localizer.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
