using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VecTool.Studio.Views;

/// <summary>Modal message box: OK only, or Yes/No when created with <c>confirm: true</c>.</summary>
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

    public MessageDialog(string title, string message, bool confirm) : this(title, message)
    {
        if (confirm)
        {
            OkButton.Content = "Yes";
            NoButton.IsVisible = true;
        }
    }

    /// <summary>True when the user pressed the OK/Yes button.</summary>
    public bool Confirmed { get; private set; }

    private void OnOkClick(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close();
    }

    private void OnNoClick(object? sender, RoutedEventArgs e) => Close();
}
