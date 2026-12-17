using VecTool.Configuration;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>The profiles file for the Studio UI: migrates old schemas on load; saving throws on failure.</summary>
public sealed class ProfileStore : IProfileStore
{
    private readonly ProfileFile _file;

    public ProfileStore(ProfileFile? file = null) => _file = file ?? new ProfileFile();

    public Dictionary<string, VectorStoreConfig> LoadAll() => _file.LoadAll();

    public void SaveAll(Dictionary<string, VectorStoreConfig> profiles) => _file.SaveAll(profiles);

    public VectorStoreConfig CreateDefault() => VectorStoreConfig.CreateEmptyProfile();
}
