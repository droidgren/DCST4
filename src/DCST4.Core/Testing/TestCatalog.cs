using DCST4.Core.Generation.Datasets;
using DCST4.Core.Testing.Cases;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DCST4.Core.Testing
{
    /// <summary>The tests DCST4 can run. Both front-ends select from this list.</summary>
    public static class TestCatalog
    {
        public const string SelectAll = "all";

        public static IReadOnlyList<ITestCase> All { get; } = Create();

        /// <summary>In the order they depend on each other: a query or a retrieve looks for what the store tests before it stored.</summary>
        private static IReadOnlyList<ITestCase> Create()
        {
            var tests = new List<ITestCase>
            {
                new CEchoTest(),
                new NegotiationProbeTest(),
                new UnknownCallingAeTest(),
                new WrongCalledAeTest(),
                new UnsupportedContextsTest(),
            };

            tests.AddRange(DatasetProfileCatalog.Default.Select(p => (ITestCase)new StoreObjectTest(p)));
            tests.Add(new StoreObjectTest(DatasetProfileCatalog.Find("ct"), "ct-edge", EdgeCases.PrivateTags | EdgeCases.LongStrings | EdgeCases.NestedSequences));
            // The dataset is 700 MB by default and has to be asked for by name. Here it is as small as the other objects.
            tests.Add(new StoreObjectTest(DatasetProfileCatalog.Find("tomosynthesis-large"), "breast-tomosynthesis", frames: Generation.Modalities.FunctionalGroupProfile.EnhancedFrames));

            tests.Add(new QueryRetrieveAvailableTest());
            tests.Add(new QueryIndexTest());
            tests.Add(new QueryLevelsTest());
            tests.Add(new QueryReturnKeysTest());
            tests.Add(new QueryMatchingTest());
            tests.Add(new RetrieveGetTest());
            tests.Add(new RetrieveSyntaxesTest());
            tests.Add(new RetrieveMoveTest());
            tests.Add(new RetrieveMoveDiagnosticTest());
            tests.Add(new VerifyIntegrityTest());
            tests.Add(new CommitStoredTest());
            tests.Add(new CommitUnknownInstanceTest());
            tests.Add(new DuplicateIdenticalTest());
            tests.Add(new DuplicateModifiedTest());
            tests.Add(new ConflictDemographicsTest());

            // Limits and faults. They depend on nothing above, and are last because they strain the system under test.
            tests.Add(new TlsAssociationTest());
            tests.Add(new TlsServerCertificateTest());
            tests.Add(new TlsWrongAuthorityTest());
            tests.Add(new TlsExpiredCertificateTest());
            tests.Add(new MaxPduTest());
            tests.Add(new OversizedPduTest());
            tests.Add(new AbortMidDatasetTest());
            tests.Add(new DropMidDatasetTest());
            tests.Add(new DropBeforeResponseTest());
            tests.Add(new MaxAssociationsTest());
            tests.Add(new IdleTimeoutTest());
            tests.Add(new ArtimTest());

            // The disk of this computer, without DICOM. Before the load tests, which read their throughput against it.
            tests.Add(new DiskWallTest());

            // Performance. Each stores hundreds or thousands of new objects, so "all" leaves them out.
            tests.Add(new LoadThroughputTest());
            tests.Add(new LoadRampTest());
            tests.Add(new LoadSoakTest());
            return tests;
        }

        /// <summary>
        /// Picks tests by a comma-separated list of ids, categories or "all", ignoring case, in catalog order.
        /// Returns null and sets <paramref name="error"/> if the list is empty or names something unknown.
        /// </summary>
        public static IReadOnlyList<ITestCase> Select(string selection, out string error, IReadOnlyList<ITestCase> catalog = null)
        {
            catalog = catalog ?? All;
            error = null;

            var items = (selection ?? string.Empty).Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (items.Count == 0)
            {
                error = "No tests were selected. " + Available(catalog);
                return null;
            }

            var selected = new HashSet<ITestCase>();
            foreach (var item in items)
            {
                var matches = Matching(item, catalog);
                if (matches.Count == 0)
                {
                    error = $"Unknown test or category '{item}'. " + Available(catalog);
                    return null;
                }
                selected.UnionWith(matches);
            }
            return catalog.Where(selected.Contains).ToList();
        }

        private static List<ITestCase> Matching(string item, IReadOnlyList<ITestCase> catalog)
        {
            if (string.Equals(item, SelectAll, StringComparison.OrdinalIgnoreCase)) return catalog.Where(t => !IsOptIn(t)).ToList();
            return catalog.Where(t =>
                string.Equals(t.Id, item, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t.Category.ToString(), item, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private static string Available(IReadOnlyList<ITestCase> catalog) =>
            $"Tests: {string.Join(", ", catalog.Select(t => t.Id))}. Categories: {string.Join(", ", Enum.GetNames(typeof(TestCategory)))}. Or: {SelectAll}, which leaves out the Disk and Performance tests.";

        /// <summary>
        /// The tests that "all" leaves out and the Tests tab does not list: the performance tests store many new objects that
        /// may not be possible to delete, and the disk test writes gigabytes on this computer and measures it, not the
        /// destination. They are asked for by name or category, and the program has them on the Performance tab.
        /// </summary>
        public static bool IsOptIn(ITestCase test) => test.Category == TestCategory.Performance || test.Category == TestCategory.Disk;

        /// <summary>
        /// The selected tests that need an object stored earlier in the same run, when no store test is selected: they would
        /// end in INDETERMINATE. Empty when there is a store test or no such test.
        /// </summary>
        public static IReadOnlyList<ITestCase> MissingStoreTest(IEnumerable<ITestCase> selected)
        {
            var list = selected.ToList();
            if (list.Any(t => t is StoreObjectTest)) return new ITestCase[0];
            return list.Where(t => t is INeedsStoredObjects).ToList();
        }

        /// <summary>The warning for <see cref="MissingStoreTest"/>, without a question. Null when there is nothing to warn about.</summary>
        public static string DescribeMissingStoreTest(IReadOnlyList<ITestCase> missing)
        {
            if (missing == null || missing.Count == 0) return null;
            var names = string.Join(", ", missing.Select(t => t.Id));
            return (missing.Count == 1 ? "This test needs" : "These tests need") + " an object stored by a store test earlier in the same run, and no store test is selected, so "
                + (missing.Count == 1 ? "it ends" : "they end") + " in INDETERMINATE: " + names + ".";
        }
    }
}
