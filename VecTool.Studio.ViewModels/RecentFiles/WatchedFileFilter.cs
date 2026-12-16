using System.IO.Enumeration;

namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>Decides by file name whether a file in a watched folder is listed.</summary>
public sealed class WatchedFileFilter
{
    public const string DefaultPatterns = "*.md;*.xml";

    private static readonly string[] TempPrefixes = { "~$", ".~" };
    private static readonly string[] TempExtensions = { ".tmp", ".temp", ".swp" };

    private readonly string[] _patterns;

    public WatchedFileFilter(string? patterns)
    {
        _patterns = Split(patterns);
        if (_patterns.Length == 0)
        {
            _patterns = Split(DefaultPatterns);
        }
    }

    public bool Matches(string path)
    {
        var name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(name)
            || TempPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
            || TempExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return _patterns.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true));
    }

    private static string[] Split(string? patterns) =>
        (patterns ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
