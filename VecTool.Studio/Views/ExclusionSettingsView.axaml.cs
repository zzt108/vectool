using Avalonia.Controls;

namespace VecTool.Studio.Views;

/// <summary>Settings tab: presets, extra exclusions, effective preview, <c>.vtignore</c> buttons. All logic is in the ViewModel.</summary>
public partial class ExclusionSettingsView : UserControl
{
    public ExclusionSettingsView() => InitializeComponent();

    private void InitializeComponent() => Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
}
