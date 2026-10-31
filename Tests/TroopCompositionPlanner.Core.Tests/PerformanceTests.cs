using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static void RegisterPerformanceTests()
        {
            Test("P09 synthetic cold and warm refresh metrics at 1000 5000 10000 nodes", () => {
                foreach (int size in new[] { 1000, 5000, 10000 })
                {
                    var definitions = Enumerable.Range(0, size).Select(i => new TroopDefinition("p" + i,
                        i % 100 == 99 ? new string[0] : new[] { "p" + (i + 1) })).ToArray();
                    int targetCount = Math.Min(size / 100, 20);
                    var preset = Preset(Enumerable.Range(0, targetCount).Select(i => Target("p" + (i * 100 + 99), 100m / targetCount)).ToArray());
                    var cold = Stopwatch.StartNew();
                    var graph = new UpgradeTreeAnalyzer(definitions);
                    var source = new RefreshSource { Graph = graph, Limit = 1000,
                        Snapshot = new PlannerSnapshot(new RosterSnapshot(Enumerable.Range(0, 500).Select(i => Member("p" + i, 1))), Roster()) };
                    var refresh = Coordinator(source, preset); refresh.Tick(0); cold.Stop();
                    Equal(PlannerRefreshStatus.Ready, refresh.Status);
                    var durations = new List<double>();
                    for (int i = 0; i < 100; i++)
                    {
                        source.Limit++;
                        var hot = Stopwatch.StartNew(); refresh.Tick(PlannerRefreshCoordinator.PollSeconds); hot.Stop();
                        durations.Add(hot.Elapsed.TotalMilliseconds);
                        Equal(PlannerRefreshStatus.Ready, refresh.Status); Equal(source.Limit, refresh.Result.Capacity.GameLimit);
                    }
                    Equal(1, source.GraphReads); Equal(101, source.Reads);
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "METRIC core_refresh nodes={0} targets={1} roster_rows=500 cold_ms={2:F3} warm_mean_ms={3:F3} warm_max_ms={4:F3} samples=100",
                        size, targetCount, cold.Elapsed.TotalMilliseconds, durations.Average(), durations.Max()));
                    refresh.Dispose();
                }
                // Timing is descriptive, not a portable FPS assertion or runtime acceptance.
            });
        }
    }
}
