using DCST4.Core.Performance;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;

namespace DCST4.Core.Disk
{
    /// <summary>
    /// How fast the storage of the destination's host is on its own, without DICOM: what a load test's throughput is read
    /// against, so that a number from one host says something on another. Entered with the destination, from a tool such as
    /// fio or diskspd on that host, or measured by disk-wall when DCST4 runs there.
    /// </summary>
    public sealed class DiskWall
    {
        /// <summary>Measured by disk-wall earlier in the same run.</summary>
        public const string SourceDiskTest = "disk-wall";
        /// <summary>Entered with the destination profile, or on the command line.</summary>
        public const string SourceProfile = "profile";

        /// <summary>Sequential write to durable storage. 0 when not known.</summary>
        public double MegabytesPerSecond { get; set; }
        /// <summary>Files of about one object created, written and flushed one by one, per second. 0 when not known.</summary>
        public double FilesPerSecond { get; set; }
        /// <summary>How it was measured, in the user's words. Null if none.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Note { get; set; }
        /// <summary>Where a load test got it from: <see cref="SourceDiskTest"/> or <see cref="SourceProfile"/>. Null in a profile.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Source { get; set; }

        [JsonIgnore]
        public bool IsEmpty => !(MegabytesPerSecond > 0) && !(FilesPerSecond > 0);

        /// <summary>Returns the first problem, or null if the wall can be used.</summary>
        public string Validate()
        {
            if (double.IsNaN(MegabytesPerSecond) || double.IsInfinity(MegabytesPerSecond) || MegabytesPerSecond < 0) return "The MB/s of the disk wall must be 0 or more.";
            if (double.IsNaN(FilesPerSecond) || double.IsInfinity(FilesPerSecond) || FilesPerSecond < 0) return "The files/s of the disk wall must be 0 or more.";
            return null;
        }

        public DiskWall Clone() => (DiskWall)MemberwiseClone();

        public DiskWall WithSource(string source)
        {
            var copy = Clone();
            copy.Source = source;
            return copy;
        }

        /// <summary>The share of the wall, in percent with one decimal. Null when the wall is not known.</summary>
        public static double? Percent(double measured, double wall) =>
            wall > 0 && measured >= 0 && !double.IsNaN(measured) ? Math.Round(measured / wall * 100.0, 1, MidpointRounding.AwayFromZero) : (double?)null;

        /// <summary>Stored per second as a share of the files/s wall.</summary>
        public double? PercentOfFiles(LoadSummary summary) => summary == null ? null : Percent(summary.StoredPerSecond, FilesPerSecond);

        /// <summary>MB per second as a share of the MB/s wall.</summary>
        public double? PercentOfMegabytes(LoadSummary summary) => summary == null ? null : Percent(summary.MegabytesPerSecond, MegabytesPerSecond);

        /// <summary>The values, for example "100 MB/s, 450 files/s".</summary>
        public string DescribeValues()
        {
            var parts = new List<string>();
            if (MegabytesPerSecond > 0) parts.Add(Number(MegabytesPerSecond) + " MB/s");
            if (FilesPerSecond > 0) parts.Add(Number(FilesPerSecond) + " files/s");
            return parts.Count == 0 ? "not known" : string.Join(", ", parts);
        }

        /// <summary>The values, the note and where they came from, for a report or a plan.</summary>
        public string Describe()
        {
            var text = DescribeValues();
            if (!string.IsNullOrWhiteSpace(Note)) text += " (" + Note.Trim() + ")";
            if (Source == SourceDiskTest) text += ", measured by disk-wall in this run";
            else if (Source == SourceProfile) text += ", entered with the destination";
            return text;
        }

        /// <summary>A load test's throughput as a share of the wall, for example "4.1 % of the files/s and 12 % of the MB/s". Null without a share.</summary>
        public string DescribeShare(LoadSummary summary)
        {
            var parts = new List<string>();
            var files = PercentOfFiles(summary);
            var megabytes = PercentOfMegabytes(summary);
            if (files.HasValue) parts.Add(PercentText(files.Value) + " of the files/s");
            if (megabytes.HasValue) parts.Add(PercentText(megabytes.Value) + " of the MB/s");
            return parts.Count == 0 ? null : string.Join(" and ", parts) + " of the disk wall";
        }

        public static string PercentText(double percent) => percent.ToString("0.#", CultureInfo.InvariantCulture) + " %";

        private static string Number(double value) => value.ToString(value >= 100 ? "N0" : "0.#", CultureInfo.InvariantCulture);
    }
}
