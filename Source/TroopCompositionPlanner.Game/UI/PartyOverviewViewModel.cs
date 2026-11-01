using System;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Game.UI
{
    public sealed class PartyOverviewViewModel : ViewModel
    {
        [DataSourceProperty] public PresetEditorViewModel Editor { get; } = new PresetEditorViewModel();
        public PartyOverviewViewModel() { Editor.VisibilityChanged = () => OnPropertyChanged(nameof(ShowOverviewDetails)); }
        [DataSourceProperty] public bool ShowOverviewDetails => IsExpanded && !Editor.IsOpen;
        private bool visible, expanded;
        private string capacity = "", members = "", targets = "", deficit = "", free = "", uncertain = "", prisoners = "", status = "";
        private string scheme = "", soldiers = "", ratio = "", overflow = "";
        private string prisonerTypes = "", prisonerOther = "", prisonerReady = "";
        private string configurationStatus = "";
        [DataSourceProperty] public string ConfigurationStatusText { get => configurationStatus; set => SetText(ref configurationStatus, value, nameof(ConfigurationStatusText)); }
        [DataSourceProperty] public bool IsVisible { get => visible; set { if (visible == value) return; visible = value; OnPropertyChangedWithValue(value, nameof(IsVisible)); } }
        [DataSourceProperty] public bool IsExpanded { get => expanded; set { if (expanded == value) return; expanded = value; TargetDetails.SetExpanded(value && IsVisible); OnPropertyChangedWithValue(value, nameof(IsExpanded)); OnPropertyChanged(nameof(ShowOverviewDetails)); OnPropertyChanged(nameof(ToggleText)); } }
        [DataSourceProperty] public TargetDetailsViewModel TargetDetails { get; } = new TargetDetailsViewModel();
        [DataSourceProperty] public string ToggleText => PlannerText.Get(IsExpanded ? "close" : "title");
        [DataSourceProperty] public string SchemeText { get => scheme; set => SetText(ref scheme, value, nameof(SchemeText)); }
        [DataSourceProperty] public string SoldiersText { get => soldiers; set => SetText(ref soldiers, value, nameof(SoldiersText)); }
        [DataSourceProperty] public string RatioText { get => ratio; set => SetText(ref ratio, value, nameof(RatioText)); }
        [DataSourceProperty] public string OverflowText { get => overflow; set => SetText(ref overflow, value, nameof(OverflowText)); }
        [DataSourceProperty] public string CapacityText { get => capacity; set => SetText(ref capacity, value, nameof(CapacityText)); }
        [DataSourceProperty] public string MembersText { get => members; set => SetText(ref members, value, nameof(MembersText)); }
        [DataSourceProperty] public string TargetsText { get => targets; set => SetText(ref targets, value, nameof(TargetsText)); }
        [DataSourceProperty] public string DeficitText { get => deficit; set => SetText(ref deficit, value, nameof(DeficitText)); }
        [DataSourceProperty] public string FreeText { get => free; set => SetText(ref free, value, nameof(FreeText)); }
        [DataSourceProperty] public string UncertainText { get => uncertain; set => SetText(ref uncertain, value, nameof(UncertainText)); }
        [DataSourceProperty] public string PrisonersText { get => prisoners; set => SetText(ref prisoners, value, nameof(PrisonersText)); }
        [DataSourceProperty] public string PrisonerTypesText { get => prisonerTypes; set => SetText(ref prisonerTypes, value, nameof(PrisonerTypesText)); }
        [DataSourceProperty] public string PrisonerOtherText { get => prisonerOther; set => SetText(ref prisonerOther, value, nameof(PrisonerOtherText)); }
        [DataSourceProperty] public string PrisonerReadyText { get => prisonerReady; set => SetText(ref prisonerReady, value, nameof(PrisonerReadyText)); }
        [DataSourceProperty] public string StatusText { get => status; set => SetText(ref status, value, nameof(StatusText)); }
        [DataSourceProperty] public HintViewModel Hint { get; private set; } = new HintViewModel(PlannerText.Create("hint"));

        public void ExecuteToggle() { try { IsExpanded = !IsExpanded; } catch (Exception exception) { PlannerUiHost.Fail(exception); } }

        internal void Update(CompositionResult result, CompositionPreset preset, PlannerRefreshStatus state, bool validContext,
            CompositionResult display = null)
        {
            Editor.SetContext(validContext ? result : null);
            bool statisticsCurrent = result != null && state == PlannerRefreshStatus.Ready;
            // Keep displayed details stable; the editor above receives only current statistics.
            result = result ?? display;
            IsVisible = validContext;
            if (!validContext) TargetDetails.SetExpanded(false);
            TargetDetails.SetResult(result, statisticsCurrent);
            TargetDetails.SetExpanded(validContext && IsExpanded);
            SchemeText = preset == null ? "" : PlannerText.Get("scheme", "NAME", PlannerText.PresetName(preset.Name));
            if (result == null)
            {
                CapacityText = MembersText = TargetsText = DeficitText = FreeText = UncertainText = PrisonersText = "";
                SoldiersText = RatioText = OverflowText = "";
                PrisonerTypesText = PrisonerOtherText = PrisonerReadyText = "";
                StatusText = PlannerText.Get(state == PlannerRefreshStatus.Unavailable ? "unavailable" : "waiting");
                return;
            }
            var s = new OverviewSummary(result);
            CapacityText = PlannerText.Get("capacity", "PLAN", s.PlannedCapacity, "LIMIT", s.GameLimit);
            MembersText = PlannerText.Get("members", "MEMBERS", s.Members, "HEROES", s.Heroes, "WOUNDED", s.Wounded);
            SoldiersText = PlannerText.Get("soldiers", "SOLDIERS", s.Soldiers, "CAPACITY", s.SoldierCapacity);
            TargetsText = PlannerText.Get("targets", "ACTIVE", Display(s.Active), "TRAINING", Display(s.Training));
            DeficitText = PlannerText.Get("deficit", "DEFICIT", Display(s.Deficit), "FINAL", Display(s.FinalTroopDeficit));
            FreeText = PlannerText.Get("free", "SLOTS", s.FreeSlots, "USED", s.FreeOccupation, "OVER", s.FreeOverflow);
            RatioText = PlannerText.Get("ratio", "PERCENT", s.FreePercentage, "NONTARGET", s.NonTarget);
            OverflowText = result.PlannedCapacityOverflow > 0 || result.GameLimitOverflow > 0 || result.Capacity.HeroOverflow > 0
                ? PlannerText.Get("overflow", "PLAN", result.PlannedCapacityOverflow, "GAME", result.GameLimitOverflow, "HEROES", result.Capacity.HeroOverflow) : "";
            UncertainText = PlannerText.Get("uncertain", "UNASSIGNED", s.Unassigned, "UNRESOLVED", s.Unresolved);
            PrisonersText = PlannerText.Get("prisoners", "PRISONERS", s.Prisoners, "POTENTIAL", s.PotentialReinforcements);
            PrisonerTypesText = PlannerText.Get("prisoner_types", "TARGET", s.PrisonerTargets, "PREDECESSOR", s.PrisonerPredecessors, "AMBIGUOUS", s.PrisonerAmbiguous);
            PrisonerOtherText = PlannerText.Get("prisoner_other", "OTHER", s.PrisonerNonTarget, "UNKNOWN", s.PrisonerUnresolved, "HEROES", s.PrisonerHeroes);
            PrisonerReadyText = PlannerText.Get("prisoner_ready", "READY", Display(s.PrisonerRecruitable));
            StatusText = !s.IsComplete ? PlannerText.Get("incomplete") : s.TargetCount == 0 ? PlannerText.Get("empty") : "";
        }

        private static string Display(int? value) => value.HasValue ? value.Value.ToString() : PlannerText.Get("unknown");
        private void SetText(ref string field, string value, string name)
        {
            if (field == value) return;
            field = value; OnPropertyChangedWithValue(value, name);
        }

        internal void RefreshLanguage()
        {
            Hint = new HintViewModel(PlannerText.Create("hint")); OnPropertyChanged(nameof(Hint));
            OnPropertyChanged(nameof(ToggleText));
            TargetDetails.RefreshLanguage();
            Editor.RefreshLanguage();
        }

        internal void Hide()
        {
            IsVisible = false; IsExpanded = false; TargetDetails.Clear(); Hint.ExecuteEndHint();
        }

        public override void OnFinalize()
        { try { Editor.OnFinalize(); TargetDetails.OnFinalize(); Hint.ExecuteEndHint(); } finally { base.OnFinalize(); } }
    }
}
