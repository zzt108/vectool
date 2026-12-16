using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests.Fakes;

/// <summary>Runs posted actions at once, or queues them when <see cref="Immediate"/> is false.</summary>
internal sealed class FakeUiDispatcher : IUiDispatcher
{
    private readonly Queue<Action> _queue = new();

    public bool Immediate { get; set; } = true;

    public int PostCount { get; private set; }

    public void Post(Action action)
    {
        PostCount++;
        if (Immediate)
        {
            action();
        }
        else
        {
            _queue.Enqueue(action);
        }
    }

    public void RunAll()
    {
        while (_queue.TryDequeue(out var action))
        {
            action();
        }
    }
}
