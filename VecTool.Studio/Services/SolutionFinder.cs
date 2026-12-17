using VecTool.Configuration;
using VecTool.Core.Helpers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Wraps the static <c>Configuration.FindSolutionFiles</c>.</summary>
public sealed class SolutionFinder : ISolutionFinder
{
    public string[] Find(VectorStoreConfig config) => VecTool.Core.Helpers.Configuration.FindSolutionFiles(config);

    public bool Exists(string path) => File.Exists(path);
}
