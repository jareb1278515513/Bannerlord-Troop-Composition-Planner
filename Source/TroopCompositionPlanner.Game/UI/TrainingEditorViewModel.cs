using System;
using System.Globalization;
using System.Linq;
using TaleWorlds.Library;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Core.Refresh;
using TroopCompositionPlanner.Game.GameIntegration;

namespace TroopCompositionPlanner.Game.UI
{
    public sealed class TrainingEditorViewModel : ViewModel
    {
        private CampaignPlannerSession session;
        private PresetEditingModel model;
        private UpgradeTreeAnalyzer graph;
        private UpgradeRouteOperation route;
        private long revision;
        private string presetId, sourceId, sourceName, targetId, nextEnd, routeText = "";
        private int? available;
        private bool locked;
        internal Action<string> ReportError;
        [DataSourceProperty] public string PickText => PlannerText.Get("training_pick");
        [DataSourceProperty] public string TitleText => PlannerText.Get("training_title");
        [DataSourceProperty] public string CountLabel => PlannerText.Get("training_count_label");
        [DataSourceProperty] public string NextRouteText => PlannerText.Get("training_next_route");
        [DataSourceProperty] public string ClearText => PlannerText.Get("training_clear");
        [DataSourceProperty] public string RouteText => routeText;
        [DataSourceProperty] public bool CanAssign => !locked && model != null && available.HasValue && route != null && route.IsAmbiguous && route.Reaches(targetId);
        [DataSourceProperty] public string CountText {
            get => model != null && sourceId != null && targetId != null ? model.GetAllocationText(sourceId, targetId) : "0";
            set { Guard(() => { if (!CanAssign || value == CountText) return; string issue;
                if (!model.TrySetAllocationText(sourceId, targetId, value, out issue)) ReportError?.Invoke(issue);
                Notify(); }); }
        }
        [DataSourceProperty] public string SourceText {
            get {
                if (sourceId == null) return PlannerText.Get("training_no_source");
                long total = 0; bool valid = true;
                foreach (var a in model.Allocations.Where(a => a.SourceId == sourceId)) {
                    int count;
                    if (a.CountText == null || a.CountText.Length > 10 || !int.TryParse(a.CountText, NumberStyles.None, CultureInfo.InvariantCulture, out count)) { valid = false; break; }
                    total += count;
                }
                return PlannerText.Get(valid && available.HasValue && total > available.Value ? "training_source_over" : "training_source", "NAME", sourceName, "ID", sourceId,
                    "AVAILABLE", available.HasValue ? available.Value.ToString() : PlannerText.Get("unknown"),
                    "TOTAL", valid ? total.ToString() : PlannerText.Get("unknown"));
            }
        }
        internal void Configure(CampaignPlannerSession owner, PresetEditingModel next, string target)
        {
            if (next == null) { Clear(); return; }
            bool rebuild = !ReferenceEquals(model, next) || presetId != next.SelectedPresetId || revision != next.TargetRevision;
            session = owner; model = next; targetId = target;
            if (rebuild) {
                presetId = next.SelectedPresetId; revision = next.TargetRevision;
                StartRoute();
            }
            else if (route != null && route.IsCompleted) ShowPage(targetId);
            Notify();
        }
        internal void SelectSource(string id, string name)
        {
            if (locked || model == null) return;
            sourceId = id; sourceName = name; UpgradeTreeAnalyzer ready; int count;
            available = session.TryReadTrainingSource(id, out ready, out count) ? (int?)count : null;
            graph = ready; StartRoute(); Notify();
        }
        private void StartRoute()
        {
            route?.Dispose(); route = null; nextEnd = null;
            if (graph != null && sourceId != null && model != null)
                route = new UpgradeRouteOperation(graph, sourceId, model.Targets.Select(t => t.TroopId));
            routeText = PlannerText.Get(sourceId == null ? "training_no_source" : "training_working");
        }
        internal void SetLocked(bool value) { locked = value; OnPropertyChanged(nameof(CanAssign)); }
        internal void Tick()
        {
            if (route == null || model == null) return;
            UpgradeTreeAnalyzer current;
            if (!session.TryGetTrainingGraph(out current) || !ReferenceEquals(graph, current)) {
                route.Dispose(); route = null; available = null; routeText = PlannerText.Get("training_data_changed"); Notify(); return;
            }
            if (route.IsCompleted) return;
            route.Advance(new PlannerWorkBudget(256, 0.5));
            if (route.IsCompleted) { ShowPage(targetId); Notify(); }
        }
        private void ShowPage(string end)
        {
            var page = route?.ReadPage(end);
            nextEnd = page?.NextEndId;
            string key = route == null || !route.IsReliable ? "training_uncertain" :
                !route.Reaches(targetId) ? "training_no_route" : !route.IsAmbiguous ? "training_automatic" : "training_route";
            routeText = PlannerText.Get(key, "PATH", page == null ? "" : string.Join("\n→ ", page.Nodes),
                "SOURCE", sourceId ?? "", "TARGET", targetId ?? "", "MORE", nextEnd == null ? "" : PlannerText.Get("training_more"));
        }
        public void ExecuteNextRoute() => Guard(() => { if (locked || route == null || !route.IsCompleted) return; ShowPage(nextEnd ?? targetId); Notify(); });
        public void ExecuteClear() => Guard(() => { if (locked || model == null) return; model.ClearAllocations(); Notify(); });
        private void Notify()
        { OnPropertyChanged(nameof(SourceText)); OnPropertyChanged(nameof(CountText)); OnPropertyChanged(nameof(CanAssign)); OnPropertyChanged(nameof(RouteText)); }
        internal void Clear()
        {
            route?.Dispose(); route = null; graph = null; model = null; session = null; available = null;
            sourceId = sourceName = targetId = presetId = nextEnd = null; locked = false; routeText = ""; Notify();
        }
        private static void Guard(Action action) { try { action(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        public override void OnFinalize() { try { Clear(); ReportError = null; } finally { base.OnFinalize(); } }
    }
}
