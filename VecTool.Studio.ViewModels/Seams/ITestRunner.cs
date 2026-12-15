namespace VecTool.Studio.ViewModels.Seams;

/// <summary>Runs the tests of one solution; per-call arguments are bound by <see cref="IHandlerFactory.CreateTestRunner"/>.</summary>
public interface ITestRunner
{
    Task<string?> RunAsync(CancellationToken ct);
}
