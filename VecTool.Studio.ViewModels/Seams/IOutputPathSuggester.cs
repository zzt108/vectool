using VecTool.Configuration;
using VecTool.RecentFiles;

namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Builds the suggested output path of a generated file: <c>{profile}_{branch}</c> under the Generated folder.</summary>
public interface IOutputPathSuggester
{
    Task<string> SuggestAsync(string profileName, VectorStoreConfig config, RecentFileType fileType);
}
