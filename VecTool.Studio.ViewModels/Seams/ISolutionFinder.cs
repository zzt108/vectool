using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

public interface ISolutionFinder
{
    string[] Find(VectorStoreConfig config);

    /// <summary>True when the file exists (seam so "remembered solution still there" is testable).</summary>
    bool Exists(string path);
}
