using System;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Game.Settings;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Game.UI
{
    public sealed class PrisonerStatusBadgeViewModel : ViewModel
    {
        internal const int HintTargetLimit = 8;
        private PrisonerStatusIndex index;
        private PrisonerStatusRow rendered;
        private TroopIdentity renderedIdentity;
        private bool statisticsCurrent;
        private string nativeName, badgeText = "", colorKey;
        private Color badgeColor = Color.White;
        private bool visible, textDirty, hintActive;
        private HintViewModel hint;
        [DataSourceProperty] public bool IsVisible => visible;
        [DataSourceProperty] public string BadgeText => badgeText;
        [DataSourceProperty] public Color BadgeColor => badgeColor;

        internal void InvalidateText() { textDirty = true; }
        internal void Update(PrisonerStatusIndex next, string troopId, string name, TroopIdentity identity = null, bool current = true)
        {
            var row = next?.Find(troopId);
            if (!PlannerSettingsBridge.Current.ShowPrisonerLabels || (row == null ? identity == null || !identity.IsVisible(true) : !row.IsVisible))
            {
                EndOwnedHint(); index = null; rendered = null; renderedIdentity = null; statisticsCurrent = false; nativeName = null;
                SetVisible(false); return;
            }
            bool changed = !ReferenceEquals(rendered, row) || !ReferenceEquals(renderedIdentity, identity) || nativeName != name || textDirty;
            index = next; rendered = row; renderedIdentity = identity; nativeName = name; statisticsCurrent = current && row != null;
            if (changed)
            {
                string key, color;
                switch (row?.Status ?? identity.Status)
                {
                    case TroopStatus.Target: key = "prisoner_target"; color = "#87D99AFF"; break;
                    case TroopStatus.Training:
                    case TroopStatus.Ambiguous: key = "prisoner_training"; color = "#8EC8FFFF"; break;
                    default: key = "prisoner_unresolved"; color = "#D3D6DFFF"; break;
                }
                string text = PlannerText.Get(key);
                if (badgeText != text) { badgeText = text; OnPropertyChangedWithValue(text, nameof(BadgeText)); }
                if (colorKey != color) { colorKey = color; badgeColor = Color.ConvertStringToColor(color); OnPropertyChangedWithValue(badgeColor, nameof(BadgeColor)); }
                textDirty = false;
            }
            SetVisible(true);
            if (!statisticsCurrent || !PlannerSettingsBridge.Current.ShowDetailedHints) EndOwnedHint();
            else if (hintActive && changed) ShowHint();
        }
        private void SetVisible(bool value)
        { if (visible != value) { visible = value; OnPropertyChangedWithValue(value, nameof(IsVisible)); } }
        public void ExecuteBeginHint()
        {
            try { if (statisticsCurrent && PlannerSettingsBridge.Current.ShowDetailedHints && visible && rendered != null && index?.Result != null) ShowHint(); }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }
        public void ExecuteEndHint()
        {
            try { EndOwnedHint(); }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }
        private void ShowHint()
        {
            EndOwnedHint(); hint = new HintViewModel(new TextObject(BuildHint()));
            hintActive = true; hint.ExecuteBeginHint();
        }
        private void EndOwnedHint()
        {
            var previous = hint; bool owned = hintActive;
            hintActive = false; hint = null;
            if (owned) previous?.ExecuteEndHint();
        }
        private string BuildHint()
        {
            var row = rendered;
            var text = new StringBuilder(PlannerText.Get("prisoner_heading", "NAME", nativeName ?? row.Entry.TroopId,
                "ID", row.Entry.TroopId, "COUNT", row.Entry.Count, "WOUNDED", row.Entry.WoundedCount));
            string key = row.Status == TroopStatus.Target ? "prisoner_target_hint" : row.Status == TroopStatus.Training
                ? "prisoner_training_hint" : row.Status == TroopStatus.Ambiguous ? "prisoner_ambiguous_hint" : "prisoner_unresolved_hint";
            text.AppendLine().Append(PlannerText.Get(key));
            var ids = row.Classification.ReachableTargetIds;
            for (int i = 0; i < Math.Min(ids.Count, HintTargetLimit); i++)
                text.AppendLine().Append(PlannerText.Get("prisoner_direction", "NAME", ResolveName(ids[i]), "ID", ids[i]));
            if (ids.Count > HintTargetLimit) text.AppendLine().Append(PlannerText.Get("member_more", "COUNT", ids.Count - HintTargetLimit));
            return text.AppendLine().Append(PlannerText.Get("prisoner_ready_hint")).AppendLine()
                .Append(PlannerText.Get("prisoner_boundary")).ToString();
        }
        private static string ResolveName(string id)
        {
            try { return MBObjectManager.Instance?.GetObject<CharacterObject>(id)?.Name?.ToString() ?? id; }
            catch (Exception exception) { new PlannerLog().Error("ResolvePrisonerTargetNameFailed", exception); return id; }
        }
        public override void OnFinalize()
        {
            try { EndOwnedHint(); index = null; rendered = null; renderedIdentity = null; }
            finally { base.OnFinalize(); }
        }
    }
}
