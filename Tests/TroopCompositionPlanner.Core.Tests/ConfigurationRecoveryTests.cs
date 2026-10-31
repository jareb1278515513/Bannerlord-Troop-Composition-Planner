using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static void RegisterConfigurationRecoveryTests()
        {
            Test("RC01 opening only queues work until the application pump consumes it", () => {
                var state = new DeferredPageLifecycle(); True(state.RequestOpen()); Equal(DeferredPageState.OpenRequested, state.State);
                True(!state.RequestOpen()); True(state.BeginOpen()); Equal(DeferredPageState.Open, state.State); True(!state.BeginOpen());
            });
            Test("RC02 cancel before mount never creates a native layer", () => {
                var state = new DeferredPageLifecycle(); state.RequestOpen(); state.RequestClose();
                Equal(DeferredPageState.Closed, state.State); True(!state.BeginOpen()); True(!state.BeginClose());
            });
            Test("RC03 close during mount is deferred rather than reentrant", () => {
                var state = new DeferredPageLifecycle(); state.RequestOpen(); state.BeginOpen(); state.RequestClose();
                Equal(DeferredPageState.CloseRequested, state.State); True(!state.RequestOpen()); True(state.BeginClose()); True(!state.BeginClose());
            });
            Test("RC04 native mount failure leaves no pending open or close", () => {
                var state = new DeferredPageLifecycle(); state.RequestOpen(); state.BeginOpen(); state.Fail();
                Equal(DeferredPageState.Closed, state.State); True(!state.BeginOpen()); True(!state.BeginClose());
            });
            Test("RC05 repeated cancellation is idempotent", () => {
                var state = new DeferredPageLifecycle(); state.RequestClose(); state.RequestOpen(); state.BeginOpen();
                for (int i = 0; i < 100; i++) state.RequestClose(); True(state.BeginClose()); Equal(DeferredPageState.Closed, state.State);
            });
            Test("RC06 many open cancel cycles cannot accumulate requests", () => {
                var state = new DeferredPageLifecycle();
                for (int i = 0; i < 1000; i++) { True(state.RequestOpen()); True(state.BeginOpen()); state.RequestClose(); True(state.BeginClose()); }
                Equal(DeferredPageState.Closed, state.State);
            });
            Test("RC07 concise actual count includes low tiers and allocated branches exactly once", () => {
                var preset = new CompositionPreset("p", "P", new[] { Target("a", 50), Target("b", 50) }, trainingAllocations:
                    new[] { new TrainingAllocation("shared", "a", 4), new TrainingAllocation("shared", "b", 3) });
                var result = CompositionCalculator.Calculate(preset, 100, Roster(Member("a", 2), Member("low_a", 5), Member("low_b", 1), Member("shared", 10)), Roster(Member("a", 50)), StandardGraph());
                var view = new TargetDetailsPresenter(); view.SetResult(result); view.SetExpanded(true);
                Equal(11, view.Rows[0].ActualCount.Value); Equal(4, view.Rows[1].ActualCount.Value);
                Equal(3, result.UnassignedAmbiguousCount); Equal(50m, view.Rows[0].Target.Percentage); Equal(50, view.Rows[0].Target.Quota);
            });
            Test("RC08 actual count distinguishes unknown from a verified zero", () => {
                var view = new TargetDetailsPresenter();
                view.SetResult(CompositionCalculator.Calculate(Preset(Target("a", 50), Target("missing", 50)), 100, Roster(), Roster(), StandardGraph())); view.SetExpanded(true);
                Equal(0, view.Rows[0].ActualCount.Value); True(!view.Rows[1].ActualCount.HasValue);
            });
            Test("RC09 prisoners never enter actual counts of the concise detail view", () => {
                var view = new TargetDetailsPresenter();
                view.SetResult(CompositionCalculator.Calculate(Preset(Target("a", 100)), 100, Roster(Member("a", 2), Member("low_a", 3)), Roster(Member("a", 99), Member("low_a", 99)), StandardGraph()));
                view.SetExpanded(true); Equal(5, view.Rows[0].ActualCount.Value);
            });
        }
    }
}
