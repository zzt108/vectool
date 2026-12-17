using NLog;
using Reqnroll;

namespace SpecCatalog
{
    /// <summary>
    /// Project-owned. LogCtx's NLog.config needs the Seq target, which is not loaded in the specs run;
    /// a plain console target keeps the production loggers quiet and working.
    /// </summary>
    [Binding]
    public static class TestRunHooks
    {
        [BeforeTestRun]
        public static void ConfigureLogging() =>
            LogManager.Setup().LoadConfiguration(b => b.ForLogger(NLog.LogLevel.Warn).WriteToConsole());
    }
}
