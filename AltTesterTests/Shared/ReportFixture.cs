using AltTesterTests.Shared;

// NOTE: keep this namespace as "AltTesterTests" (not "AltTesterTests.Shared"), even though the file lives in Shared/.
// A SetUpFixture only applies to tests in its own namespace and below, and the test fixtures are in AltTesterTests.
namespace AltTesterTests
{
    /// <summary>
    /// Namespace-level fixture: its OneTimeTearDown runs once, after the last test of the run,
    /// and writes TestResults/AltTester_&lt;start time&gt;.html for exactly that run.
    /// </summary>
    [SetUpFixture]
    public class ReportFixture
    {
        [OneTimeTearDown]
        public void WriteReport()
        {
            try
            {
                var path = TestRunReport.Write();
                if (path != null)
                    TestContext.Progress.WriteLine($"[TestResultsReport] Report created: {path}");
            }
            catch (Exception e)
            {
                // A reporting problem must never fail the test run.
                TestContext.Progress.WriteLine($"[TestResultsReport] Could not create report: {e.Message}");
            }
        }
    }
}
