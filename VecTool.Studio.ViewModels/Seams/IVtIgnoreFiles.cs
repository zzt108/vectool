namespace VecTool.Studio.ViewModels.Seams;

/// <summary>The <c>.vtignore</c> file of a project folder.</summary>
public interface IVtIgnoreFiles
{
    string PathFor(string folder);

    bool Exists(string folder);

    /// <summary>Creates the file with a header comment only. Throws when the folder cannot be written.</summary>
    void Create(string folder);
}
