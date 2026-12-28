using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using NUnit.Framework.Interfaces;

// Collects the result of every test as it finishes (ITestAction applied to the whole assembly).
// ReportFixture (SetUpFixture) writes the HTML report once the last test is done.
[assembly: AltTesterTests.Shared.CollectTestResult]

namespace AltTesterTests.Shared
{
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class CollectTestResultAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;

        public void BeforeTest(ITest test) => TestRunReport.TestStarted(test);

        public void AfterTest(ITest test) => TestRunReport.TestFinished(test);
    }

    public static class TestRunReport
    {
        private sealed record Entry(string Fixture, string Name, string FullName, string Status, double Seconds, string Message, string Stack);

        private static readonly object Lock = new();
        private static readonly Dictionary<string, Stopwatch> Timers = new();
        private static readonly List<Entry> Entries = [];
        private static DateTime _startUtc;

        public static void TestStarted(ITest test)
        {
            lock (Lock)
            {
                if (_startUtc == default) _startUtc = DateTime.UtcNow;
                Timers[test.Id] = Stopwatch.StartNew();
            }
        }

        public static void TestFinished(ITest test)
        {
            var result = TestContext.CurrentContext.Result;
            lock (Lock)
            {
                var seconds = Timers.Remove(test.Id, out var timer) ? timer.Elapsed.TotalSeconds : 0;
                var fixture = (test.ClassName ?? "Unknown").Split('.').Last();
                Entries.Add(new Entry(fixture, test.Name, test.FullName, StatusOf(result.Outcome.Status),
                    seconds, result.Message ?? "", result.StackTrace ?? ""));
            }
        }

        /// <summary>Writes the report for the run that just finished and returns its path (null if nothing ran).</summary>
        public static string? Write()
        {
            lock (Lock)
            {
                if (Entries.Count == 0) return null;

                var endUtc = DateTime.UtcNow;
                var folderName = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "TestResults"));
                Directory.CreateDirectory(folderName);
                var pathName = Path.Combine(folderName, $"AltTester_{_startUtc:yyyy-MM-dd_HH-mm-ss}.html");
                var html = Render(endUtc);
                File.WriteAllText(pathName, html, new UTF8Encoding(false));
                
                // Fixed name so Jenkins can publish the report
                File.WriteAllText(Path.Combine(folderName, "AltTester_jenkins.html"), html, new UTF8Encoding(false));
                return pathName;
            }
        }

        private static string StatusOf(TestStatus s) => s switch
        {
            TestStatus.Passed => "Passed",
            TestStatus.Failed => "Failed",
            _ => "Skipped"
        };

        private static string Cls(string status) => status switch { "Passed" => "pass", "Failed" => "fail", _ => "skip" };

        private static string Esc(string? s) => WebUtility.HtmlEncode(s ?? "");

        private static string FindProjectRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) && Directory.Exists(Path.Combine(dir.FullName, "ProjectSettings")))
                    return dir.FullName;
            return TestContext.CurrentContext.WorkDirectory;
        }

        private static string Render(DateTime endUtc)
        {
            var passed = Entries.Count(e => e.Status == "Passed");
            var failed = Entries.Count(e => e.Status == "Failed");
            var skipped = Entries.Count - passed - failed;
            var overall = failed > 0 ? "Failed" : "Passed";
            var total = (endUtc - _startUtc).TotalSeconds;
            const string fmt = "yyyy-MM-dd HH:mm:ss'Z'";

            var sb = new StringBuilder();
            sb.Append($$"""
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>3dShooter AltTester Results</title>
<style>
  :root { --bg:#f6f7f9; --card:#fff; --text:#1c2128; --muted:#656d76; --pass:#1a7f37; --passbg:#dafbe1; --border:#d8dee4;
    --fail:#cf222e; --failbg:#ffebe9; --skip:#9a6700; --skipbg:#fff8c5; }
  @media (prefers-color-scheme: dark) {
    :root { --bg:#0d1117; --card:#161b22; --text:#e6edf3; --muted:#8b949e; --pass:#3fb950; --passbg:#12261e; --border:#30363d;
      --fail:#f85149; --failbg:#2d1214; --skip:#d29922; --skipbg:#2b2110; }
  }
  body { margin:0; padding:24px 16px; background:var(--bg); color:var(--text); font:15px/1.5 system-ui,Segoe UI,sans-serif; }
  main { max-width:860px; margin:0 auto; }
  h1 { margin:0 0 4px; font-size:24px; }
  .sub { color:var(--muted); margin-bottom:20px; }
  .badge { display:inline-block; padding:2px 10px; border-radius:12px; font-weight:600; font-size:13px; }
  .badge.pass { background:var(--passbg); color:var(--pass); }
  .badge.fail { background:var(--failbg); color:var(--fail); }
  .badge.skip { background:var(--skipbg); color:var(--skip); }
  .stats { display:grid; grid-template-columns:repeat(auto-fit,minmax(120px,1fr)); gap:12px; margin-bottom:24px; }
  .stat { background:var(--card); border:1px solid var(--border); border-radius:8px; padding:12px 16px; }
  .stat b { display:block; font-size:26px; }
  .stat span { color:var(--muted); font-size:13px; }
  .stat.pass { background:var(--passbg); } .stat.pass b { color:var(--pass); }
  .stat.fail { background:var(--failbg); } .stat.fail b { color:var(--fail); }
  .stat.skip { background:var(--skipbg); } .stat.skip b { color:var(--skip); }
  section { background:var(--card); border:1px solid var(--border); border-radius:8px; margin-bottom:16px; overflow:hidden; }
  section.pass { background:var(--passbg); }
  section.fail { background:var(--failbg); }
  section.skip { background:var(--skipbg); }
  section h2 { margin:0; padding:12px 16px; font-size:16px; border-bottom:1px solid var(--border); }
  details.test { border-bottom:1px solid var(--border); }
  details.test:last-child { border-bottom:0; }
  details.test > summary { display:flex; justify-content:space-between; align-items:center; gap:12px; padding:12px 16px; cursor:pointer; list-style:none; }
  details.test > summary::-webkit-details-marker { display:none; }
  details.test > summary::before { content:'\25B8'; color:var(--muted); margin-right:8px; }
  details.test[open] > summary::before { content:'\25BE'; }
  details.test > summary .left { flex:1; min-width:0; }
  details.test > summary:hover { background:rgba(128,128,128,.12); }
  .body { padding:0 16px 12px 36px; }
  .name { font-weight:600; }
  .full { color:var(--muted); font-size:12px; word-break:break-all; }
  .dur { color:var(--muted); white-space:nowrap; }
  dl { margin:0; padding:12px 16px; display:grid; grid-template-columns:max-content 1fr; gap:4px 16px; }
  dt { color:var(--muted); } dd { margin:0; word-break:break-all; }
  pre { margin:0; padding:12px 16px; white-space:pre-wrap; font-size:13px; color:var(--muted); }
  pre.err { color:var(--fail); padding:8px 0 0; }
</style>
</head>
<body>
<main>
  <h1>3dShooter AltTester Results <span class="badge {{Cls(overall)}}">{{overall}}</span></h1>
  <div class="sub">{{Esc(typeof(TestRunReport).Assembly.GetName().Name)}}.dll &middot; {{_startUtc.ToString(fmt)}} &rarr; {{endUtc.ToString(fmt)}} ({{total:N2}} s)</div>

  <div class="stats">
    <div class="stat"><b>{{Entries.Count}}</b><span>Total</span></div>
    <div class="stat pass"><b>{{passed}}</b><span>Passed</span></div>
    <div class="stat fail"><b>{{failed}}</b><span>Failed</span></div>
    <div class="stat skip"><b>{{skipped}}</b><span>Skipped</span></div>
  </div>


""");

            foreach (var group in Entries.GroupBy(e => e.Fixture))
            {
                var status = group.Any(e => e.Status == "Failed") ? "Failed"
                    : group.All(e => e.Status == "Passed") ? "Passed" : "Skipped";
                sb.Append($"  <section class=\"{Cls(status)}\">\n    <h2>{Esc(group.Key)} <span class=\"badge {Cls(status)}\">{status}</span></h2>\n");
                foreach (var e in group)
                {
                    // Failed tests are expanded by default so the error is visible right away.
                    var open = e.Status == "Failed" ? " open" : "";
                    sb.Append($"    <details class=\"test\"{open}>\n      <summary><span class=\"left name\">{Esc(e.Name)}</span><span><span class=\"badge {Cls(e.Status)}\">{e.Status}</span> <span class=\"dur\">{e.Seconds:N2} s</span></span></summary>\n");
                    sb.Append($"      <div class=\"body\"><div class=\"full\">{Esc(e.FullName)}</div>");
                    if (e.Status != "Passed" && (e.Message.Length > 0 || e.Stack.Length > 0))
                        sb.Append($"<pre class=\"err\">{Esc(e.Message)}\n{Esc(e.Stack)}</pre>");
                    sb.Append("</div>\n    </details>\n");
                }
                sb.Append("  </section>\n\n");
            }

            sb.Append($$"""
  <section>
    <h2>Run details</h2>
    <dl>
      <dt>Framework</dt><dd>NUnit {{Esc(typeof(TestAttribute).Assembly.GetName().Version?.ToString())}} ({{Esc(RuntimeInformation.FrameworkDescription)}})</dd>
      <dt>Assembly</dt><dd>{{Esc(typeof(TestRunReport).Assembly.Location)}}</dd>
    </dl>
  </section>
</main>
</body>
</html>

""");
            return sb.ToString();
        }
    }
}
