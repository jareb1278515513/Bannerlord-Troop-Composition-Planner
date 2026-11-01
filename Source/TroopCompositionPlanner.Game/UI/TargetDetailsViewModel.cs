using System;
using System.Collections.ObjectModel;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Game.GameIntegration;
using TroopCompositionPlanner.Game.Settings;

namespace TroopCompositionPlanner.Game.UI
{
    public sealed class TargetDetailRowViewModel : ViewModel
    {
        private string troopId, resolvedName, name = "", counts = "", gaps = "", hintText;
        private bool nameWasAvailable;
        private bool hintActive;
        private bool statisticsCurrent = true;
        private TargetDetailRow rendered;
        private HintViewModel hint = new HintViewModel();
        [DataSourceProperty] public string NameText { get => name; private set => SetText(ref name, value, nameof(NameText)); }
        [DataSourceProperty] public string CountsText { get => counts; private set => SetText(ref counts, value, nameof(CountsText)); }
        [DataSourceProperty] public string GapsText { get => gaps; private set => SetText(ref gaps, value, nameof(GapsText)); }

        internal void Update(TargetDetailRow row)
        {
            if (ReferenceEquals(rendered, row)) return;
            var t = row.Target;
            if (!string.Equals(troopId, t.TroopId, StringComparison.Ordinal) || nameWasAvailable != t.IsAvailable)
            {
                troopId = t.TroopId; nameWasAvailable = t.IsAvailable;
                try { resolvedName = MBObjectManager.Instance?.GetObject<CharacterObject>(troopId)?.Name?.ToString(); }
                catch (Exception exception) { resolvedName = null; new PlannerLog().Error("ResolveTargetNameFailed", exception); }
                if (string.IsNullOrWhiteSpace(resolvedName)) resolvedName = troopId;
            }
            string percent = t.Percentage.ToString("0.############################", CultureInfo.CurrentCulture);
            NameText = PlannerText.Get("target_name", "NAME", resolvedName, "PERCENT", percent);
            CountsText = PlannerText.Get("target_counts", "QUOTA", t.Quota, "ACTUAL", Display(row.ActualCount));
            GapsText = PlannerText.Get("target_gaps", "DEFICIT", Display(t.Deficit), "FINAL", Display(t.FinalTroopDeficit), "EXCESS", Display(t.Excess));
            if (!PlannerSettingsBridge.Current.ShowDetailedHints)
            {
                EndOwnedHint(); hintText = null; rendered = row; return;
            }
            string notice = !t.IsAvailable ? PlannerText.Get("target_missing") :
                row.HasUnresolvedMembers ? PlannerText.Get("target_partial") : "";
            string text = PlannerText.Get("target_hint", "NAME", resolvedName, "ID", troopId, "PERCENT", percent,
                "ACTUAL", Display(row.ActualCount),
                "QUOTA", t.Quota, "ACTIVE", Display(t.ActiveCount), "TRAINING", Display(t.TrainingCount),
                "DEFICIT", Display(t.Deficit), "FINAL", Display(t.FinalTroopDeficit), "EXCESS", Display(t.Excess), "NOTICE", notice);
            if (text != hintText)
            {
                bool wasActive = hintActive;
                EndOwnedHint(); hint = new HintViewModel(new TextObject(text)); hintText = text;
                if (wasActive) { hintActive = true; hint.ExecuteBeginHint(); }
            }
            rendered = row;
        }

        internal void InvalidateLanguage() { rendered = null; troopId = null; }
        internal void SetStatisticsCurrent(bool value) { statisticsCurrent = value; if (!value) EndOwnedHint(); }

        public void ExecuteBeginHint()
        {
            try { if (statisticsCurrent && PlannerSettingsBridge.Current.ShowDetailedHints) { hintActive = true; hint.ExecuteBeginHint(); } }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }

        public void ExecuteEndHint()
        {
            try { EndOwnedHint(); }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }

