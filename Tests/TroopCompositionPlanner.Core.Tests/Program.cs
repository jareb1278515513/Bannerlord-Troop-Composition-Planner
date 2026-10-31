using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static readonly List<KeyValuePair<string, Action>> Cases = new List<KeyValuePair<string, Action>>();
        private static void Test(string name, Action body) => Cases.Add(new KeyValuePair<string, Action>(name, body));
        private static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception("Expected " + expected + ", received " + actual);
        }
        private static void True(bool value) { if (!value) throw new Exception("Expected true"); }
        private static void Throws<T>(Action body) where T : Exception
        {
            try { body(); } catch (T) { return; }
            throw new Exception("Expected " + typeof(T).Name);
        }
        private static CompositionPreset Preset(params TroopTarget[] targets) => new CompositionPreset("test", "Test", targets);
        private static TroopTarget Target(string id, decimal percentage) => new TroopTarget(id, percentage);

        private static int Main()
        {
            RegisterCapacityTests();
            RegisterGraphTests();
            RegisterSchedulingTests();
            RegisterCompositionTests();
            RegisterAutomaticTrainingTests();
            RegisterRefreshTests();
            RegisterOverviewTests();
            RegisterTargetDetailsTests();
            RegisterMemberStatusTests();
            RegisterPrisonerStatusTests();
            RegisterPersistenceTests();
            RegisterEditorTests();
            RegisterTrainingEditorTests();
            RegisterEditorPageTests();
            RegisterConfigurationRecoveryTests();
            RegisterPerformanceTests();
            int failed = 0;
            var watch = Stopwatch.StartNew();
            foreach (var item in Cases)
            {
                try { item.Value(); Console.WriteLine("PASS " + item.Key); }
                catch (Exception exception) { failed++; Console.WriteLine("FAIL " + item.Key + ": " + exception); }
            }
            Console.WriteLine("RESULT total=" + Cases.Count + " passed=" + (Cases.Count - failed) +
                " failed=" + failed + " elapsed_ms=" + watch.ElapsedMilliseconds);
            return failed == 0 ? 0 : 1;
        }

        private static void RegisterCapacityTests()
        {
            Test("T01 exact full allocation", () => {
                var result = QuotaCalculator.Calculate(Preset(Target("a", 40), Target("b", 35), Target("c", 15), Target("d", 10)), 250);
                Equal(100, result.Targets["a"]); Equal(88, result.Targets["b"]); Equal(37, result.Targets["c"]); Equal(25, result.Targets["d"]); Equal(0, result.FreeSlots);
            });
            Test("T02 free bucket participates in rounding", () => {
                var result = QuotaCalculator.Calculate(Preset(Target("a", 35), Target("b", 30), Target("c", 15), Target("d", 10)), 101);
                Equal(10, result.FreeSlots); Equal(36, result.Targets["a"]); Equal(101, result.Targets.Values.Sum() + result.FreeSlots);
            });
            Test("T03 empty and zero plans", () => {
                Equal(123, QuotaCalculator.Calculate(Preset(), 123).FreeSlots);
                var result = QuotaCalculator.Calculate(Preset(Target("zero", 0)), 123);
                Equal(0, result.Targets["zero"]); Equal(123, result.FreeSlots);
            });
            Test("T04 totals above 100 rejected", () => {
                var preset = Preset(Target("a", 80), Target("b", 21));
                True(PresetValidator.Validate(preset).Any(i => i.Code == "PercentageTotalExceeded"));
                Throws<ArgumentException>(() => QuotaCalculator.Calculate(preset, 100));
            });
            Test("T05 automatic capacity changes", () => {
                Equal(95, CapacityCalculator.Calculate(CapacityMode.Automatic, 100, 5).SoldierCapacity);
                Equal(145, CapacityCalculator.Calculate(CapacityMode.Automatic, 150, 5).SoldierCapacity);
            });
            Test("T06 hero reservation", () => Equal(93, CapacityCalculator.Calculate(CapacityMode.Automatic, 100, 7).SoldierCapacity));
            Test("B02 zero and hero overflow", () => {
                var result = CapacityCalculator.Calculate(CapacityMode.Automatic, 0, 5);
                Equal(0, result.SoldierCapacity); Equal(5, result.HeroOverflow);
                Equal(0, QuotaCalculator.Calculate(Preset(Target("a", 50)), 0).FreeSlots);
            });
            Test("B02 manual above game limit", () => {
                var result = CapacityCalculator.Calculate(CapacityMode.Manual, 100, 5, 150);
                True(result.PlannedAboveGameLimit); Equal(145, result.SoldierCapacity);
            });
            Test("B01 decimal percentage", () => {
                var result = QuotaCalculator.Calculate(Preset(Target("a", 12.5m)), 8);
                Equal(1, result.Targets["a"]); Equal(7, result.FreeSlots);
            });
            Test("B01 duplicate and negative rejected", () => {
                True(PresetValidator.Validate(Preset(Target("a", 10), Target("a", 20))).Any(i => i.Code == "DuplicateTarget"));
                True(PresetValidator.Validate(Preset(Target("a", -1))).Any(i => i.Code == "InvalidPercentage"));
                True(PresetValidator.Validate(Preset(Target("a", decimal.MaxValue))).Any(i => i.Code == "InvalidPercentage"));
            });
            Test("B03 stable ties independent of input order", () => {
                var a = QuotaCalculator.Calculate(Preset(Target("b", 50), Target("a", 50)), 1);
                var b = QuotaCalculator.Calculate(Preset(Target("a", 50), Target("b", 50)), 1);
                Equal(1, a.Targets["a"]); Equal(a.Targets["a"], b.Targets["a"]);
                Equal(1, QuotaCalculator.Calculate(Preset(Target("a", 50)), 1).Targets["a"]);
            });
            Test("capacity rejects invalid values", () => {
                Throws<ArgumentOutOfRangeException>(() => CapacityCalculator.Calculate((CapacityMode)99, 1, 0));
                Throws<ArgumentOutOfRangeException>(() => CapacityCalculator.Calculate(CapacityMode.Automatic, -1, 0));
                Throws<ArgumentOutOfRangeException>(() => CapacityCalculator.Calculate(CapacityMode.Automatic, 1, -1));
            });
            Test("quota int max and tiny decimal preserve capacity", () => {
                var result = QuotaCalculator.Calculate(Preset(Target("a", 99.99999999999999999999999999m), Target("b", 0.00000000000000000000000001m)), int.MaxValue);
                Equal(int.MaxValue, result.Targets.Values.Sum() + result.FreeSlots); Equal(0, result.Targets["b"]);
            });
            Test("tiny percentage above 100 is rejected without rounding away", () => {
                var preset = Preset(Target("a", 100), Target("b", 0.0000000000000000000000000001m));
                True(PresetValidator.Validate(preset).Any(i => i.Code == "PercentageTotalExceeded"));
                Throws<ArgumentException>(() => QuotaCalculator.Calculate(preset, 100));
            });
            Test("tiny decimal free complement conserves full int capacity", () => {
                var result = QuotaCalculator.Calculate(Preset(Target("a", 0.0000000000000000000000000001m)), int.MaxValue);
                Equal(0, result.Targets["a"]); Equal(int.MaxValue, result.FreeSlots);
            });
            Test("preset copies input arrays and exposes read only targets", () => {
                var inputs = new[] { Target("a", 100) }; var preset = Preset(inputs);
                inputs[0] = Target("b", 100);
                Equal("a", preset.Targets[0].TroopId);
                Throws<NotSupportedException>(() => ((IList<TroopTarget>)preset.Targets).Add(Target("b", 0)));
            });
            Test("quota conservation over 3000 deterministic random plans", () => {
                var random = new Random(481);
                for (int i = 0; i < 3000; i++) {
                    int left = 10000; var targets = new List<TroopTarget>();
                    for (int j = 0; j < 8; j++) { int value = random.Next(left + 1); left -= value; targets.Add(Target("id_" + j, value / 100m)); }
                    int capacity = random.Next(10000); var preset = Preset(targets.ToArray());
                    var result = QuotaCalculator.Calculate(preset, capacity);
                    Equal(capacity, result.Targets.Values.Sum() + result.FreeSlots);
                    foreach (var target in targets) {
                        decimal quota = capacity * target.Percentage / 100;
                        True(result.Targets[target.TroopId] == decimal.Floor(quota) || result.Targets[target.TroopId] == decimal.Ceiling(quota));
                    }
                    var reversed = QuotaCalculator.Calculate(Preset(targets.AsEnumerable().Reverse().ToArray()), capacity);
                    foreach (var target in targets) Equal(result.Targets[target.TroopId], reversed.Targets[target.TroopId]);
                }
            });
        }
    }
}
