using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

public interface ISolutionFinder
{
    string[] Find(VectorStoreConfig config);
}
