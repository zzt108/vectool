using NUnit.Framework;
using Shouldly;
using VecTool.Handlers;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class HandoffResourcesTests
    {
        [Test]
        public void HandoffInstructions_LoadAndAreNotEmpty()
            => HandoffResources.HandoffInstructions.ShouldNotBeNullOrWhiteSpace();

        [Test]
        public void OverviewInstructions_LoadAndAreNotEmpty()
            => HandoffResources.OverviewInstructions.ShouldNotBeNullOrWhiteSpace();
    }
}