        private void EndOwnedHint()
        {
            if (!hintActive) return;
            hintActive = false; hint.ExecuteEndHint();
        }

        private static string Display(int? value) => value.HasValue ? value.Value.ToString(CultureInfo.CurrentCulture) : PlannerText.Get("unknown");
        private void SetText(ref string field, string value, string property)
        { if (field != value) { field = value; OnPropertyChangedWithValue(value, property); } }
        public override void OnFinalize()
        { try { EndOwnedHint(); } finally { base.OnFinalize(); } }
    }

    public sealed class TargetDetailsViewModel : ViewModel
    {
        private readonly TargetDetailsPresenter presenter = new TargetDetailsPresenter();
        private ReadOnlyCollection<TargetDetailRow> renderedRows;
        private string pageText = "";
        private bool hasTargets, canPrevious, canNext;
        private bool statisticsCurrent = true;
        [DataSourceProperty] public MBBindingList<TargetDetailRowViewModel> Rows { get; } = new MBBindingList<TargetDetailRowViewModel>();
        [DataSourceProperty] public string TitleText => PlannerText.Get("target_title");
        [DataSourceProperty] public string PreviousText => PlannerText.Get("target_previous");
        [DataSourceProperty] public string NextText => PlannerText.Get("target_next");
        [DataSourceProperty] public string PageText => pageText;
        [DataSourceProperty] public bool HasTargets => hasTargets;
        [DataSourceProperty] public bool CanPrevious => canPrevious;
        [DataSourceProperty] public bool CanNext => canNext;

        internal void SetResult(CompositionResult result, bool current = true)
        {
            if (statisticsCurrent != current) { statisticsCurrent = current; foreach (var row in Rows) row.SetStatisticsCurrent(current); }
            presenter.SetResult(result); if (presenter.IsExpanded || result == null) Sync();
        }
        internal void SetExpanded(bool value) { if (presenter.IsExpanded == value) return; presenter.SetExpanded(value); Sync(); }
        internal void RefreshLanguage()
        {
            foreach (var row in Rows) row.InvalidateLanguage();
            renderedRows = null;
            OnPropertyChanged(nameof(TitleText)); OnPropertyChanged(nameof(PreviousText)); OnPropertyChanged(nameof(NextText));
            if (presenter.IsExpanded) Sync();
        }
        public void ExecutePrevious() { try { if (presenter.MovePage(-1)) Sync(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        public void ExecuteNext() { try { if (presenter.MovePage(1)) Sync(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }

        private void Sync()
        {
            if (!ReferenceEquals(renderedRows, presenter.Rows))
            {
                while (Rows.Count > presenter.Rows.Count) { Rows[Rows.Count - 1].OnFinalize(); Rows.RemoveAt(Rows.Count - 1); }
                for (int i = 0; i < presenter.Rows.Count; i++)
                {
                    if (i == Rows.Count) Rows.Add(new TargetDetailRowViewModel());
                    Rows[i].SetStatisticsCurrent(statisticsCurrent);
                    Rows[i].Update(presenter.Rows[i]);
                }
                renderedRows = presenter.Rows;
            }
            string text = presenter.PageCount == 0 ? "" : PlannerText.Get("target_page", "PAGE", presenter.PageNumber,
                "PAGES", presenter.PageCount, "TOTAL", presenter.TotalTargets);
            if (pageText != text) { pageText = text; OnPropertyChangedWithValue(text, nameof(PageText)); }
            SetFlag(ref hasTargets, presenter.TotalTargets > 0, nameof(HasTargets));
            SetFlag(ref canPrevious, presenter.CanPrevious, nameof(CanPrevious));
            SetFlag(ref canNext, presenter.CanNext, nameof(CanNext));
        }

        private void SetFlag(ref bool field, bool value, string property)
        { if (field != value) { field = value; OnPropertyChangedWithValue(value, property); } }
        internal void Clear() { presenter.Clear(); Sync(); }
        public override void OnFinalize() { try { Clear(); } finally { base.OnFinalize(); } }
    }
}
