using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VecTool.Studio.Views;

/// <summary>Modal message box (message and OK only; Yes/No arrives in S2).</summary>
public partial class MessageDialog : Window
{
    public MessageDialog()
    {
        InitializeComponent();
    }

    public MessageDialog(string title, string message) : this()
    {
        Title = title;
        MessageText.Text = message;
    }

    private void OnOkClick(object? sender, RoutedEventArgs e) => Close();
}
