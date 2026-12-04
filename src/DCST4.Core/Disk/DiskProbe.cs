using DCST4.Core.Performance;
using Serilog;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DCST4.Core.Disk
{
    /// <summary>What disk-wall measured. The numbers are here and never in the explanation.</summary>
    public sealed class DiskProbeResult
    {
        public DiskProbeSettings Settings { get; set; }
        /// <summary>NTFS, ReFS and so on. Null for a network share or when Windows does not say.</summary>
        public string FileSystem { get; set; }
        /// <summary>Fixed, Network, Removable and so on. Null when Windows does not say.</summary>
        public string DriveType { get; set; }
        /// <summary>The size of the drive. Null for a network share or when Windows does not say.</summary>
        public double? DriveGigabytes { get; set; }

        /// <summary>The sequential file, in 1 MiB writes, until it was flushed to the disk and closed.</summary>
        public long SequentialBytes { get; set; }
        public double SequentialMs { get; set; }
        public double SequentialMegabytesPerSecond { get; set; }

        /// <summary>Files created, written, flushed and closed one at a time, as a PACS stores an instance.</summary>
        public int SmallFiles { get; set; }
        public long SmallFileBytes { get; set; }
        public double SmallFilesMs { get; set; }
        public double SmallFilesPerSecond { get; set; }
        public double SmallFilesMegabytesPerSecond { get; set; }
        /// <summary>One file from creating it until it is closed.</summary>
        public LatencySummary SmallFileLatency { get; set; }

        /// <summary>One 4 KB write and the flush after it, to an open file.</summary>
        public LatencySummary FsyncLatency { get; set; }

        /// <summary>4 KB writes at random places in the sequential file, written through, one at a time.</summary>
        public long RandomWrites { get; set; }
        public double RandomMs { get; set; }
        public double RandomIops { get; set; }
        public LatencySummary RandomLatency { get; set; }

        /// <summary>Why the work folder could not be deleted afterwards. Null when it was.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string CleanupProblem { get; set; }

        /// <summary>The wall this gives: the sequential MB/s and the small files per second.</summary>
        public DiskWall Wall() => new DiskWall
        {
            MegabytesPerSecond = SequentialMegabytesPerSecond,
            FilesPerSecond = SmallFilesPerSecond,
            Source = DiskWall.SourceDiskTest,
        };
    }

    /// <summary>A problem with the folder or the drive: a local problem, never the destination's.</summary>
    public sealed class DiskProbeException : Exception
    {
        public DiskProbeException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Measures the disk of a folder without DICOM: what a PACS on this computer would meet when it stores. Everything is
    /// written to a new folder that is deleted afterwards, also when the test is cancelled. The data is random, so that a
    /// drive or file system that compresses or deduplicates cannot make it look faster. An antivirus scanner and a virtual
    /// disk layer are part of what is measured, as they are for a PACS.
    /// </summary>
    public static class DiskProbe
    {
        private static readonly ILogger Logger = Log.ForContext(typeof(DiskProbe));
        private const int SequentialChunk = 1 << 20;
        /// <summary>Room left on the drive beyond what the test writes.</summary>
        private const long SpareBytes = 64L * 1000 * 1000;

        public static Task<DiskProbeResult> RunAsync(DiskProbeSettings settings, Action<string> report, CancellationToken token) =>
            Task.Run(() => Run(settings, report ?? (_ => { }), token), token);

        private static DiskProbeResult Run(DiskProbeSettings settings, Action<string> report, CancellationToken token)
        {
            var folder = Path.GetFullPath(settings.Folder);
            if (!Directory.Exists(folder)) throw new DiskProbeException($"The folder {folder} does not exist.");

            var result = new DiskProbeResult { Settings = settings };
            DescribeDrive(folder, result, settings);

            var work = Path.Combine(folder, "DCST4-disk-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(work);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new DiskProbeException($"DCST4 cannot create a folder in {folder}: {ex.Message}", ex);
            }

            Logger.Information("Disk test in {folder}: {plan}", folder, settings.DescribePlan());
            var random = new Random(0x0D15C);
            try
            {
                var sequential = Path.Combine(work, "sequential.bin");
                Sequential(sequential, settings, result, random, report, token);
                SmallFiles(Path.Combine(work, "files"), settings, result, random, report, token);
                Fsync(Path.Combine(work, "fsync.bin"), settings, result, random, report, token);
                RandomWrites(sequential, settings, result, random, report, token);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new DiskProbeException($"Writing in {folder} failed: {ex.Message}", ex);
            }
            finally
            {
                result.CleanupProblem = Delete(work);
            }
            Logger.Information("Disk test in {folder}: {sequential} MB/s sequential, {files} files/s, flush p95 {fsync} ms, {iops} random writes/s",
                folder, result.SequentialMegabytesPerSecond, result.SmallFilesPerSecond, result.FsyncLatency?.P95Ms, result.RandomIops);
            return result;
        }

        private static void DescribeDrive(string folder, DiskProbeResult result, DiskProbeSettings settings)
        {
            var root = Path.GetPathRoot(folder);
            if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal))
            {
                // A share does not say how much room it has without more interop, so a full share shows as a failed write.
                result.DriveType = "Network";
                return;
            }

            DriveInfo drive;
            long free;
            try
            {
                drive = new DriveInfo(root);
                result.DriveType = drive.DriveType.ToString();
                result.FileSystem = drive.DriveFormat;
                result.DriveGigabytes = Math.Round(drive.TotalSize / 1e9, 1);
                free = drive.AvailableFreeSpace;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Logger.Warning(ex, "Could not read the drive of {folder}", folder);
                return;
            }

            var needed = (long)(settings.TotalMegabytes * 1e6) + SpareBytes;
            if (free < needed)
            {
                throw new DiskProbeException($"The drive of {folder} has {Megabytes(free)} MB free, and the disk test needs about {Megabytes(needed)} MB.");
            }
        }

        private static void Sequential(string path, DiskProbeSettings settings, DiskProbeResult result, Random random, Action<string> report, CancellationToken token)
        {
            report($"Disk test: writing a file of {Whole(settings.SequentialMegabytes)} MB in 1 MiB writes and flushing it");
            var buffer = new byte[SequentialChunk];
            random.NextBytes(buffer);
            var total = settings.SequentialMegabytes * 1000000L;

            var watch = Stopwatch.StartNew();
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.None))
            {
                for (long written = 0; written < total;)
                {
                    token.ThrowIfCancellationRequested();
                    var count = (int)Math.Min(buffer.Length, total - written);
                    buffer[0] = (byte)(written >> 20);
                    stream.Write(buffer, 0, count);
                    written += count;
                }
                stream.Flush(true);
            }
            watch.Stop();

            result.SequentialBytes = total;
            result.SequentialMs = Ms(watch.Elapsed.TotalMilliseconds);
            result.SequentialMegabytesPerSecond = PerSecond(total / 1e6, watch.Elapsed.TotalSeconds);
        }

        private static void SmallFiles(string folder, DiskProbeSettings settings, DiskProbeResult result, Random random, Action<string> report, CancellationToken token)
        {
            report($"Disk test: creating {Whole(settings.SmallFiles)} files of {Whole(settings.SmallFileKilobytes)} KB, each flushed and closed before the next");
            Directory.CreateDirectory(folder);
            var buffer = new byte[settings.SmallFileKilobytes * 1000];
            random.NextBytes(buffer);
            var histogram = new LatencyHistogram();

            var watch = Stopwatch.StartNew();
            for (var i = 0; i < settings.SmallFiles; i++)
            {
                token.ThrowIfCancellationRequested();
                BitConverter.GetBytes(i).CopyTo(buffer, 0);
                var started = Stopwatch.GetTimestamp();
                var path = Path.Combine(folder, i.ToString("D6", CultureInfo.InvariantCulture) + ".dcm");
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.None))
                {
                    stream.Write(buffer, 0, buffer.Length);
                    stream.Flush(true);
                }
                histogram.Record(Micros(Stopwatch.GetTimestamp() - started));
            }
            watch.Stop();

            result.SmallFiles = settings.SmallFiles;
            result.SmallFileBytes = buffer.Length;
            result.SmallFilesMs = Ms(watch.Elapsed.TotalMilliseconds);
            result.SmallFilesPerSecond = PerSecond(settings.SmallFiles, watch.Elapsed.TotalSeconds);
            result.SmallFilesMegabytesPerSecond = PerSecond(settings.SmallFiles * (double)buffer.Length / 1e6, watch.Elapsed.TotalSeconds);
            result.SmallFileLatency = LatencySummary.From(histogram);
        }

        private static void Fsync(string path, DiskProbeSettings settings, DiskProbeResult result, Random random, Action<string> report, CancellationToken token)
        {
            report($"Disk test: {Whole(settings.FsyncCount)} writes of 4 KB, each flushed to the disk");
            var buffer = new byte[DiskProbeSettings.BlockBytes];
            random.NextBytes(buffer);
            var histogram = new LatencyHistogram();

            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.None))
            {
                for (var i = 0; i < settings.FsyncCount; i++)
                {
                    token.ThrowIfCancellationRequested();
                    BitConverter.GetBytes(i).CopyTo(buffer, 0);
                    var started = Stopwatch.GetTimestamp();
                    stream.Write(buffer, 0, buffer.Length);
                    stream.Flush(true);
                    histogram.Record(Micros(Stopwatch.GetTimestamp() - started));
                }
            }
            result.FsyncLatency = LatencySummary.From(histogram);
        }

        private static void RandomWrites(string path, DiskProbeSettings settings, DiskProbeResult result, Random random, Action<string> report, CancellationToken token)
        {
            report($"Disk test: random 4 KB writes, written through, for {settings.RandomSeconds.ToString("0.##", CultureInfo.InvariantCulture)} s");
            var buffer = new byte[DiskProbeSettings.BlockBytes];
            random.NextBytes(buffer);
            var histogram = new LatencyHistogram();
            var blocks = Math.Max(1, result.SequentialBytes / DiskProbeSettings.BlockBytes);
            var limit = TimeSpan.FromSeconds(settings.RandomSeconds);
            long writes = 0;

            var watch = Stopwatch.StartNew();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None, 1, FileOptions.WriteThrough))
            {
                while (watch.Elapsed < limit)
                {
                    token.ThrowIfCancellationRequested();
                    var block = (long)(random.NextDouble() * blocks);
                    BitConverter.GetBytes(writes).CopyTo(buffer, 0);
                    var started = Stopwatch.GetTimestamp();
                    stream.Seek(block * DiskProbeSettings.BlockBytes, SeekOrigin.Begin);
                    stream.Write(buffer, 0, buffer.Length);
                    histogram.Record(Micros(Stopwatch.GetTimestamp() - started));
                    writes++;
                }
            }
            watch.Stop();

            result.RandomWrites = writes;
            result.RandomMs = Ms(watch.Elapsed.TotalMilliseconds);
            result.RandomIops = PerSecond(writes, watch.Elapsed.TotalSeconds);
            result.RandomLatency = LatencySummary.From(histogram);
        }

        /// <summary>Deletes the work folder, with a second try for a scanner that still holds a file. Returns the problem, or null.</summary>
        private static string Delete(string work)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    if (Directory.Exists(work)) Directory.Delete(work, true);
                    return null;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (attempt < 2)
                    {
                        Thread.Sleep(250);
                        continue;
                    }
                    Logger.Warning(ex, "Could not delete the disk test's folder {folder}", work);
                    return $"The folder {work} could not be deleted: {ex.Message}";
                }
            }
        }

        private static long Micros(long ticks) => ticks * 1000000L / Stopwatch.Frequency;

        private static double Ms(double value) => Math.Round(value, 3);

        private static double PerSecond(double amount, double seconds) => seconds > 0 ? Math.Round(amount / seconds, 3) : 0;

        private static string Whole(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private static string Megabytes(long bytes) => (bytes / 1e6).ToString("N0", CultureInfo.InvariantCulture);
    }
}
