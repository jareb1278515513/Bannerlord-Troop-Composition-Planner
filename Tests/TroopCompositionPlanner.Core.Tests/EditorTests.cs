using System;
using System.Globalization;
using System.Linq;
using TroopCompositionPlanner.Core.Persistence;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static PresetEditingModel Editor(PresetEditSession draft) => new PresetEditingModel(draft, CultureInfo.InvariantCulture);
        private static void RegisterEditorTests()
        {
            Test("ED17 direct stable-id selection preserves renamed drafts with duplicate names", () => {
                using (var r = new PresetRepository()) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    e.Name = "同名"; True(e.TryAddTarget("custom", out issue)); e.Targets[0].PercentageText = "25";
                    True(e.TryCreate("同名", false, out issue)); string second = e.SelectedPresetId;
                    True(e.TryCreate("第三套", false, out issue)); string third = e.SelectedPresetId;
                    True(e.TrySelect("default", out issue)); e.Name = "守城方案"; Equal("25", e.Targets[0].PercentageText); e.Targets[0].PercentageText = "12.5";
                    True(e.TrySelect(third, out issue)); Equal("第三套", e.Name); Equal(0, e.Targets.Count);
                    True(e.TrySelect(second, out issue)); Equal("同名", e.Name);
                    True(e.TrySelect("default", out issue)); Equal("守城方案", e.Name); Equal("12.5", e.Targets[0].PercentageText);
                    True(e.TryFlush(out issue)); Commit(r, draft); Equal("守城方案", r.Configuration.ActivePreset.Name); Equal(12.5m, r.Configuration.ActivePreset.Targets[0].Percentage);
                }
            });
            Test("ED18 direct selection rejects invalid input without losing rename or changing active preset", () => {
                using (var r = new PresetRepository()) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    True(e.TryCreate("second", false, out issue)); string second = e.SelectedPresetId;
                    e.Name = "未完成改名"; True(e.TryAddTarget("custom", out issue)); e.Targets[0].PercentageText = ".";
                    True(!e.TrySelect("default", out issue)); Equal("InvalidPercentageText", issue);
                    Equal(second, e.SelectedPresetId); Equal("未完成改名", e.Name); Equal(".", e.Targets[0].PercentageText);
                    Equal("default", r.Configuration.ActivePresetId);
                    e.Targets[0].PercentageText = "25"; True(e.TrySelect("default", out issue)); e.Cancel();
                    Equal(1, r.Configuration.Presets.Count);
                }
            });
            Test("ED19 missing deleted or closed preset selection cannot flush the current draft", () => {
                using (var r = new PresetRepository()) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    e.Name = "draft only"; var before = draft.Presets[0];
                    True(!e.TrySelect("missing", out issue)); Equal("PresetNotFound", issue); True(ReferenceEquals(before, draft.Presets[0]));
                    True(e.TryCreate("second", false, out issue)); string deleted = e.SelectedPresetId; True(e.TryDelete(out issue));
                    True(!e.TrySelect(deleted, out issue)); Equal("PresetNotFound", issue);
                    e.Cancel(); True(!e.TrySelect("default", out issue)); Equal("EditSessionClosed", issue);
                }
            });
            Test("ED01 raw incomplete input never mutates saved configuration", () => {
                using (var r = AssignedRepository(10)) { var e = Editor(r.BeginEdit()); var before = r.Configuration;
                    e.Targets[0].PercentageText = "."; string issue; PresetQuotaPreview p;
                    True(!e.TryPreview(100, 2, out p, out issue)); Equal("InvalidPercentageText", issue);
                    True(ReferenceEquals(before, r.Configuration)); e.Cancel(); Equal(50m, r.Configuration.ActivePreset.Targets[0].Percentage);
                }
            });
            Test("ED02 quota preview accounts for heroes decimals and free slots", () => {
                using (var r = new PresetRepository()) { var e = Editor(r.BeginEdit()); string issue; True(e.TryAddTarget("custom", out issue));
                    e.Targets[0].PercentageText = "12.5"; PresetQuotaPreview p; True(e.TryPreview(10, 2, out p, out issue));
                    Equal(1, p.Quotas.Targets["custom"]); Equal(7, p.Quotas.FreeSlots); Equal(87.5m, p.Quotas.FreePercentage);
                    Equal(0, r.Configuration.ActivePreset.Targets.Count);
                }
            });
            Test("ED03 manual capacity over game limit is allowed and identified", () => {
                using (var r = new PresetRepository()) { var e = Editor(r.BeginEdit()); e.IsAutomatic = false; e.ManualCapacityText = "200";
                    string issue; PresetQuotaPreview p; True(e.TryPreview(100, 5, out p, out issue)); True(p.Capacity.PlannedAboveGameLimit); Equal(195, p.Quotas.FreeSlots);
                }
            });
            Test("ED04 above 100 blocks flush switch and preview without losing typed text", () => {
                using (var r = AssignedRepository(10)) { var e = Editor(r.BeginEdit()); e.Targets[0].PercentageText = "60";
                    string issue; True(!e.TryFlush(out issue)); Equal("PercentageTotalExceeded", issue);
                    True(!e.TrySelectOffset(1, out issue)); Equal("60", e.Targets[0].PercentageText);
                    e.Targets[1].PercentageText = "40"; True(e.TryFlush(out issue));
                }
            });
            Test("ED05 numbers reject grouping exponents negative and excess precision", () => {
                decimal n; foreach (var s in new[] { "1,000", "-1", "1e1", "NaN", "0.12345678901234567890123456789", "." })
                    True(!PresetEditingModel.TryPercentage(s, CultureInfo.InvariantCulture, out n));
                True(PresetEditingModel.TryPercentage("0.0000000000000000000000000001", CultureInfo.InvariantCulture, out n));
                Equal(0.0000000000000000000000000001m, n);
            });
            Test("ED06 localized decimal comma and invariant decimal dot are accepted", () => {
                decimal n; True(PresetEditingModel.TryPercentage("12,5", new CultureInfo("fr-FR"), out n)); Equal(12.5m, n);
                True(PresetEditingModel.TryPercentage("12.5", new CultureInfo("fr-FR"), out n)); Equal(12.5m, n);
            });
            Test("ED07 duplicate target rejected and removal removes only its directions", () => {
                using (var r = AssignedRepository(10)) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    True(!e.TryAddTarget("a", out issue)); Equal("DuplicateTarget", issue); True(e.RemoveTarget("a")); True(e.TryFlush(out issue));
                    Commit(r, draft); Equal("b", r.Configuration.ActivePreset.Targets[0].TroopId); Equal(0, r.Configuration.ActivePreset.TrainingAllocations.Count);
                }
            });
            Test("ED08 create copy rename switch and save preserve independent presets", () => {
                using (var r = AssignedRepository(10)) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    e.Name = "renamed"; True(e.TryCreate("copy", true, out issue)); True(e.SelectedPresetId != "test"); Equal(2, e.Targets.Count);
                    e.Targets[0].PercentageText = "25"; True(e.TrySelectOffset(1, out issue)); Equal("test", e.SelectedPresetId); Equal("50", e.Targets[0].PercentageText);
                    True(e.TryFlush(out issue)); Commit(r, draft); Equal("renamed", r.Configuration.ActivePreset.Name);
                    Equal(25m, r.Configuration.Presets.Single(p => p.Id != "test").Targets[0].Percentage);
                }
            });
            Test("ED09 delete can discard invalid current input but cannot delete final preset", () => {
                using (var r = new PresetRepository()) { var e = Editor(r.BeginEdit()); string issue; True(e.TryCreate("second", false, out issue));
                    e.ManualCapacityText = "bad"; True(e.TryDelete(out issue)); Equal("default", e.SelectedPresetId);
                    True(!e.TryDelete(out issue)); Equal("LastPresetRequired", issue);
                }
            });
            Test("ED10 unavailable capacity does not fabricate a numeric preview", () => {
                using (var r = new PresetRepository()) { var e = Editor(r.BeginEdit()); string issue; PresetQuotaPreview p;
                    True(!e.TryPreview(-1, -1, out p, out issue)); True(p == null); Equal("CapacityUnavailable", issue);
                }
            });
            Test("ED11 canceled editor cannot flush or add and saved book is untouched", () => {
                using (var r = new PresetRepository()) { var e = Editor(r.BeginEdit()); e.Name = "changed"; e.Cancel(); string issue;
                    True(!e.TryFlush(out issue)); True(!e.TryAddTarget("a", out issue)); Equal("EditSessionClosed", issue); True(r.Configuration.ActivePreset.Name != "changed");
                }
            });
            Test("ED12 editor save still rejects stale confirmed allocation revisions", () => {
                using (var r = AssignedRepository(20)) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    True(r.TryCaptureConfirmedPreset(AssignedPreset(5), out issue)); e.Name = "old"; True(e.TryFlush(out issue));
                    True(!r.TryCommit(draft, out issue)); Equal("StaleEditSession", issue); Equal(5, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                }
            });
            Test("ED13 staged search finds custom ids and names case insensitively", () => {
                using (var s = new TroopSearchOperation(new[] { new TroopSearchEntry("mod_A", "自定义兵"), new TroopSearchEntry("other", "Other") }, "MOD_a")) {
                    s.Advance(new PlannerWorkBudget(1, 1000)); True(!s.IsCompleted); True(s.Results == null);
                    s.Advance(new PlannerWorkBudget(1, 1000)); True(s.IsCompleted); Equal("mod_A", s.Results[0].Id);
                }
                using (var s = new TroopSearchOperation(new[] { new TroopSearchEntry("a", "自定义兵") }, "定义")) {
                    s.Advance(new PlannerWorkBudget(1, 1000)); Equal(1, s.Results.Count);
                }
            });
            Test("ED14 10000 entry search yields and publishes only a complete ordered result", () => {
                var entries = Enumerable.Range(0, 10000).Select(i => new TroopSearchEntry("id" + i, "Name")).ToArray();
                using (var s = new TroopSearchOperation(entries, "")) { int ticks = 0;
                    while (!s.IsCompleted) { int before = s.ScannedCount; s.Advance(new PlannerWorkBudget(128, 1000)); True(s.ScannedCount - before <= 128); ticks++; }
                    True(ticks >= 79); Equal(10000, s.Results.Count); Equal("id9999", s.Results[9999].Id);
                    var result = s.Results; s.Advance(new PlannerWorkBudget(128, 1000)); True(ReferenceEquals(result, s.Results));
                }
            });
            Test("ED15 canceled search releases data and replacement query has no old hits", () => {
                var entries = new[] { new TroopSearchEntry("a", null), new TroopSearchEntry("b", "B") };
                var old = new TroopSearchOperation(entries, "a"); old.Advance(new PlannerWorkBudget(1, 1000)); old.Dispose(); old.Advance(new PlannerWorkBudget(1, 1000)); True(old.Results == null);
                using (var next = new TroopSearchOperation(entries, "b")) { next.Advance(new PlannerWorkBudget(10, 1000)); Equal(1, next.Results.Count); Equal("b", next.Results[0].Id); }
            });
            Test("ED16 field bounds and invalid capacity cannot commit", () => {
                using (var r = new PresetRepository()) { var e = Editor(r.BeginEdit()); string issue;
                    foreach (var text in new[] { "-1", "2147483648", "1.5", "1,000", "" }) { e.ManualCapacityText = text; True(!e.TryFlush(out issue)); Equal("InvalidCapacityText", issue); }
                    e.ManualCapacityText = "0"; e.Name = " "; True(!e.TryFlush(out issue)); Equal("PresetNameRequired", issue);
                    e.Name = new string('x', 129); True(!e.TryFlush(out issue)); Equal("ConfigurationTextTooLong", issue);
                }
            });
        }
    }
}
