using DCST4.Core.Pipeline;
using DCST4.Core.Generation.Realism;
using DCST4.Core.Capability;
using DCST4.Core.Generation.Datasets;
using DCST4.Core.Network;
using DCST4.Core.TestData;
using FellowOakDicom;
using Serilog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DCST4.Core.Testing
{
    /// <summary>What a front-end can decide about a run, beyond which tests are in it.</summary>
    public sealed class TestRunOptions
    {
        public const int DefaultIndexWaitSeconds = 30;

        /// <summary>Null draws a new seed. A fixed seed repeats the same UIDs, which on a real system are duplicates of the first run.</summary>
        public int? Seed { get; set; }
        /// <summary>What the target accepts, from an earlier probe. A probe in this run replaces it.</summary>
        public CapabilityMatrix Matrix { get; set; }
        /// <summary>Send every object type in this syntax where the type allows it. Null chooses per type.</summary>
        public DicomTransferSyntax SyntaxOverride { get; set; }
        /// <summary>How realistic the generated images are. Off draws the flat test pattern.</summary>
        public RealismLevel Realism { get; set; } = RealismLevel.Off;
        /// <summary>How hard a lossy encoder compresses the generated data. Null leaves every encoder at its default.</summary>
        public LossyCompressionSettings Lossy { get; set; }
        /// <summary>Where the Patient ID of every object sent comes from: DCST4 and ten random digits, or the test personnummer list.</summary>
        public TestPatientIdSource PatientIds { get; set; } = TestPatientIds.Default;
        /// <summary>Where originals and retrieved files go, and stay. Null uses a temporary folder that is deleted after the run.</summary>
        public string WorkFolder { get; set; }
        /// <summary>How long a stored object may take to appear in a query.</summary>
        public int IndexWaitSeconds { get; set; } = DefaultIndexWaitSeconds;

        public const int DefaultCommitLingerSeconds = 10;
        public const int DefaultCommitWaitSeconds = 60;
        public const int DefaultCommitGraceSeconds = 30;

        /// <summary>How long the association of an N-ACTION stays open, so that the report can come on it. 0 releases at once.</summary>
        public int CommitLingerSeconds { get; set; } = DefaultCommitLingerSeconds;
        /// <summary>How long the Storage Commitment report may take after the N-ACTION-RSP.</summary>
        public int CommitWaitSeconds { get; set; } = DefaultCommitWaitSeconds;
        /// <summary>How long to go on listening after that, to find out whether the report comes late or never.</summary>
        public int CommitGraceSeconds { get; set; } = DefaultCommitGraceSeconds;

        public const int DefaultMaxAssociations = 10;
        public const int LargestMaxAssociations = 500;
        public const int DefaultIdleWaitSeconds = 120;
        public const int DefaultArtimWaitSeconds = 60;
        public const int DefaultFaultSettleSeconds = 5;

        /// <summary>How many associations limit-max-associations opens at most. Kept small, since they are held open on the system under test.</summary>
        public int MaxAssociations { get; set; } = DefaultMaxAssociations;
        /// <summary>How long limit-idle-timeout waits for the system under test to end an idle association.</summary>
        public int IdleWaitSeconds { get; set; } = DefaultIdleWaitSeconds;
        /// <summary>How long limit-artim waits for the system under test to close a connection that never sends an A-ASSOCIATE-RQ.</summary>
        public int ArtimWaitSeconds { get; set; } = DefaultArtimWaitSeconds;
        /// <summary>How long a fault test looks for the instance after a broken transfer before it counts as not there.</summary>
        public int FaultSettleSeconds { get; set; } = DefaultFaultSettleSeconds;

        /// <summary>
        /// The expired client certificate for tls-client-cert-expired, in place of the one the profile names by thumbprint.
        /// For the test harness, which must not install a certificate in the user's store.
        /// </summary>
        public System.Security.Cryptography.X509Certificates.X509Certificate2 ExpiredClientCertificate { get; set; }

        /// <summary>What the load, ramp and soak tests do. Null uses the defaults.</summary>
        public DCST4.Core.Performance.LoadSettings Load { get; set; }

        /// <summary>
        /// Where the load tests write their series files while they run, so that a crash keeps what was measured. The
        /// command line uses --out and the program its results folder. Null writes none.
        /// </summary>
        public string MetricsFolder { get; set; }

        /// <summary>What disk-wall writes and where. Null when the front-end gave no folder, which the test reports as a local problem.</summary>
        public DCST4.Core.Disk.DiskProbeSettings Disk { get; set; }

        /// <summary>Returns the first problem, or null if the options can be used.</summary>
        public string Validate()
        {
            if (MaxAssociations < 1 || MaxAssociations > LargestMaxAssociations)
            {
                return $"The number of associations must be between 1 and {LargestMaxAssociations.ToString(CultureInfo.InvariantCulture)}.";
            }
            if (IdleWaitSeconds < 1 || ArtimWaitSeconds < 1) return "The idle and ARTIM waits must be at least 1 second.";
            if (FaultSettleSeconds < 0) return "The wait after a fault cannot be negative.";
            if (IndexWaitSeconds < 0) return "The index wait cannot be negative.";
            if (CommitLingerSeconds < 0 || CommitWaitSeconds < 0 || CommitGraceSeconds < 0) return "The Storage Commitment times cannot be negative.";
            if (CommitLingerSeconds > CommitWaitSeconds)
            {
                return $"Keeping the association open for {CommitLingerSeconds.ToString(CultureInfo.InvariantCulture)} s is longer than the wait for the Storage Commitment report, {CommitWaitSeconds.ToString(CultureInfo.InvariantCulture)} s.";
            }
            return null;
        }
    }

    /// <summary>One step of the chain for one object type.</summary>
    public sealed class ChainStep
    {
        public TestResultClass Result { get; set; }
        public string Explanation { get; set; }

        public static ChainStep Of(TestResultClass result, string explanation) => new ChainStep { Result = result, Explanation = explanation };
    }

    /// <summary>accepted, indexed, retrievable and intact for one object type. A step that did not run is null.</summary>
    public sealed class ChainRow
    {
        /// <summary>The name in the store test's id, for example ct or ct-edge.</summary>
        public string ObjectType { get; set; }
        public string DisplayName { get; set; }
        public string TransferSyntaxUid { get; set; }
        public ChainStep Accepted { get; set; }
        public ChainStep Indexed { get; set; }
        public ChainStep Retrievable { get; set; }
        public ChainStep Intact { get; set; }
        /// <summary>Storage Commitment, from commit-stored.</summary>
        public ChainStep Committed { get; set; }
    }

    /// <summary>One object that a store test sent.</summary>
    public sealed class StoredInstance
    {
        public ManifestInstance Manifest { get; set; }
        /// <summary>The file as it was sent.</summary>
        public string SavedPath { get; set; }
        public StoreResult Store { get; set; }
        /// <summary>Only with our own copy to compare with, since the later steps all need one.</summary>
        public bool WasStored => SavedPath != null && Store != null && (Store.State == StoreState.Success || Store.State == StoreState.Warning);
    }

    /// <summary>What one retrieve brought back for one object type.</summary>
    public sealed class RetrieveRecord
    {
        public RetrieveMethod Method { get; set; }
        public ChainStep Step { get; set; }
        public RetrieveOutcome Outcome { get; set; }
    }

    /// <summary>One object type on its way through the chain.</summary>
    public sealed class StoredObjectRecord
    {
        public string ObjectType { get; set; }
        public string DisplayName { get; set; }
        public DatasetManifest Manifest { get; set; }
        public string TransferSyntaxUid { get; set; }
        public List<StoredInstance> Instances { get; } = new List<StoredInstance>();
        public ChainStep Accepted { get; set; }
        public ChainStep Indexed { get; set; }
        public RetrieveRecord CGet { get; set; }
        public RetrieveRecord CMove { get; set; }
        public ChainStep Intact { get; set; }
        public ChainStep Committed { get; set; }

        public IEnumerable<StoredInstance> Stored => Instances.Where(i => i.WasStored);
        public IEnumerable<RetrieveRecord> Retrieves => new[] { CGet, CMove }.Where(r => r != null);

        /// <summary>The study of this object type. Every instance of one object type belongs to it.</summary>
        public string StudyInstanceUid => Instances.Select(i => i.Manifest.StudyInstanceUid).FirstOrDefault();
    }

    /// <summary>
    /// What the tests of one run hand on to each other, since a store has to come before the query and the retrieve that
    /// look for what it stored. One run, one thread at a time: <see cref="TestRunner"/> runs the tests in order.
    /// </summary>
    public sealed class TestRunSession
    {
        private static readonly ILogger Logger = Log.ForContext<TestRunSession>();

        private readonly bool _ownsWorkFolder;
        private string _workFolder;

        public TestRunSession(TestRunOptions options = null)
        {
            Options = options ?? new TestRunOptions();
            Seed = Options.Seed ?? DrawSeed();
            Matrix = Options.Matrix;
            _workFolder = Options.WorkFolder;
            _ownsWorkFolder = string.IsNullOrWhiteSpace(Options.WorkFolder);
        }

        public TestRunOptions Options { get; }

        /// <summary>Everything this run generates follows from it. Written to the result file if anything was generated.</summary>
        public int Seed { get; }

        /// <summary>Whether a test generated data, so that a run which did not can still be compared with an identical run.</summary>
        internal bool SeedWasUsed { get; private set; }

        /// <summary>When the run started, which names the files a test writes while it runs. Set by <see cref="TestRunner"/>.</summary>
        public DateTime RunStartedUtc { get; internal set; } = DateTime.UtcNow;

        /// <summary>From a probe in this run, or else the one the front-end supplied.</summary>
        public CapabilityMatrix Matrix { get; set; }

        /// <summary>In the order they were stored.</summary>
        public List<StoredObjectRecord> Objects { get; } = new List<StoredObjectRecord>();

        /// <summary>What disk-wall measured in this run. The load tests after it read their throughput against it, before the profile's.</summary>
        public DCST4.Core.Disk.DiskWall MeasuredDiskWall { get; set; }

        /// <summary>The wall a load test reads its throughput against: measured in this run, else the profile's. Null when neither is known.</summary>
        public DCST4.Core.Disk.DiskWall DiskWallFor(TargetProfile profile)
        {
            if (MeasuredDiskWall != null && !MeasuredDiskWall.IsEmpty) return MeasuredDiskWall.WithSource(DCST4.Core.Disk.DiskWall.SourceDiskTest);
            var entered = profile?.DiskWall;
            return entered == null || entered.IsEmpty ? null : entered.WithSource(DCST4.Core.Disk.DiskWall.SourceProfile);
        }

        /// <summary>Created when first needed.</summary>
        public string WorkFolder
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_workFolder))
                {
                    _workFolder = Path.Combine(Path.GetTempPath(), "DCST4-" + Guid.NewGuid().ToString("N"));
                }
                Directory.CreateDirectory(_workFolder);
                return _workFolder;
            }
        }

        /// <summary>A new folder below the work folder.</summary>
        public string NewFolder(string name)
        {
            var path = Path.Combine(WorkFolder, name);
            for (var n = 2; Directory.Exists(path); n++) path = Path.Combine(WorkFolder, name + "-" + n.ToString(CultureInfo.InvariantCulture));
            Directory.CreateDirectory(path);
            return path;
        }

        /// <summary>
        /// A seed of its own for one purpose. The Patient ID follows from the seed alone and the name also from the character
        /// set, so two purposes on one seed would put one Patient ID under two names and cause the conflict a test looks for.
        /// </summary>
        public int SeedFor(string purpose)
        {
            SeedWasUsed = true;
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Seed.ToString(CultureInfo.InvariantCulture) + "/" + purpose));
                return BitConverter.ToInt32(hash, 0) & int.MaxValue;
            }
        }

        public List<ChainRow> BuildChain() => Objects.Select(o => new ChainRow
        {
            ObjectType = o.ObjectType,
            DisplayName = o.DisplayName,
            TransferSyntaxUid = o.TransferSyntaxUid,
            Accepted = o.Accepted,
            Indexed = o.Indexed,
            Retrievable = CombineRetrieves(o),
            Intact = o.Intact,
            Committed = o.Committed,
        }).ToList();

        /// <summary>The object can be retrieved if either way worked. If neither did, the more serious answer is the one to see.</summary>
        private static ChainStep CombineRetrieves(StoredObjectRecord record)
        {
            var retrieves = record.Retrieves.ToList();
            if (retrieves.Count == 0) return null;

            var combined = retrieves.Any(r => r.Step.Result == TestResultClass.PASS)
                ? TestResultClass.PASS
                : ResultSeverity.Worst(retrieves.Select(r => r.Step.Result));
            return ChainStep.Of(combined, string.Join(" ", retrieves.Select(r => RetrieveNames.Of(r.Method) + ": " + r.Step.Explanation)));
        }

        /// <summary>Only a folder this session made itself. The temporary folder holds test data only.</summary>
        internal void Cleanup()
        {
            if (!_ownsWorkFolder || _workFolder == null || !Directory.Exists(_workFolder)) return;
            try
            {
                Directory.Delete(_workFolder, true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Logger.Warning(ex, "Could not delete the temporary folder {folder}", _workFolder);
            }
        }

        private static int DrawSeed()
        {
            var bytes = new byte[4];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return BitConverter.ToInt32(bytes, 0) & int.MaxValue;
        }
    }

    /// <summary>Which result outweighs which when several are summed up as one.</summary>
    public static class ResultSeverity
    {
        private static readonly TestResultClass[] FromWorst =
        {
            TestResultClass.TOOL_ERROR, TestResultClass.FAIL, TestResultClass.TIMEOUT, TestResultClass.INDETERMINATE,
            TestResultClass.NOT_SUPPORTED, TestResultClass.EXPECTED_FAILURE, TestResultClass.PASS,
        };

        /// <summary>PASS for an empty list, so check for one first when nothing having happened means something.</summary>
        public static TestResultClass Worst(IEnumerable<TestResultClass> results)
        {
            var list = results.ToList();
            return FromWorst.FirstOrDefault(list.Contains);
        }
    }
}
