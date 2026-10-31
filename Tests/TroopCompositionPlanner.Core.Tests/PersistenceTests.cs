using System;
using System.Globalization;
using System.Linq;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Persistence;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static string Encode(PlannerConfiguration configuration)
        {
            string payload, issue;
            True(ConfigurationCodec.TryEncode(configuration, out payload, out issue)); Equal<string>(null, issue); return payload;
        }
        private static PlannerConfiguration Decode(string payload)
        {
            PlannerConfiguration configuration; string issue;
            True(ConfigurationCodec.TryDecode(payload, out configuration, out issue)); Equal<string>(null, issue); return configuration;
        }
        private static void Commit(PresetRepository repository, PresetEditSession edit)
        { string issue; True(repository.TryCommit(edit, out issue)); Equal<string>(null, issue); }
        private static CompositionPreset AssignedPreset(int count) => new CompositionPreset("test", "Test",
            new[] { Target("a", 50), Target("b", 50) }, trainingAllocations: new[] { new TrainingAllocation("shared", "a", count) });
        private static PresetRepository AssignedRepository(int count)
        {
            var repository = new PresetRepository(); repository.Load(Encode(new PlannerConfiguration(new[] { AssignedPreset(count) }, "test")));
            return repository;
        }
        private static void PreservedFailure(string payload, string expected = null)
        {
            using (var repository = new PresetRepository())
            {
                repository.Load(payload); True(repository.IsReadOnly); True(repository.IssueCode != null);
                if (expected != null) Equal(expected, repository.IssueCode);
                Equal(0, repository.Configuration.ActivePreset.Targets.Count);
                string preserved; True(repository.TryGetSavePayload(out preserved)); True(ReferenceEquals(payload, preserved));
                Throws<InvalidOperationException>(() => repository.BeginEdit());
            }
        }
        private static void RegisterPersistenceTests()
        {
            Test("CFG01 schema 1 multi preset roundtrip preserves all fields and order", () => {
                var p = new CompositionPreset("中文<&\"", "阵容\t\n&<\"😀", new[] { Target("missing_mod_id", 12.5000m), Target("b", 0.0000000000000000000000000001m) },
                    CapacityMode.Manual, int.MaxValue, new[] { new TrainingAllocation("shared", "missing_mod_id", 123) });
                var c = new PlannerConfiguration(new[] { p, AssignedPreset(10) }, p.Id);
                string payload = Encode(c); var roundtrip = Decode(payload); var result = roundtrip.ActivePreset;
                Equal(p.Id, roundtrip.ActivePresetId); Equal(p.Name, result.Name); Equal(CapacityMode.Manual, result.CapacityMode);
                Equal(int.MaxValue, result.ManualCapacity); Equal(p.Targets[1].Percentage, result.Targets[1].Percentage);
                Equal(123, result.TrainingAllocations[0].Count); Equal("test", roundtrip.Presets[1].Id);
                Equal(payload, Encode(roundtrip));
            });
            Test("CFG02 persistence is culture independent and preserves decimal precision", () => {
                var previous = CultureInfo.CurrentCulture;
                try { CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                    var c = new PlannerConfiguration(new[] { Preset(Target("a", 99.99999999999999999999999999m)) }, "test");
                    string payload = Encode(c); True(payload.Contains("99.999"));
                    Equal(c.ActivePreset.Targets[0].Percentage, Decode(payload).ActivePreset.Targets[0].Percentage);
                } finally { CultureInfo.CurrentCulture = previous; }
            });
            Test("CFG03 editor create duplicate rename switch delete uses stable distinct ids", () => {
                using (var r = AssignedRepository(10)) {
                    var e = r.BeginEdit(); string a = e.Create("新建"), b = e.Duplicate("test", "副本"); True(a != b && b != "test");
                    Equal(10, e.Presets.Single(p => p.Id == b).TrainingAllocations[0].Count);
                    e.Rename(b, "重命名"); e.SetActive(b); e.Delete("test"); e.Delete(a); Commit(r, e);
                    Equal(b, r.Configuration.ActivePresetId); Equal("重命名", r.Configuration.ActivePreset.Name);
                    var next = r.BeginEdit(); Throws<InvalidOperationException>(() => next.Delete(b));
                    Equal(b, r.Configuration.ActivePreset.Id);
                }
            });
            Test("CFG04 canceled edits never change live configuration or cached payload", () => {
                using (var r = AssignedRepository(10)) { var before = r.Configuration; string payload; r.TryGetSavePayload(out payload);
                    var e = r.BeginEdit(); e.Rename("test", "cancel"); e.Delete(e.Create("throwaway")); e.Cancel();
                    True(ReferenceEquals(before, r.Configuration)); string after; r.TryGetSavePayload(out after); True(ReferenceEquals(payload, after));
                    string issue; True(!r.TryCommit(e, out issue)); Equal("EditSessionClosed", issue);
                }
            });
            Test("CFG05 invalid ratios reject atomically and draft remains editable", () => {
                using (var r = AssignedRepository(10)) { var before = r.Configuration; long revision = r.Revision; var e = r.BeginEdit();
                    e.Replace(new CompositionPreset("test", "Test", new[] { Target("a", 70), Target("b", 40) }));
                    string issue; True(!r.TryCommit(e, out issue)); Equal("PercentageTotalExceeded", issue);
                    True(ReferenceEquals(before, r.Configuration)); Equal(revision, r.Revision); True(!e.IsClosed);
                    e.Replace(AssignedPreset(8)); Commit(r, e); Equal(8, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                }
            });
            Test("CFG06 foreign stale closed and null edits rejected", () => {
                using (var a = new PresetRepository()) using (var b = new PresetRepository()) {
                    string issue; var old = a.BeginEdit(); True(!b.TryCommit(old, out issue)); Equal("ForeignEditSession", issue);
                    var next = a.BeginEdit(); Commit(a, next); True(!a.TryCommit(next, out issue)); Equal("EditSessionClosed", issue);
                    True(!a.TryCommit(old, out issue)); Equal("StaleEditSession", issue);
                    True(!a.TryCommit(null, out issue)); Equal("EditSessionRequired", issue);
                }
            });
            Test("CFG07 deleting active preset selects a surviving adjacent preset", () => {
                using (var r = new PresetRepository()) { var e = r.BeginEdit(); string id = e.Create("second"); e.SetActive(id); e.Delete(id);
                    Equal("default", e.ActivePresetId); Commit(r, e); Equal("default", r.Configuration.ActivePresetId); }
            });
            Test("CFG08 empty old save creates independently editable default", () => {
                using (var r = new PresetRepository()) { r.Load(null); True(!r.IsReadOnly); Equal(0, r.Configuration.ActivePreset.Targets.Count);
                    string payload; True(r.TryGetSavePayload(out payload)); Equal("default", Decode(payload).ActivePresetId); }
            });
            Test("CFG09 unavailable troop ids and missing allocation sources survive decode", () => {
                var c = new PlannerConfiguration(new[] { new CompositionPreset("missing", "Missing", new[] { Target("removed_mod", 50) },
                    trainingAllocations: new[] { new TrainingAllocation("removed_source", "removed_mod", 8) }) }, "missing");
                var p = Decode(Encode(c)).ActivePreset; Equal("removed_mod", p.Targets[0].TroopId); Equal("removed_source", p.TrainingAllocations[0].SourceTroopId);
            });
            Test("CFG10 separate repositories never share edits selection or loaded payload", () => {
                using (var a = AssignedRepository(10)) using (var b = new PresetRepository()) {
                    var e = a.BeginEdit(); e.Rename("test", "A"); Commit(a, e); Equal("default", b.Configuration.ActivePresetId);
                    string raw; a.TryGetSavePayload(out raw); b.Load(raw); var other = b.BeginEdit(); other.Rename("test", "B"); Commit(b, other);
                    Equal("A", a.Configuration.ActivePreset.Name); Equal("B", b.Configuration.ActivePreset.Name);
                }
            });
            Test("CFG11 confirmed shrink invalidates drafts and survives cancel and roundtrip", () => {
                using (var r = AssignedRepository(20)) { var canceled = r.BeginEdit(); var stale = r.BeginEdit(); string issue;
                    True(r.TryCaptureConfirmedPreset(AssignedPreset(10), out issue)); canceled.Cancel();
                    True(!r.TryCommit(stale, out issue)); Equal("StaleEditSession", issue);
                    Equal(10, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                    string payload; r.TryGetSavePayload(out payload); Equal(10, Decode(payload).ActivePreset.TrainingAllocations[0].Count);
                }
            });
            Test("CFG12 runtime settings mismatch and allocation increase cannot overwrite repository", () => {
                using (var r = AssignedRepository(10)) { var before = r.Configuration; string issue;
                    True(!r.TryCaptureConfirmedPreset(AssignedPreset(11), out issue)); Equal("RuntimeAllocationIncrease", issue);
                    True(!r.TryCaptureConfirmedPreset(new CompositionPreset("wrong", "Wrong", new TroopTarget[0]), out issue));
                    Equal("RuntimePresetMismatch", issue); True(ReferenceEquals(before, r.Configuration));
                }
            });
            Test("CFG13 temporary roster shrink is never persisted as confirmed allocation", () => {
                using (var r = AssignedRepository(20)) {
                    var source = new RefreshSource { Temporary = true, Snapshot = new PlannerSnapshot(Roster(Member("shared", 5)), Roster()) };
                    using (var refresh = Coordinator(source, r.Configuration.ActivePreset)) { refresh.Tick(0);
                        Equal(5, refresh.Result.TrainingAllocation.Allocations.Sum(a => a.Count));
                        string issue; True(r.TryCaptureConfirmedPreset(refresh.Preset, out issue));
                        Equal(20, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                        source.Temporary = false; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()); source.MemberVersion++;
                        refresh.Tick(0.2); True(r.TryCaptureConfirmedPreset(refresh.Preset, out issue)); Equal(20, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                    }
                }
            });
            Test("CFG14 automatic event shares are never written to legacy config", () => {
                using (var r = AssignedRepository(20)) {
                    var source = new RefreshSource { Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                    using (var refresh = Coordinator(source, r.Configuration.ActivePreset)) { refresh.SetForeground(false);
                        source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 7)), Roster()); source.MemberVersion++;
                        refresh.NotifyMainRosterChanged(); string issue; True(r.TryCaptureConfirmedPreset(refresh.Preset, out issue));
                        Equal(20, r.Configuration.ActivePreset.TrainingAllocations[0].Count); Equal(0, source.AllocationReads);
                    }
                }
            });
            Test("CFG15 future schema preserved read only", () => PreservedFailure(Encode(PlannerConfiguration.CreateDefault()).Replace("schema=\"1\"", "schema=\"2\""), "UnsupportedSchema"));
            Test("CFG16 corrupt empty and truncated payloads preserved", () => {
                PreservedFailure(""); PreservedFailure("<planner"); PreservedFailure("not xml");
            });
            Test("CFG17 unknown elements attributes namespaces and enum values fail closed", () => {
                string p = Encode(PlannerConfiguration.CreateDefault());
                PreservedFailure(p.Replace("<planner ", "<planner future=\"1\" "));
                PreservedFailure(p.Replace("</planner>", "<future /></planner>"));
                PreservedFailure(p.Replace("Automatic", "0")); PreservedFailure(p.Replace("<planner ", "<planner xmlns=\"urn:future\" "));
            });
            Test("CFG18 DTD entity and external entity input rejected", () => {
                PreservedFailure("<!DOCTYPE planner [<!ENTITY x 'boom'>]>" + Encode(PlannerConfiguration.CreateDefault()));
                PreservedFailure("<!DOCTYPE planner SYSTEM 'file:///definitely-not-opened'>" + Encode(PlannerConfiguration.CreateDefault()));
            });
            Test("CFG19 oversize input is rejected while exact original reference is retained", () => {
                PreservedFailure(new string('x', ConfigurationCodec.MaxPayloadCharacters + 1), "PayloadTooLarge");
            });
            Test("CFG20 invalid XML characters cannot partially commit", () => {
                using (var r = new PresetRepository()) { var before = r.Configuration; var e = r.BeginEdit(); e.Rename("default", "bad\u0001");
                    string issue; True(!r.TryCommit(e, out issue)); Equal("InvalidConfigurationText", issue); True(ReferenceEquals(before, r.Configuration)); True(!e.IsClosed);
                    e.Rename("default", "valid"); Commit(r, e);
                }
            });
            Test("CFG21 duplicate ids targets allocations and missing active preset rejected", () => {
                string encoded, issue;
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { AssignedPreset(1), AssignedPreset(2) }, "test"), out encoded, out issue)); Equal("DuplicatePresetId", issue);
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { Preset(Target("a", 20), Target("a", 30)) }, "test"), out encoded, out issue)); Equal("DuplicateTarget", issue);
                var duplicate = new CompositionPreset("test", "Test", new[] { Target("a", 50) }, trainingAllocations: new[] { new TrainingAllocation("s", "a", 1), new TrainingAllocation("s", "a", 2) });
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { duplicate }, "test"), out encoded, out issue)); Equal("DuplicateAllocation", issue);
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { AssignedPreset(1) }, "absent"), out encoded, out issue)); Equal("ActivePresetMissing", issue);
                string valid = Encode(new PlannerConfiguration(new[] { AssignedPreset(1) }, "test"));
                PreservedFailure(valid.Replace("active=\"test\"", "active=\"absent\""));
                PreservedFailure(valid.Replace("percent=\"50\"", "percent=\"60\""));
            });
            Test("CFG22 malformed numbers overflow precision loss and negative counts rejected", () => {
                string p = Encode(new PlannerConfiguration(new[] { AssignedPreset(1) }, "test"));
                foreach (string number in new[] { "NaN", "-1", "1,5", "1e1", "100.0000000000000000000000000001" })
                    PreservedFailure(p.Replace("percent=\"50\"", "percent=\"" + number + "\""));
                PreservedFailure(p.Replace("count=\"1\"", "count=\"-1\""));
                PreservedFailure(p.Replace("capacity=\"0\"", "capacity=\"2147483648\""));
                string single = Encode(new PlannerConfiguration(new[] { Preset(Target("a", 1)) }, "test"));
                PreservedFailure(single.Replace("percent=\"1\"", "percent=\"0.12345678901234567890123456789\""), "InvalidPayload");
            });
            Test("CFG23 stable save preparation reuses cached payload and revision", () => {
                using (var r = AssignedRepository(10)) { long revision = r.Revision; string before; r.TryGetSavePayload(out before);
                    for (int i = 0; i < 10000; i++) { string issue, after; True(r.TryCaptureConfirmedPreset(r.Configuration.ActivePreset, out issue)); True(r.TryGetSavePayload(out after)); True(ReferenceEquals(before, after)); }
                    Equal(revision, r.Revision);
                }
            });
            Test("CFG24 disposal releases payload and invalidates outstanding editors", () => {
                var r = new PresetRepository(); var e = r.BeginEdit(); r.Dispose(); r.Dispose(); string issue, payload;
                True(!r.TryCommit(e, out issue)); Equal("RepositoryDisposed", issue); True(!r.TryGetSavePayload(out payload)); Equal<string>(null, payload);
                True(r.Configuration == null); Throws<ObjectDisposedException>(() => r.BeginEdit()); Throws<ObjectDisposedException>(() => r.Load(null));
            });
            Test("CFG25 load failure has no trustworthy payload and forbids editing saving", () => {
                using (var r = AssignedRepository(10)) { var e = r.BeginEdit(); r.MarkLoadFailed(); True(r.IsReadOnly); string payload, issue;
                    True(!r.TryGetSavePayload(out payload)); True(!r.TryCommit(e, out issue)); Equal("ConfigurationLoadFailed", issue); r.Load(null); True(!r.IsReadOnly);
                }
            });
            Test("CFG26 editor bounds and closed operations are enforced", () => {
                using (var r = new PresetRepository()) { var e = r.BeginEdit(); for (int i = 1; i < ConfigurationValidator.MaxPresets; i++) e.Create("p");
                    Throws<InvalidOperationException>(() => e.Create("overflow")); e.Cancel();
                    Throws<InvalidOperationException>(() => e.Create("closed")); Throws<InvalidOperationException>(() => e.SetActive("default"));
                    Throws<InvalidOperationException>(() => e.Rename("default", "closed"));
                }
            });
            Test("CFG27 encode character bound rejects large valid configuration before commit", () => {
                var targets = Enumerable.Range(0, ConfigurationValidator.MaxTargetsPerPreset).Select(i => Target(new string('x', 240) + i, 0)).ToArray();
                var config = new PlannerConfiguration(Enumerable.Range(0, 6).Select(i => new CompositionPreset("p" + i, "large", targets)), "p0");
                string payload, issue; True(!ConfigurationCodec.TryEncode(config, out payload, out issue)); Equal("PayloadTooLarge", issue); Equal<string>(null, payload);
            });
            Test("CFG28 streaming decoder enforces collection limits", () => {
                string p = Encode(PlannerConfiguration.CreateDefault());
                string repeated = string.Concat(Enumerable.Range(0, ConfigurationValidator.MaxTargetsPerPreset + 1).Select(i => "<target id=\"t" + i + "\" percent=\"0\" />"));
                PreservedFailure(p.Replace("<targets />", "<targets>" + repeated + "</targets>"), "InvalidPayload");
                string block = p.Substring(p.IndexOf("<preset ", StringComparison.Ordinal)); block = block.Substring(0, block.IndexOf("</preset>", StringComparison.Ordinal) + "</preset>".Length);
                PreservedFailure(p.Replace(block, string.Concat(Enumerable.Repeat(block, ConfigurationValidator.MaxPresets + 1))), "InvalidPayload");
                repeated = string.Concat(Enumerable.Range(0, ConfigurationValidator.MaxAllocationsPerPreset + 1).Select(i => "<allocation source=\"s" + i + "\" target=\"t\" count=\"0\" />"));
                PreservedFailure(p.Replace("<allocations />", "<allocations>" + repeated + "</allocations>"), "InvalidPayload");
            });
            Test("CFG29 allocation removal and inactive settings are preserved", () => {
                using (var r = AssignedRepository(10)) { var e = r.BeginEdit(); string extra = e.Duplicate("test", "inactive"); Commit(r, e); string issue;
                    var current = r.Configuration.ActivePreset;
                    True(r.TryCaptureConfirmedPreset(new CompositionPreset(current.Id, current.Name, current.Targets), out issue));
                    Equal(0, r.Configuration.ActivePreset.TrainingAllocations.Count); Equal(10, r.Configuration.Presets.Single(p => p.Id == extra).TrainingAllocations[0].Count);
                }
            });
            Test("CFG30 reload invalidates stale drafts and failed capture cannot save stale allocation", () => {
                using (var r = AssignedRepository(10)) { var old = r.BeginEdit(); r.Load(null); string issue; True(!r.TryCommit(old, out issue)); Equal("StaleEditSession", issue);
                    r.MarkCaptureFailed(); string payload; True(!r.TryGetSavePayload(out payload)); True(r.IsReadOnly); Equal("ConfigurationCaptureFailed", r.IssueCode);
                }
            });
            Test("CFG31 failed editor save cannot lose a pending confirmed reduction", () => {
                using (var r = AssignedRepository(20)) { string issue; True(r.TryCaptureConfirmedPreset(AssignedPreset(7), out issue));
                    var e = r.BeginEdit(); e.Rename("test", "bad\u0001"); True(!r.TryCommit(e, out issue)); e.Cancel();
                    string first, second; True(r.TryGetSavePayload(out first)); True(r.TryGetSavePayload(out second));
                    Equal(7, Decode(first).ActivePreset.TrainingAllocations[0].Count); True(ReferenceEquals(first, second));
                }
            });
            Test("CFG32 validation bounds null members and invalid modes remain recoverable", () => {
                string payload, issue;
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new CompositionPreset[] { null }, "x"), out payload, out issue)); Equal("PresetRequired", issue);
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { Preset(new TroopTarget[] { null }) }, "test"), out payload, out issue)); Equal("NullTarget", issue);
                var invalid = new CompositionPreset("test", "Test", new TroopTarget[0], (CapacityMode)99);
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { invalid }, "test"), out payload, out issue)); Equal("InvalidCapacityMode", issue);
                invalid = new CompositionPreset("test", new string('x', ConfigurationValidator.MaxNameLength + 1), new TroopTarget[0]);
                True(!ConfigurationCodec.TryEncode(new PlannerConfiguration(new[] { invalid }, "test"), out payload, out issue)); Equal("ConfigurationTextTooLong", issue);
            });
            Test("CFG33 corrupt reload preserves original payload over an older dirty state", () => {
                using (var r = AssignedRepository(20)) { string issue; True(r.TryCaptureConfirmedPreset(AssignedPreset(7), out issue));
                    var e = r.BeginEdit(); string raw = "<future unsupported='data'/>"; r.Load(raw);
                    True(!r.TryCommit(e, out issue)); string saved; True(r.TryGetSavePayload(out saved)); True(ReferenceEquals(raw, saved));
                }
            });
        }
    }
}
