using System;
using System.Diagnostics;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static TroopDefinition Troop(string id, params string[] upgrades) => new TroopDefinition(id, upgrades);
        private static UpgradeTreeAnalyzer Graph(params TroopDefinition[] definitions) => new UpgradeTreeAnalyzer(definitions);
        private static UpgradeTreeAnalyzer StandardGraph() => Graph(Troop("a"), Troop("b"), Troop("low_a", "a"),
            Troop("low_b", "b"), Troop("shared", "a", "b"), Troop("other"), new TroopDefinition("hero", new string[0], true));

        private static void RegisterGraphTests()
        {
            Test("T07 reverse chain classification", () => {
                var graph = Graph(Troop("root", "mid"), Troop("mid", "a"), Troop("a"));
                var classifier = new TroopClassifier(graph, new[] { "a" });
                Equal(TroopStatus.Training, classifier.Classify("root").Status);
                Equal(TroopStatus.Target, classifier.Classify("a").Status);
                Equal(2, graph.GetAncestors("a").Count);
            });
            Test("T08 shared precursor is ambiguous", () => {
                var classifier = new TroopClassifier(StandardGraph(), new[] { "a", "b" });
                var result = classifier.Classify("shared");
                Equal(TroopStatus.Ambiguous, result.Status); Equal(2, result.ReachableTargetIds.Count);
            });
            Test("B05 direct target wins over training", () => {
                var classifier = new TroopClassifier(Graph(Troop("a", "b"), Troop("b")), new[] { "a", "b" });
                Equal(TroopStatus.Target, classifier.Classify("a").Status);
                Equal("a", classifier.Classify("a").ReachableTargetIds.Single());
            });
            Test("B06 diamond and duplicate edges deduplicate", () => {
                var graph = Graph(Troop("root", "left", "right", "left"), Troop("left", "a"), Troop("right", "a"), Troop("a"));
                Equal(4, graph.EdgeCount); Equal(3, graph.GetAncestors("a").Count);
                Equal(TroopStatus.Training, new TroopClassifier(graph, new[] { "a" }).Classify("root").Status);
            });
            Test("B06 cycles terminate and propagate uncertainty", () => {
                var graph = Graph(Troop("before", "x"), Troop("x", "y"), Troop("y", "x", "a"), Troop("a"));
                Equal(2, graph.Diagnostics.Count(d => d.Code == "UpgradeCycle"));
                var classifier = new TroopClassifier(graph, new[] { "a" });
                Equal(TroopStatus.Unresolved, classifier.Classify("before").Status);
                Equal(TroopStatus.Target, classifier.Classify("a").Status);
                Equal(3, graph.GetAncestors("a").Count);
            });
            Test("B06 missing edge and null data stay unresolved", () => {
                var graph = Graph(Troop("root", "broken"), Troop("broken", "missing", "a"),
                    new TroopDefinition("no_data", null), Troop("a"));
                var classifier = new TroopClassifier(graph, new[] { "a" });
                Equal(TroopStatus.Unresolved, classifier.Classify("root").Status);
                Equal(TroopStatus.Unresolved, classifier.Classify("no_data").Status);
                Equal(TroopStatus.Unresolved, classifier.Classify("absent").Status);
                True(graph.Diagnostics.Any(d => d.ReferencedId == "missing"));
            });
            Test("B07 terminal valid troop is non target", () => {
                var graph = StandardGraph();
                Equal(TroopStatus.NonTarget, new TroopClassifier(graph, new[] { "a" }).Classify("other").Status);
                Equal(0, graph.Diagnostics.Count);
            });
            Test("heroes always precede target status", () => {
                var classifier = new TroopClassifier(StandardGraph(), new[] { "hero", "a" });
                Equal(TroopStatus.Hero, classifier.Classify("hero").Status);
                Equal(TroopStatus.Hero, classifier.Classify("unknown_hero", true).Status);
                True(classifier.MissingTargetIds.Contains("hero"));
            });
            Test("graph rejects duplicate IDs", () => Throws<ArgumentException>(() => Graph(Troop("a"), Troop("a"))));
            Test("self cycle does not contaminate disconnected troops", () => {
                var graph = Graph(Troop("loop", "loop"), Troop("clean", "a"), Troop("a"));
                var classifier = new TroopClassifier(graph, new[] { "a" });
                Equal(TroopStatus.Unresolved, classifier.Classify("loop").Status);
                Equal(TroopStatus.Training, classifier.Classify("clean").Status);
                Equal(1, graph.Diagnostics.Count(d => d.Code == "UpgradeCycle"));
            });
            Test("200 random DAGs agree with independent forward traversal", () => {
                var random = new Random(148);
                for (int sample = 0; sample < 200; sample++) {
                    const int size = 30;
                    var children = new int[size][];
                    for (int i = 0; i < size; i++) children[i] = Enumerable.Range(i + 1, size - i - 1)
                        .Where(j => random.Next(10) == 0).ToArray();
                    var graph = new UpgradeTreeAnalyzer(Enumerable.Range(0, size).Select(i =>
                        Troop("n" + i, children[i].Select(j => "n" + j).ToArray())));
                    int[] selected = { 12, 20, 29 };
                    var classifier = new TroopClassifier(graph, selected.Select(i => "n" + i));
                    for (int i = 0; i < size; i++) {
                        if (selected.Contains(i)) { Equal(TroopStatus.Target, classifier.Classify("n" + i).Status); continue; }
                        var visited = new System.Collections.Generic.HashSet<int>();
                        var queue = new System.Collections.Generic.Queue<int>(); queue.Enqueue(i);
                        while (queue.Count > 0) foreach (int child in children[queue.Dequeue()])
                            if (visited.Add(child)) queue.Enqueue(child);
                        var expected = selected.Where(visited.Contains).Select(j => "n" + j)
                            .OrderBy(id => id, StringComparer.Ordinal).ToArray();
                        var actual = classifier.Classify("n" + i);
                        Equal(string.Join(",", expected), string.Join(",", actual.ReachableTargetIds));
                        Equal(expected.Length == 0 ? TroopStatus.NonTarget : expected.Length == 1 ?
                            TroopStatus.Training : TroopStatus.Ambiguous, actual.Status);
                    }
                }
            });
            Test("B17 iterative graph handles 1000 5000 10000 nodes", () => {
                foreach (int size in new[] { 1000, 5000, 10000 }) {
                    var watch = Stopwatch.StartNew();
                    var graph = new UpgradeTreeAnalyzer(Enumerable.Range(0, size).Select(i =>
                        Troop("n" + i, i + 1 < size ? new[] { "n" + (i + 1) } : new string[0])));
                    var classifier = new TroopClassifier(graph, new[] { "n" + (size - 1) });
                    Equal(TroopStatus.Training, classifier.Classify("n0").Status);
                    Equal(size - 1, graph.GetAncestors("n" + (size - 1)).Count);
                    Console.WriteLine("METRIC synthetic_graph nodes=" + size + " edges=" + graph.EdgeCount + " elapsed_ms=" + watch.ElapsedMilliseconds);
                }
            });
        }
    }
}
