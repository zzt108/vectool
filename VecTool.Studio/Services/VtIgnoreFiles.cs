using VecTool.Configuration;
using System.Text;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>The <c>.vtignore</c> file in a project folder (gitignore syntax, read by the exports).</summary>
public sealed class VtIgnoreFiles : IVtIgnoreFiles
{
    private const string FileName = VtIgnore.FileName;

    private const string Header =
        "# VecTool: extra exclusions for this folder (gitignore syntax), used on top of .gitignore.\n" +
        "# Example: docs-old/\n";

    public string PathFor(string folder) => Path.Combine(folder, FileName);

    public bool Exists(string folder) => File.Exists(PathFor(folder));

    public void Create(string folder)
    {
        // CreateNew: never overwrites a file that appeared in the meantime.
        using var stream = new FileStream(PathFor(folder), FileMode.CreateNew, FileAccess.Write);
        stream.Write(new UTF8Encoding(false).GetBytes(Header));
    }
}
