using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;
using Shouldly;
using VecTool.Studio.ViewModels.Seams;
using VecTool.Studio.ViewModels.Startup;

namespace VecTool.Studio.Tests.Startup;

[TestFixture]
public class InstanceGateTests
{
    private IInstanceLock _lock = null!;
    private IRunningInstanceActivator _activator = null!;
    private InstanceGate _gate = null!;

    [SetUp]
    public void SetUp()
    {
        _lock = Substitute.For<IInstanceLock>();
        _activator = Substitute.For<IRunningInstanceActivator>();
        _gate = new InstanceGate(_lock, _activator);
    }

    [Test]
    public void ActivatorThrowing_StillReturnsFalseAndDoesNotPropagate()
    {
        _lock.TryAcquire().Returns(false);
        _activator.When(a => a.ActivateExisting()).Throw(new InvalidOperationException("boom"));

        _gate.ShouldRun().ShouldBeFalse();
    }

    [Test]
    public void FirstInstance_AcquiresOnceAndNeverActivates()
    {
        _lock.TryAcquire().Returns(true);

        _gate.ShouldRun().ShouldBeTrue();

        _lock.Received(1).TryAcquire();
        _activator.DidNotReceive().ActivateExisting();
    }
}
