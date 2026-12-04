using DCST4.Core.Capability;
using DCST4.Core.Network;
using DCST4.Core.TestData;
using DCST4.Core.Verification;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace DCST4.Core.Testing
{
    public enum TestCategory { Capability, Integrity, Limits, Performance, Disk }

    /// <summary>The names are written to the result files as they stand. Renaming one breaks comparison across versions.</summary>
    public enum TestResultClass
    {
        PASS,
        FAIL,
        NOT_SUPPORTED,
        EXPECTED_FAILURE,
        TIMEOUT,
        INDETERMINATE,
        /// <summary>Our own bug or local problem. Never blames the system under test.</summary>
        TOOL_ERROR,
    }

    public sealed class TestContext
    {
        public TestContext(TargetProfile profile, TestPatientNaming patientNaming = TestPatientNames.Default, TestRunSession session = null)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            PatientNaming = patientNaming;
            Session = session ?? new TestRunSession();
        }

        public TargetProfile Profile { get; }

        /// <summary>How the datasets of this run name the patient. Given by the front-end, since Core does not read its settings.</summary>
        public TestPatientNaming PatientNaming { get; }

        /// <summary>What the tests of this run hand on to each other.</summary>
        public TestRunSession Session { get; }

        /// <summary>Set by <see cref="TestRunner"/> for the test that is running.</summary>
        internal Action<string> Reporter { get; set; }

        /// <summary>Set by <see cref="TestRunner"/> for the test that is running.</summary>
        internal Action<DCST4.Core.Performance.LoadSecond> MetricsReporter { get; set; }

        /// <summary>One second of a load test, for a live chart. It is not part of the result.</summary>
        public void ReportMetrics(DCST4.Core.Performance.LoadSecond second) => MetricsReporter?.Invoke(second);

        /// <summary>
        /// Says what the test is doing right now, above all what it is waiting for and for how long at most, so that a
        /// front-end can show it. It is not part of the result.
        /// </summary>
        public void Report(string activity) => Reporter?.Invoke(activity);
    }

    public interface ITestCase
    {
        /// <summary>Stable across versions: result files are compared by it.</summary>
        string Id { get; }
        string Name { get; }
        TestCategory Category { get; }
        /// <summary>What the test does and what it needs, in a sentence or two, for a tooltip or a list.</summary>
        string Description { get; }
        /// <summary>One of <see cref="TestGroups"/>. Only for display.</summary>
        string Group { get; }
        /// <summary>True if the test may leave new objects on the destination, which may not be possible to delete.</summary>
        bool StoresObjects { get; }
        /// <summary>
        /// What a test that stores leaves on the destination. Null when it stores nothing, and for the load tests, whose
        /// volume follows from their settings and is shown on the Performance tab.
        /// </summary>
        StorageEstimate Storage { get; }
        Task<TestResult> ExecuteAsync(TestContext context, CancellationToken token);
    }

    /// <summary>
    /// A test that works on what a store test stored earlier in the same run, and ends in INDETERMINATE without it. The
    /// front-ends warn before a run that has such a test and no store test, see <see cref="TestCatalog.MissingStoreTest"/>.
    /// </summary>
    public interface INeedsStoredObjects { }

    /// <summary>A raw DIMSE status as the system under test sent it.</summary>
    public sealed class DimseStatusRecord
    {
        public string Operation { get; set; }
        /// <summary>0xNNNN</summary>
        public string Code { get; set; }
        public string Description { get; set; }
    }

    /// <summary>The outcome of one test. <see cref="TestRunner"/> fills in identity and times.</summary>
    public sealed class TestResult
    {
        public string TestId { get; set; }
        public string Name { get; set; }
        public TestCategory Category { get; set; }
        public TestResultClass Result { get; set; }
        /// <summary>Must not hold measured times or anything else that differs between identical runs.</summary>
        public string Explanation { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime EndedUtc { get; set; }
        /// <summary>From the monotonic clock.</summary>
        public long DurationMs { get; set; }
        public List<DimseStatusRecord> StatusCodes { get; set; } = new List<DimseStatusRecord>();
        public List<NegotiatedContext> NegotiatedContexts { get; set; } = new List<NegotiatedContext>();
        public SortedDictionary<string, string> Uids { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public SortedDictionary<string, string> Details { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public List<ProtocolEvent> Timeline { get; set; } = new List<ProtocolEvent>();
        /// <summary>Only set by the negotiation probe.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CapabilityMatrix CapabilityMatrix { get; set; }
        /// <summary>Only set by retrieve-syntaxes: which syntaxes the system delivered on C-GET, in the same shape as the store matrix.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CapabilityMatrix RetrieveMatrix { get; set; }
        /// <summary>Only set by verify-integrity.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IntegrityReport Integrity { get; set; }
        /// <summary>Only set by the query capability tests.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public QueryReport Query { get; set; }
        /// <summary>Only set by the Storage Commitment tests.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CommitmentResult Commitment { get; set; }
        /// <summary>Only set by the limit, fault and TLS tests.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public LimitsResult Limits { get; set; }
        /// <summary>Only set by the load, ramp and soak tests.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PerformanceResult Performance { get; set; }
        /// <summary>Only set by disk-wall.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DCST4.Core.Disk.DiskProbeResult Disk { get; set; }
    }

    /// <summary>
    /// The profile as written to result files. Fields are listed one by one so that a new profile setting, such as the client
    /// certificate thumbprint, cannot end up in a result file by accident.
    /// </summary>
    public sealed class ResultProfile
    {
        public string Name { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public string CallingAe { get; set; }
        public string CalledAe { get; set; }
        public bool UseTls { get; set; }
        public bool TlsIgnoreCertErrors { get; set; }
        public string LocalScpAe { get; set; }
        public int LocalScpPort { get; set; }
        public string UidRoot { get; set; }
        public int ConnectionTimeoutSeconds { get; set; }
        public int AssociationTimeoutSeconds { get; set; }
        public int ResponseTimeoutSeconds { get; set; }
        /// <summary>The separate Query/Retrieve server, or null when Q/R went to the store destination.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string QueryRetrieveHost { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? QueryRetrievePort { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string QueryRetrieveCalledAe { get; set; }
        /// <summary>The disk wall entered with the destination. Null if it had none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DCST4.Core.Disk.DiskWall DiskWall { get; set; }

        public static ResultProfile From(TargetProfile profile) => new ResultProfile
        {
            Name = profile.Name,
            Host = profile.Endpoint.Host,
            Port = profile.Endpoint.Port,
            CallingAe = profile.Endpoint.CallingAe,
            CalledAe = profile.Endpoint.CalledAe,
            UseTls = profile.Endpoint.UseTls,
            TlsIgnoreCertErrors = profile.Endpoint.TlsIgnoreCertErrors,
            LocalScpAe = profile.LocalScpAe,
            LocalScpPort = profile.LocalScpPort,
            UidRoot = profile.UidRoot,
            ConnectionTimeoutSeconds = profile.Network.ConnectionTimeoutSeconds,
            AssociationTimeoutSeconds = profile.Network.AssociationTimeoutSeconds,
            ResponseTimeoutSeconds = profile.Network.ResponseTimeoutSeconds,
            QueryRetrieveHost = profile.QueryRetrieve?.Host,
            QueryRetrievePort = profile.QueryRetrieve?.Port,
            QueryRetrieveCalledAe = profile.QueryRetrieve?.CalledAe,
            DiskWall = profile.DiskWall == null || profile.DiskWall.IsEmpty ? null : profile.DiskWall.Clone(),
        };
    }

    /// <summary>A whole test run: what is written to the result files.</summary>
    public sealed class TestRunReport
    {
        /// <summary>
        /// 2: added the capability matrix and the association number on protocol events. 3: added the seed, the chain summary,
        /// the integrity report and the query report. 4: added the commitment report and the committed step of the chain.
        /// 5: added the limits section of the limit, fault and TLS tests. 6: added the performance section of the load tests.
        /// 7: added the realism level and the lossy compression settings of the generated data. 8: added the retrieve matrix
        /// of retrieve-syntaxes and the raw status of a matrix cell. 9: added the separate Query/Retrieve server to the profile.
        /// 10: added the disk section of disk-wall, the disk wall of the profile and the disk wall a load test was read against.
        /// </summary>
        public const int CurrentSchemaVersion = 10;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string ToolVersion { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime EndedUtc { get; set; }
        /// <summary>From the monotonic clock.</summary>
        public long DurationMs { get; set; }
        public bool Cancelled { get; set; }
        public ResultProfile Profile { get; set; }
        /// <summary>Number of results per class, including those with none.</summary>
        public SortedDictionary<string, int> Summary { get; set; } = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public List<TestResult> Results { get; set; } = new List<TestResult>();
        /// <summary>What the generated data of this run followed from. Null if the run generated none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Seed { get; set; }
        /// <summary>The realism level of the generated images. Null if the run generated none, or drew them flat.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Realism { get; set; }
        /// <summary>The lossy settings of the generated data that differ from the encoders' defaults. Null if there are none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string LossyCompression { get; set; }
        /// <summary>One row per object type that a store test handled. Null if there were none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ChainRow> Chain { get; set; }
    }

    /// <summary>What the command line returns.</summary>
    public static class RunExitCodes
    {
        public const int Clean = 0;
        public const int Failures = 1;
        public const int Usage = 2;
        public const int Cancelled = 130;

        public static int From(TestRunReport report)
        {
            if (report.Cancelled) return Cancelled;
            return report.Results.Exists(r => r.Result == TestResultClass.FAIL || r.Result == TestResultClass.TOOL_ERROR) ? Failures : Clean;
        }
    }

    public enum TestProgressStage
    {
        Started,
        Completed,
        /// <summary>The running test says what it is doing, see <see cref="TestContext.Report"/>. Any number of times between the other two.</summary>
        Activity,
        /// <summary>A load test measured one more second, see <see cref="TestContext.ReportMetrics"/>.</summary>
        Metrics,
    }

    public sealed class TestProgress
    {
        public TestProgressStage Stage { get; set; }
        /// <summary>Position in the run, from 0.</summary>
        public int Index { get; set; }
        public int Total { get; set; }
        public ITestCase Test { get; set; }
        /// <summary>Only when <see cref="Stage"/> is Completed.</summary>
        public TestResult Result { get; set; }
        /// <summary>Only when <see cref="Stage"/> is Activity: what the test is doing, for example what it waits for.</summary>
        public string Activity { get; set; }
        /// <summary>Only when <see cref="Stage"/> is Metrics.</summary>
        public DCST4.Core.Performance.LoadSecond Metrics { get; set; }
    }
}
