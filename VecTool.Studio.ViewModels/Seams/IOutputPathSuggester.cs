using VecTool.Configuration;
using VecTool.RecentFiles;

namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Builds the suggested output path of a generated file: <c>{profile}_{branch}</c> under the Generated folder.</summary>
public interface IOutputPathSuggester
{
    /// <param name="suffix">Appended to the base name, e.g. <c>_lean</c>; pass <c>""</c> for none.</param>
    Task<string> SuggestAsync(string profileName, VectorStoreConfig config, RecentFileType fileType, string suffix);

    /// <summary>Raw current branch of the profile's repo, or <c>unknown</c> when there is none.</summary>
    Task<string> GetBranchNameAsync(VectorStoreConfig config);
}
