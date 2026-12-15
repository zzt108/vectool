namespace VecTool.Studio.ViewModels.Seams;

/// <summary>A file type filter for a picker, e.g. <c>("Markdown files", ["*.md"])</c>.</summary>
public sealed record FileFilter(string Name, IReadOnlyList<string> Patterns);
