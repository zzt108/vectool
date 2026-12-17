using NUnit.Framework;
using Shouldly;
using VecTool.Configuration;

namespace UnitTests.Configuration
{
    [TestFixture]
    public class ExclusionPatternsTests
    {
        [TestCase("  bin ", "bin")]
        [TestCase("obj", "obj")]
        [TestCase("", null)]
        [TestCase("   ", null)]
        [TestCase(null, null)]
        public void Normalize_TrimsAndMapsBlankToNull(string? raw, string? expected) =>
            ExclusionPatterns.Normalize(raw).ShouldBe(expected);

        [Test]
        public void Comparer_IsCaseInsensitive() =>
            ExclusionPatterns.Comparer.Equals("Bin", "bIN").ShouldBeTrue();
    }
}
