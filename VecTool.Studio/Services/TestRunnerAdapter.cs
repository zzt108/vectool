using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary>Wraps <see cref="TestRunnerHandler"/>, which does not call WorkStart/WorkFinish itself.</summary>
public sealed class TestRunnerAdapter : ITestRunner
{
    private readonly TestRunnerHandler _handler;
    private readonly IUserInterface _ui;
    private readonly IReadOnlyList<string> _folders;

    public TestRunnerAdapter(TestRunnerHandler handler, IUserInterface ui, VectorStoreConfig config)
    {
        _handler = handler;
        _ui = ui;
        _folders = config.FolderPaths;
    }

    public async Task<string?> RunAsync(CancellationToken ct)
    {
        _ui.WorkStart("Running unit tests...", _folders);
        try
        {
            return await _handler.RunTestsAsync(ct).ConfigureAwait(true);
        }
        finally
        {
            _ui.WorkFinish();
        }
    }
}
