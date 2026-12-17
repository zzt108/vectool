using VecTool.Core.Configuration;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary><see cref="IRecentFilesLayoutStore"/> over <c>uiState.json</c> (next to <c>vectorStoreFolders.json</c>).</summary>
public sealed class UiStateLayoutStore : IRecentFilesLayoutStore
{
    public IReadOnlyDictionary<string, int> LoadColumnWidths() => UiStateConfig.Load().RecentFilesColumnWidths;

    public void SaveColumnWidths(IReadOnlyDictionary<string, int> widths) => UiStateConfig.SaveColumnWidths(widths);
}
