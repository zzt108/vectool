using NUnit.Framework;
using Shouldly;
using VecTool.Handlers;

namespace UnitTests.Handlers
{
    [TestFixture]
    public class RepomixTokenParserTests
    {
        [Test]
        public void RawAnsiLine_IsParsed()
        {
            const string line = "\u001b[37m Total Tokens:\u001b[39m \u001b[37m429\u001b[39m tokens";

            RepomixHandler.ParseTotalTokens(line).ShouldBe(429);
        }

        [Test]
        public void ThousandsSeparator_IsDropped()
        {
            RepomixHandler.ParseTotalTokens("Total Tokens: 12,345 tokens").ShouldBe(12345);
        }

        [TestCase("Total Tokens: 48\u00A0084 tokens", 48084)]   // measured: Repomix 1.8.0 prints a no-break space
        [TestCase("Total Tokens: 48\u00C2\u00A0084 tokens", 48084)]  // UTF-8 NBSP decoded as Latin-1/1252
        [TestCase("Total Tokens: 48\u252C\u00E1084 tokens", 48084)]  // UTF-8 NBSP decoded as code page 437/850
        [TestCase("Total Tokens: 987 (2 files)", 987)]
        [TestCase("Total Tokens: 1\u202F234\u202F567 tokens", 1234567)]
        [TestCase("Total Tokens: 48 084 tokens\n  Total Chars: 248 570 chars", 48084)]
        public void SpaceSeparators_AreDropped(string line, int expected)
        {
            RepomixHandler.ParseTotalTokens(line).ShouldBe(expected);
        }

        [Test]
        public void NoSuffix_IsParsed()
        {
            RepomixHandler.ParseTotalTokens("Total Tokens: 987").ShouldBe(987);
        }

        [TestCase("Total Files: 3 files")]
        [TestCase("")]
        [TestCase(null)]
        public void MissingLineOrEmptyInput_ReturnsNull(string? stdout)
        {
            RepomixHandler.ParseTotalTokens(stdout).ShouldBeNull();
        }
    }
}
