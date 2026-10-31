using System;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static void RegisterOverviewTests()
        {
            Test("U01 overview reserves members heroes and counts wounded once", () => {
                var summary = new OverviewSummary(Calculate(Preset(Target("a", 100)),
                    Roster(Member("a", 20, 5), Member("hero", 2, 1, true)), Roster(Member("prisonerHero", 3, hero: true))));
                Equal(2, summary.Heroes); Equal(20, summary.Soldiers); Equal(6, summary.Wounded);
                Equal(22, summary.Members); Equal(98, summary.SoldierCapacity);
                Equal(100, summary.PlannedCapacity); Equal(100, summary.GameLimit); Equal(3, summary.Prisoners);
                Equal(20, summary.Active.Value); Equal(78, summary.Deficit.Value);
            });
            Test("U02 missing targets keep aggregate statistics unknown", () => {
                var summary = new OverviewSummary(Calculate(Preset(Target("a", 50), Target("removed", 50)), Roster(Member("a", 5))));
                True(summary.Active == null); True(summary.Training == null); True(summary.Deficit == null);
                True(summary.FinalTroopDeficit == null); True(summary.Excess == null); True(!summary.IsComplete);
                Equal(2, summary.TargetCount);
            });
            Test("U03 empty plan preserves ordinary capacity and explicit zero targets", () => {
                var summary = new OverviewSummary(Calculate(Preset(), Roster(Member("other", 10))));
                Equal(0, summary.TargetCount); Equal(0, summary.Active.Value); Equal(0, summary.Deficit.Value);
                Equal(100, summary.FreeSlots); Equal(10, summary.FreeOccupation); Equal(0, summary.FreeOverflow);
                Equal(100m, summary.FreePercentage); Equal(10, summary.NonTarget);
            });
            Test("U04 prisoner potential never reduces active deficit", () => {
                var summary = new OverviewSummary(Calculate(Preset(Target("a", 100)), Roster(Member("a", 10)),
                    Roster(Member("a", 8), Member("low_a", 7), Member("other", 5))));
                Equal(20, summary.Prisoners); Equal(15, summary.PotentialReinforcements);
                Equal(90, summary.Deficit.Value); Equal(10, summary.Active.Value); Equal(0, summary.Training.Value);
            });
            Test("U05 overview distinguishes training and final troop deficits", () => {
                var summary = new OverviewSummary(Calculate(Preset(Target("a", 100)), Roster(Member("a", 20), Member("low_a", 30))));
                Equal(30, summary.Training.Value); Equal(50, summary.Deficit.Value); Equal(80, summary.FinalTroopDeficit.Value);
            });
            Test("U06 automatic branches do not inflate unresolved free occupancy", () => {
                var summary = new OverviewSummary(Calculate(Preset(Target("a", 50), Target("b", 40)),
                    Roster(Member("shared", 8), Member("missing", 3))));
                Equal(0, summary.Unassigned); Equal(3, summary.Unresolved); Equal(3, summary.FreeOccupation);
                Equal(0, summary.FreeOverflow); True(!summary.IsComplete);
            });
            Test("U07 manual plan and game capacity stay separate", () => {
                var preset = new CompositionPreset("manual", "Manual", new[] { Target("a", 100) }, CapacityMode.Manual, 150);
                var summary = new OverviewSummary(Calculate(preset, Roster(Member("a", 170)), limit: 100));
                Equal(150, summary.PlannedCapacity); Equal(100, summary.GameLimit); Equal(20, summary.Excess.Value);
                Equal(20, summary.FreeOverflow);
            });
            Test("U08 overview rejects absent calculation rather than inventing zeros", () => {
                Throws<ArgumentNullException>(() => new OverviewSummary(null));
            });
        }
    }
}
