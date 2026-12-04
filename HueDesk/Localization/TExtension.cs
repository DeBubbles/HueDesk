using System.Windows.Data;
using System.Windows.Markup;

namespace HueDesk.Localization;

/// <summary>Vertaalde tekst in XAML die meewisselt met de taal: Text="{l:T rooms}".</summary>
[MarkupExtensionReturnType(typeof(object))]
public class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
        return binding.ProvideValue(serviceProvider);
    }
}
