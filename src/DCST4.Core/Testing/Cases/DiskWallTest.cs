using DCST4.Core.Disk;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DCST4.Core.Testing.Cases
{
    /// <summary>
    /// The disk wall of this computer: how fast a folder's disk is without DICOM. Sends nothing to the destination. Useful when
    /// DCST4 runs on the PACS's host, or the folder is the PACS's storage. The load tests later in the run read their
    /// throughput against it. The numbers go in <see cref="TestResult.Disk"/>, never in the explanation.
    /// </summary>
    public sealed class DiskWallTest : ITestCase
    {
        public string Id => "disk-wall";
        public string Name => "Disk: the disk wall of this computer";
        public TestCategory Category => TestCategory.Disk;
        public string Description => "Measures the disk of a chosen folder on this computer without DICOM: sequential write, small files each flushed and closed, flush latency and random 4 KB writes. Load tests later in the same run show their throughput as a share of it. Sends nothing to the destination.";
        public string Group => TestGroups.Disk;
        public bool StoresObjects => false;
        public StorageEstimate Storage => null;

        public async Task<TestResult> ExecuteAsync(TestContext context, CancellationToken token)
        {
            var result = new TestResult();
            var settings = context.Session.Options.Disk?.Clone() ?? new DiskProbeSettings();
            var problem = settings.Validate();
            if (problem != null)
            {
                Fixtures.Set(result, TestResultClass.TOOL_ERROR, "The disk test cannot run, which is a local problem: " + problem);
                return result;
            }

            context.Report("Disk test: " + settings.DescribePlan());
            try
            {
                result.Disk = await DiskProbe.RunAsync(settings, context.Report, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is DiskProbeException || ex is IOException || ex is UnauthorizedAccessException)
            {
                Fixtures.Set(result, TestResultClass.TOOL_ERROR, "DCST4 could not measure the disk, which is a local problem and says nothing about the destination: " + ex.Message);
                return result;
            }

            context.Session.MeasuredDiskWall = result.Disk.Wall();
            var explanation = "Measured the disk of the chosen folder. Load tests later in the same run show their throughput as a share of it.";
            if (result.Disk.CleanupProblem != null) explanation += " " + result.Disk.CleanupProblem;
            Fixtures.Set(result, TestResultClass.PASS, explanation);
            return result;
        }
    }
}
