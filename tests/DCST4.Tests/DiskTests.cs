using DCST4.Core.Disk;
using DCST4.Core.Network;
using DCST4.Core.Performance;
using DCST4.Core.Reporting;
using DCST4.Core.TestData;
using DCST4.Core.Testing;
using DCST4.Core.Testing.Cases;
using FellowOakDicom;
using FellowOakDicom.Network;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DCST4.Tests
{
    /// <summary>1.14.0: disk-wall, the disk wall that load tests are read against, and the warning for tests that need a store test.</summary>
    internal static class DiskTests
    {
        private const int DiskPort = 41222;
        private const string Root = "1.2.826.0.1.3680043.10.999";

        private static string _temp;
        private static Action<string, bool, string> _check;

        public static async Task Run(string temp, Action<string, bool, string> check)
        {
            _temp = temp;
            _check = check;

            TestSettingsAndWall();
            await TestProbe();
            TestMissingStoreTest();
            using (DicomServerFactory.Create<MockStorageScp>(DiskPort))
            {
                await TestLoadAgainstWall();
                await TestCli();
            }
            Scp.Reset();
        }

        private static void Check(string name, bool ok, string detail = null) => _check(name, ok, detail);

        /// <summary>Tiny, so that the whole probe takes a second or two.</summary>
        private static DiskProbeSettings Tiny(string folder) => new DiskProbeSettings
        {
            Folder = folder, SequentialMegabytes = 8, SmallFiles = 20, SmallFileKilobytes = 16, FsyncCount = 20, RandomSeconds = 0.5,
        };

        private static TargetProfile Profile(DiskWall wall = null) => new TargetProfile
        {
            Name = "Mock",
            Endpoint = new DicomEndpoint { Host = "127.0.0.1", Port = DiskPort, CallingAe = "DCST4", CalledAe = "MOCKSCP" },
            Network = new NetworkOptions { ConnectionTimeoutSeconds = 5, AssociationTimeoutSeconds = 5, ResponseTimeoutSeconds = 10 },
            UidRoot = Root,
            DiskWall = wall,
        };

        private static LoadSettings Load() => new LoadSettings
        {
            MixOverride = new DataMix("ct64", "CT 64 x 64 for the tests", DicomTransferSyntax.ExplicitVRLittleEndian, new DataMixEntry("ct", 64, 64, 16)) { PoolPerEntry = 2 },
            Mix = "ct64", SampleEvery = 0, WarmUpSeconds = 0, Associations = 2, InstanceCount = 20,
        };

        private static async Task<TestRunReport> RunTests(string ids, TestRunOptions options, TargetProfile profile = null, CancellationToken token = default(CancellationToken))
        {
            var selected = TestCatalog.Select(ids, out var error);
            if (selected == null) throw new InvalidOperationException(error);
            return await new TestRunner().RunAsync(profile ?? Profile(), selected, token, TestPatientNaming.RegistrySwedishName, options);
        }

        /// <summary>A copy through the result file's JSON, as a saved run would be read back.</summary>
        private static TestRunReport Copy(TestRunReport report)
        {
            var path = Path.Combine(_temp, "disk-copy-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, ResultFileWriter.ToJson(report), new UTF8Encoding(false));
            return RunFile.Load(path);
        }

        private static bool LeftNothing(string folder) => Directory.GetDirectories(folder, "DCST4-disk-*").Length == 0;

        // ---------------------------------------------------------------- settings and the wall on fixed input

        private static void TestSettingsAndWall()
        {
            Console.WriteLine("\nDisk: settings and the disk wall");

            Check("Settings: no folder is refused", new DiskProbeSettings().Validate()?.Contains("folder") == true);
            Check("Settings: a relative folder is refused", new DiskProbeSettings { Folder = "relative" }.Validate()?.Contains("full path") == true);
            Check("Settings: the defaults with a folder are fine", new DiskProbeSettings { Folder = _temp }.Validate() == null);
            Check("Settings: 0 small files is refused", new DiskProbeSettings { Folder = _temp, SmallFiles = 0 }.Validate() != null);
            Check("Settings: 0 s of random writes is refused", new DiskProbeSettings { Folder = _temp, RandomSeconds = 0 }.Validate() != null);
            Check("Settings: the plan says how much and where", new DiskProbeSettings { Folder = @"D:\pacs" }.DescribePlan().Contains("1,024 MB") && new DiskProbeSettings { Folder = @"D:\pacs" }.DescribePlan().Contains(@"D:\pacs"),
                new DiskProbeSettings { Folder = @"D:\pacs" }.DescribePlan());
            Check("Settings: about 1,090 MB in all by default", Math.Abs(new DiskProbeSettings().TotalMegabytes - 1090.048) < 0.001, new DiskProbeSettings().TotalMegabytes.ToString());

            var wall = new DiskWall { MegabytesPerSecond = 100, FilesPerSecond = 400 };
            var summary = new LoadSummary { StoredPerSecond = 17, MegabytesPerSecond = 25 };
            Check("Wall: stored/s as a share of files/s", wall.PercentOfFiles(summary) == 4.3, wall.PercentOfFiles(summary)?.ToString());
            Check("Wall: MB/s as a share of MB/s", wall.PercentOfMegabytes(summary) == 25, wall.PercentOfMegabytes(summary)?.ToString());
            Check("Wall: no share where the wall is not known", new DiskWall { MegabytesPerSecond = 100 }.PercentOfFiles(summary) == null);
            Check("Wall: the share in words", wall.DescribeShare(summary) == "4.3 % of the files/s and 25 % of the MB/s of the disk wall", wall.DescribeShare(summary));
            Check("Wall: the values in words", wall.DescribeValues() == "100 MB/s, 400 files/s", wall.DescribeValues());
            Check("Wall: 0 and 0 is empty", new DiskWall().IsEmpty && !wall.IsEmpty);
            Check("Wall: a negative value is refused", new DiskWall { MegabytesPerSecond = -1 }.Validate() != null && wall.Validate() == null);

            var profile = Profile(new DiskWall { MegabytesPerSecond = -5 });
            Check("Profile: a negative wall makes the profile unusable", profile.Validate()?.Contains("disk wall") == true, profile.Validate());
            var path = Path.Combine(_temp, "disk-profile.json");
            Profile(new DiskWall { MegabytesPerSecond = 100, FilesPerSecond = 450, Note = "fio on the host" }).Save(path);
            var text = File.ReadAllText(path);
            var loaded = TargetProfile.Load(path);
            Check("Profile: the wall is saved as diskWall and read back", text.Contains("\"diskWall\"") && text.Contains("\"megabytesPerSecond\": 100") && loaded.DiskWall?.FilesPerSecond == 450 && loaded.DiskWall.Note == "fio on the host", text);
            Profile().Save(path);
            Check("Profile: without a wall there is no diskWall", !File.ReadAllText(path).Contains("diskWall") && TargetProfile.Load(path).DiskWall == null);

            var session = new TestRunSession();
            Check("Session: no wall without one", session.DiskWallFor(Profile()) == null && session.DiskWallFor(Profile(new DiskWall())) == null);
            Check("Session: the profile's wall, marked as entered", session.DiskWallFor(Profile(wall))?.Source == DiskWall.SourceProfile);
            session.MeasuredDiskWall = new DiskWall { MegabytesPerSecond = 300, FilesPerSecond = 900 };
            var chosen = session.DiskWallFor(Profile(wall));
            Check("Session: a wall measured in the run wins over the profile's", chosen?.MegabytesPerSecond == 300 && chosen.Source == DiskWall.SourceDiskTest, chosen?.Describe());
        }

        // ---------------------------------------------------------------- the probe

        private static async Task TestProbe()
        {
            Console.WriteLine("\nDisk: disk-wall on a temporary folder");

            var folder = Path.Combine(_temp, "disk");
            Directory.CreateDirectory(folder);
            var clock = Stopwatch.StartNew();
            var report = await RunTests("disk-wall", new TestRunOptions { Disk = Tiny(folder) });
            var result = report.Results.Single();
            var d = result.Disk;
            Check("disk-wall: PASS on a writable folder", result.Result == TestResultClass.PASS, result.Result + ": " + result.Explanation);
            Check("disk-wall: in a few seconds", clock.Elapsed.TotalSeconds < 10, clock.Elapsed.TotalSeconds.ToString("0.0"));
            Check("disk-wall: every measure has a number", d != null && d.SequentialMegabytesPerSecond > 0 && d.SmallFilesPerSecond > 0 && d.SmallFilesMegabytesPerSecond > 0
                && d.SmallFileLatency?.Count == 20 && d.FsyncLatency?.Count == 20 && d.RandomWrites > 0 && d.RandomIops > 0 && d.RandomLatency?.Count == d.RandomWrites,
                d == null ? "no disk section" : $"{d.SequentialMegabytesPerSecond} MB/s, {d.SmallFilesPerSecond} files/s, {d.RandomIops} IOPS");
            Check("disk-wall: what it wrote", d != null && d.SequentialBytes == 8000000 && d.SmallFiles == 20 && d.SmallFileBytes == 16000);
            Check("disk-wall: the drive is described", d != null && d.DriveType != null);
            Check("disk-wall: the explanation holds no number", result.Explanation != null && !result.Explanation.Any(char.IsDigit), result.Explanation);
            Check("disk-wall: the folder it made is deleted", LeftNothing(folder) && d?.CleanupProblem == null, string.Join(", ", Directory.GetFileSystemEntries(folder)));
            Check("disk-wall: Disk category, stores nothing", result.Category == TestCategory.Disk && !TestCatalog.All.Single(t => t.Id == "disk-wall").StoresObjects);

            var json = ResultFileWriter.ToJson(report);
            Check("JSON: schema 10 with a disk section", json.Contains("\"schemaVersion\": 10") && json.Contains("\"disk\"") && json.Contains("\"sequentialMegabytesPerSecond\"") && json.Contains("\"fsyncLatency\""), null);

            var missing = await RunTests("disk-wall", new TestRunOptions { Disk = Tiny(Path.Combine(_temp, "no-such-folder")) });
            Check("disk-wall: a missing folder is TOOL_ERROR", missing.Results.Single().Result == TestResultClass.TOOL_ERROR && missing.Results.Single().Explanation.Contains("does not exist"), missing.Results.Single().Explanation);
            var none = await RunTests("disk-wall", new TestRunOptions());
            Check("disk-wall: no folder given is TOOL_ERROR", none.Results.Single().Result == TestResultClass.TOOL_ERROR && none.Results.Single().Explanation.Contains("folder"), none.Results.Single().Explanation);

            var slow = Tiny(folder);
            slow.SequentialMegabytes = 64;
            slow.SmallFiles = 100000;
            using (var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(700)))
            {
                var cancelled = await RunTests("disk-wall", new TestRunOptions { Disk = slow }, token: cancel.Token);
                Check("disk-wall: a cancel is INDETERMINATE", cancelled.Results.Single().Result == TestResultClass.INDETERMINATE, cancelled.Results.Single().Result.ToString());
            }
            Check("disk-wall: a cancel deletes the folder it made", LeftNothing(folder), string.Join(", ", Directory.GetFileSystemEntries(folder)));

            // The report and the comparison, from the run above.
            var html = RunReportWriter.Render(report);
            var problems = ReportingTests.Scan(html, out _);
            Check("Report: a Disk section with the four measures", html.Contains("id=\"disk\"") && html.Contains("Sequential write, flushed") && html.Contains("Random 4 KB write"), null);
            Check("Report: only the tags the scanner knows", problems.Count == 0, string.Join(", ", problems));
            var self = RunComparer.Compare(new[] { new NamedRun("a", report), new NamedRun("b", report) });
            Check("Compare: a disk run with itself has no differences", !self.HasDifferences && self.Runs[0].Performance.Any(r => r.Metric == "Sequential write"), self.Summary);
            var faster = new NamedRun("b", Copy(report));
            faster.Report.Results[0].Disk.SequentialMegabytesPerSecond /= 3;
            faster.Report.Results[0].Disk.FsyncLatency.P95Ms = faster.Report.Results[0].Disk.FsyncLatency.P95Ms * 5 + 10;
            var compared = RunComparer.Compare(new[] { new NamedRun("a", report), faster });
            Check("Compare: a slower disk is shown and never a regression", compared.Regressions == 0 && compared.Runs[0].Performance.Any(r => r.Metric == "Sequential write" && r.Worse && !r.Regression), compared.Summary);
        }

        // ---------------------------------------------------------------- a load run read against the wall

        private static async Task TestLoadAgainstWall()
        {
            Console.WriteLine("\nDisk: a load run read against the disk wall");
            Scp.Reset();
            Scp.RecordReceived = false;
            Scp.ReceiveInMemory = true;

            var folder = Path.Combine(_temp, "disk-load");
            Directory.CreateDirectory(folder);
            var entered = new DiskWall { MegabytesPerSecond = 2, FilesPerSecond = 10, Note = "entered" };

            var withProfile = await RunTests("load-throughput", new TestRunOptions { Seed = 3, Load = Load() }, Profile(entered));
            var p = withProfile.Results.Single().Performance;
            Check("Load: the profile's wall, marked as entered", withProfile.Results.Single().Result == TestResultClass.PASS && p?.DiskWall?.Source == DiskWall.SourceProfile && p.DiskWall.FilesPerSecond == 10,
                withProfile.Results.Single().Explanation);
            Check("Load: the profile's wall is in the result file's profile", withProfile.Profile.DiskWall?.MegabytesPerSecond == 2);

            var withProbe = await RunTests("disk-wall,load-throughput", new TestRunOptions { Seed = 3, Load = Load(), Disk = Tiny(folder) }, Profile(entered));
            var measured = withProbe.Results.Single(r => r.TestId == "disk-wall").Disk;
            var q = withProbe.Results.Single(r => r.TestId == "load-throughput").Performance;
            Check("Load: disk-wall in the same run comes first and wins", withProbe.Results[0].TestId == "disk-wall" && q?.DiskWall?.Source == DiskWall.SourceDiskTest
                && q.DiskWall.MegabytesPerSecond == measured.SequentialMegabytesPerSecond && q.DiskWall.FilesPerSecond == measured.SmallFilesPerSecond, q?.DiskWall?.Describe());

            var without = await RunTests("load-throughput", new TestRunOptions { Seed = 3, Load = Load() });
            Check("Load: no wall without one", without.Results.Single().Performance?.DiskWall == null);

            var html = RunReportWriter.Render(withProfile);
            Check("Report: the wall, its share and the share columns", html.Contains("Disk wall") && html.Contains("2 MB/s, 10 files/s (entered), entered with the destination")
                && html.Contains("of the disk wall") && html.Contains("% of files/s wall"), null);
            Check("Report: without a wall it says so", RunReportWriter.Render(without).Contains("not known, so throughput is shown only as measured"), null);
            Check("Report: the profile's wall under Target and run", html.Contains("<th>Disk wall</th>") || html.Contains(">Disk wall<"), null);
            var fingerprint = VendorFingerprint.From(withProfile).FirstOrDefault(r => r.Key == "throughput");
            Check("Fingerprint: the throughput names its share of the wall", fingerprint?.Value?.Contains("of the disk wall") == true, fingerprint?.Value);

            var other = new NamedRun("b", Copy(withProfile));
            other.Report.Results[0].Performance.DiskWall.FilesPerSecond = 1000;
            other.Report.Profile.DiskWall.FilesPerSecond = 1000;
            var compared = RunComparer.Compare(new[] { new NamedRun("a", withProfile), other });
            Check("Compare: another wall is not another setting, and its share is never a regression", compared.Regressions == 0
                && compared.Runs[0].Findings.All(f => f.Kind != FindingKind.NotComparable)
                && compared.Runs[0].Performance.Any(r => r.Metric == "Share of the files/s disk wall" && r.Worse && !r.Regression), compared.Summary);
            var self = RunComparer.Compare(new[] { new NamedRun("a", withProfile), new NamedRun("b", withProfile) });
            Check("Compare: a run with a wall against itself has no differences", !self.HasDifferences, self.Summary);
        }

        // ---------------------------------------------------------------- tests that need a store test

        private static void TestMissingStoreTest()
        {
            Console.WriteLine("\nDisk: the warning for tests that need a store test");

            var needing = TestCatalog.All.Where(t => t is INeedsStoredObjects).Select(t => t.Id).OrderBy(id => id).ToList();
            var described = TestCatalog.All.Where(t => t.Description.Contains("Needs a store test") || t.Description.Contains("Needs the store")).Select(t => t.Id).OrderBy(id => id).ToList();
            Check("The tests marked as needing a stored object are the ones that say so", needing.SequenceEqual(described) && needing.Contains("query-levels") && needing.Count == 10, string.Join(", ", needing));

            Func<string, IReadOnlyList<ITestCase>> missing = ids => TestCatalog.MissingStoreTest(TestCatalog.Select(ids, out _));
            Check("query-levels alone is warned about", missing("query-levels").Select(t => t.Id).SequenceEqual(new[] { "query-levels" }));
            Check("With a store test there is no warning", missing("store-ct,query-levels,retrieve-cget").Count == 0);
            Check("Without such a test there is no warning", missing("c-echo,negotiation-probe").Count == 0);
            var text = TestCatalog.DescribeMissingStoreTest(missing("query-levels,commit-stored"));
            Check("The warning names the tests and the outcome", text != null && text.Contains("query-levels, commit-stored") && text.Contains("INDETERMINATE") && text.StartsWith("These tests need"), text);
            Check("No warning, no text", TestCatalog.DescribeMissingStoreTest(missing("store-ct,query-levels")) == null);
        }

        // ---------------------------------------------------------------- the command line

        private static async Task TestCli()
        {
            Console.WriteLine("\nDisk: the command line");
            Scp.Reset();
            Scp.RecordReceived = false;

            var profilePath = Path.Combine(_temp, "disk-cli-profile.json");
            Profile().Save(profilePath);
            var outFolder = Path.Combine(_temp, "disk-cli");
            var log = Path.Combine(_temp, "disk-log");
            var folder = Path.Combine(_temp, "disk-cli-folder");
            Directory.CreateDirectory(folder);

            var noFolder = await TestSuiteTests.RunCli("run", "--profile", profilePath, "--tests", "disk-wall", "--out", outFolder, "--log-dir", log);
            Check("CLI: disk-wall without --disk-folder exits with 2", noFolder.ExitCode == 2 && noFolder.Output.Contains("disk-wall cannot run"), noFolder.Output);

            var run = await TestSuiteTests.RunCli("run", "--profile", profilePath, "--tests", "disk-wall", "--out", outFolder, "--log-dir", log,
                "--disk-folder", folder, "--disk-size", "4", "--disk-files", "10", "--disk-file-size", "8", "--disk-fsyncs", "10", "--disk-random", "0.3");
            Check("CLI: disk-wall exits with 0 and prints its plan", run.ExitCode == 0 && run.Output.Contains("Plan for the disk test: Writes a file of 4 MB"), run.Output);
            Check("CLI: the folder it made is deleted", LeftNothing(folder));
            var json = Directory.Exists(outFolder) ? Directory.GetFiles(outFolder, "DCST4-run-*.json").Select(File.ReadAllText).FirstOrDefault() ?? string.Empty : string.Empty;
            Check("CLI: the result file has the disk section", json.Contains("\"disk\"") && json.Contains("\"smallFilesPerSecond\""), null);

            var all = await TestSuiteTests.RunCli("run", "--profile", profilePath, "--tests", "query-levels", "--out", outFolder, "--log-dir", log);
            Check("CLI: a test that needs a store test alone gets a warning and still runs", all.Output.Contains("Warning: This test needs an object stored by a store test") && all.ExitCode == 0, all.Output);

            var wall = await TestSuiteTests.RunCli("run", "--profile", profilePath, "--tests", "c-echo", "--out", outFolder, "--log-dir", log, "--disk-wall-mbps", "-3");
            Check("CLI: a negative --disk-wall-mbps is refused", wall.ExitCode == 2, wall.Output);
            var bad = await TestSuiteTests.RunCli("run", "--profile", profilePath, "--tests", "disk-wall", "--out", outFolder, "--log-dir", log, "--disk-folder", folder, "--disk-files", "x");
            Check("CLI: a bad --disk-files is refused", bad.ExitCode == 2 && bad.Output.Contains("--disk-files"), bad.Output);
        }
    }
}
