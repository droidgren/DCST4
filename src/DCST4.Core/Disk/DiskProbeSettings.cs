using System;
using System.Globalization;
using System.IO;

namespace DCST4.Core.Disk
{
    /// <summary>What disk-wall writes, and where. 1 MB is 1,000,000 bytes and 1 KB 1,000 bytes, as everywhere in DCST4.</summary>
    public sealed class DiskProbeSettings
    {
        public const int DefaultSequentialMegabytes = 1024;
        public const int LargestSequentialMegabytes = 65536;
        public const int DefaultSmallFiles = 500;
        public const int LargestSmallFiles = 100000;
        /// <summary>About one object of the ct mix.</summary>
        public const int DefaultSmallFileKilobytes = 128;
        public const int LargestSmallFileKilobytes = 65536;
        public const int DefaultFsyncCount = 500;
        public const int LargestFsyncCount = 100000;
        public const double DefaultRandomSeconds = 10;
        public const double LargestRandomSeconds = 3600;
        /// <summary>What one fsync of the flush test and one random write write.</summary>
        public const int BlockBytes = 4096;

        /// <summary>
        /// The folder that is measured. There is no default: it must be on the disk that matters, and never the user's own
        /// settings folder. DCST4 works in a new folder below it and deletes that afterwards.
        /// </summary>
        public string Folder { get; set; }
        /// <summary>The size of the sequential file, which the random writes then land in.</summary>
        public int SequentialMegabytes { get; set; } = DefaultSequentialMegabytes;
        public int SmallFiles { get; set; } = DefaultSmallFiles;
        public int SmallFileKilobytes { get; set; } = DefaultSmallFileKilobytes;
        public int FsyncCount { get; set; } = DefaultFsyncCount;
        public double RandomSeconds { get; set; } = DefaultRandomSeconds;

        /// <summary>What the test writes at most, about: the sequential file, the small files and the flush file.</summary>
        public double TotalMegabytes => SequentialMegabytes + SmallFiles * (double)SmallFileKilobytes / 1000.0 + FsyncCount * (double)BlockBytes / 1000000.0;

        /// <summary>Returns the first problem, or null if the settings can be used. Whether the folder exists is checked when the test runs.</summary>
        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(Folder)) return "Choose the folder whose disk the disk test measures.";
            try
            {
                if (!Path.IsPathRooted(Folder.Trim())) return $"The folder of the disk test must be a full path, not '{Folder.Trim()}'.";
            }
            catch (ArgumentException)
            {
                return $"The folder of the disk test, '{Folder.Trim()}', is not a valid path.";
            }
            if (SequentialMegabytes < 1 || SequentialMegabytes > LargestSequentialMegabytes) return $"The sequential file of the disk test must be between 1 and {Whole(LargestSequentialMegabytes)} MB.";
            if (SmallFiles < 1 || SmallFiles > LargestSmallFiles) return $"The number of small files must be between 1 and {Whole(LargestSmallFiles)}.";
            if (SmallFileKilobytes < 1 || SmallFileKilobytes > LargestSmallFileKilobytes) return $"The size of a small file must be between 1 and {Whole(LargestSmallFileKilobytes)} KB.";
            if (FsyncCount < 1 || FsyncCount > LargestFsyncCount) return $"The number of flushes must be between 1 and {Whole(LargestFsyncCount)}.";
            if (double.IsNaN(RandomSeconds) || RandomSeconds <= 0 || RandomSeconds > LargestRandomSeconds) return $"The random writes must run for more than 0 and at most {Whole((int)LargestRandomSeconds)} seconds.";
            return null;
        }

        /// <summary>What the test will do, in a sentence, before it starts.</summary>
        public string DescribePlan() =>
            $"Writes a file of {Whole(SequentialMegabytes)} MB, {Whole(SmallFiles)} files of {Whole(SmallFileKilobytes)} KB and {Whole(FsyncCount)} flushes of 4 KB, " +
            $"about {TotalMegabytes.ToString("N0", CultureInfo.InvariantCulture)} MB in all, and random 4 KB writes for {RandomSeconds.ToString("0.##", CultureInfo.InvariantCulture)} s, " +
            $"in a new folder in {Folder?.Trim()}, and deletes it afterwards.";

        public DiskProbeSettings Clone()
        {
            var copy = (DiskProbeSettings)MemberwiseClone();
            copy.Folder = Folder?.Trim();
            return copy;
        }

        private static string Whole(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
