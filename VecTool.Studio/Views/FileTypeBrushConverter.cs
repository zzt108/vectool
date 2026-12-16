using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using VecTool.RecentFiles;

namespace VecTool.Studio.Views;

/// <summary><see cref="RecentFileType"/> to the row colour of the WinForms list (RecentFilesPanel.DataBinding.cs).</summary>
public sealed class FileTypeBrushConverter : IValueConverter
{
    public static readonly FileTypeBrushConverter Instance = new();

    public static IBrush ToBrush(RecentFileType type) => type switch
    {
        RecentFileType.Plan => Brushes.Goldenrod,
        RecentFileType.Guide => Brushes.SteelBlue,
        RecentFileType.Git_Md => Brushes.OrangeRed,
        RecentFileType.TestResults_Md => Brushes.MediumSeaGreen,
        RecentFileType.Codebase_Md => Brushes.MediumPurple,
        RecentFileType.Codebase_Docx => Brushes.LightSkyBlue,
        RecentFileType.Codebase_Pdf => Brushes.LightCoral,
        RecentFileType.Repomix_Xml => Brushes.DeepSkyBlue,
        _ => Brushes.Gainsboro,
    };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is RecentFileType type ? ToBrush(type) : Brushes.Gainsboro;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
