using VecTool.Configuration;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Wraps the <see cref="VectorStoreConfig"/> static persistence; saving throws on failure.</summary>
public sealed class ProfileStore : IProfileStore
{
    public Dictionary<string, VectorStoreConfig> LoadAll() => VectorStoreConfig.LoadAll();

    public void SaveAll(Dictionary<string, VectorStoreConfig> profiles) => VectorStoreConfig.SaveAllOrThrow(profiles);

    public VectorStoreConfig CreateDefault() => VectorStoreConfig.FromAppConfig();
}
