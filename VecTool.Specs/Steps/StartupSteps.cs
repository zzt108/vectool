using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Reqnroll;
using Shouldly;
using VecTool.Studio.ViewModels.Seams;
using VecTool.Studio.ViewModels.Startup;

namespace SpecCatalog
{
    [Binding]
    public sealed class StartupSteps
    {
        private readonly IInstanceLock _lock = Substitute.For<IInstanceLock>();
        private readonly IRunningInstanceActivator _activator = Substitute.For<IRunningInstanceActivator>();
        private bool _appStarts;

        [Given("no other Studio instance runs")]
        public void GivenNoOtherInstance() => _lock.TryAcquire().Returns(true);

        [Given("another Studio instance runs")]
        public void GivenAnotherInstance() => _lock.TryAcquire().Returns(false);

        [Given("the instance lock fails with an error")]
        public void GivenLockFails() => _lock.TryAcquire().Throws(new InvalidOperationException("lock failed"));

        [When("Studio starts")]
        public void WhenStudioStarts() => _appStarts = new InstanceGate(_lock, _activator).ShouldRun();

        [Then("the app starts")]
        public void ThenAppStarts() => _appStarts.ShouldBeTrue();

        [Then("the app starts and no window is activated")]
        public void ThenAppStartsNoActivation()
        {
            _appStarts.ShouldBeTrue();
            _activator.DidNotReceive().ActivateExisting();
        }

        [Then("the running window is activated and the app does not start")]
        public void ThenActivatedNoStart()
        {
            _appStarts.ShouldBeFalse();
            _activator.Received(1).ActivateExisting();
        }
    }
}
