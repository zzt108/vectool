namespace VecTool.Studio.ViewModels.RecentFiles;

/// <summary>An entry of the project filter; <see cref="All"/> (no name) shows every row.</summary>
public sealed record ProjectFilterOption(string? Name, string Display)
{
    public static ProjectFilterOption All { get; } = new(null, "All projects");

    public static ProjectFilterOption For(string name) => new(name, name);

    public override string ToString() => Display;
}
