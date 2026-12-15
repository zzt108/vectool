using VecTool.Configuration;

namespace VecTool.Studio.ViewModels.Seams;

public interface IProfileStore
{
    Dictionary<string, VectorStoreConfig> LoadAll();

    /// <summary>Saves all profiles; throws on failure.</summary>
    void SaveAll(Dictionary<string, VectorStoreConfig> profiles);

    VectorStoreConfig CreateDefault();
}
