using System;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Game.Settings;

namespace TroopCompositionPlanner.Game.UI
{
    public sealed class MemberStatusBadgeViewModel : ViewModel
    {
        internal const int HintTargetLimit = 8;
        private MemberStatusIndex index;
        private MemberStatusRow rendered;
        private TroopIdentity renderedIdentity;
        private bool statisticsCurrent;
        private long hintRevision = -1;
        private string nativeName, badgeText = "", excessText = "", colorKey;
        private Color badgeColor = Color.White;
        private readonly Color excessColor = Color.ConvertStringToColor("#F2D27BFF");
        private bool visible, excessVisible, textDirty, hintActive;
        private HintViewModel hint;
        [DataSourceProperty] public bool IsVisible => visible;
        [DataSourceProperty] public string BadgeText => badgeText;
        [DataSourceProperty] public Color BadgeColor => badgeColor;
        [DataSourceProperty] public bool ExcessVisible => excessVisible;
        [DataSourceProperty] public string ExcessText => excessText;
        [DataSourceProperty] public Color ExcessColor => excessColor;
        [DataSourceProperty] public float BadgeHeight => excessVisible ? 36f : 18f;

        internal void InvalidateText() { textDirty = true; hintRevision = -1; }
        internal void Update(MemberStatusIndex next, string troopId, string name, TroopIdentity identity = null, bool current = true)
        {
            var row = next?.Find(troopId);
            if (!PlannerSettingsBridge.Current.ShowSoldierLabels || (row == null ? identity == null || !identity.IsVisible(false) : !row.IsVisible))
            {
                EndOwnedHint(); index = null; rendered = null; renderedIdentity = null; statisticsCurrent = false; nativeName = null;
                SetExcess(false); SetVisible(false); return;
            }
            bool changed = !ReferenceEquals(rendered, row) || !ReferenceEquals(renderedIdentity, identity) || nativeName != name || textDirty;
            index = next; rendered = row; renderedIdentity = identity; nativeName = name; statisticsCurrent = current && row != null;
            var status = row?.Status ?? identity.Status;
            if (changed)
            {
                string key, color;
                switch (status)
                {
                    case TroopStatus.Target: key = "member_target"; color = "#87D99AFF"; break;
                    case TroopStatus.Training: key = "member_training"; color = "#8EC8FFFF"; break;
                    case TroopStatus.Ambiguous:
                        bool unassigned = row != null ? row.UnassignedCount > 0 : !identity.HasPositiveRatio;
                        key = unassigned ? "member_ambiguous" : "member_assigned"; color = unassigned ? "#D3D6DFFF" : "#8EC8FFFF"; break;
                    case TroopStatus.NonTarget: key = "member_nontarget"; color = "#FF9A88FF"; break;
                    default: key = "member_unresolved"; color = "#D3D6DFFF"; break;
                }
                string text = PlannerText.Get(key);
                if (badgeText != text) { badgeText = text; OnPropertyChangedWithValue(text, nameof(BadgeText)); }
                if (colorKey != color) { colorKey = color; badgeColor = Color.ConvertStringToColor(color); OnPropertyChangedWithValue(badgeColor, nameof(BadgeColor)); }
                string warning = PlannerText.Get("member_overflow");
                if (excessText != warning) { excessText = warning; OnPropertyChangedWithValue(warning, nameof(ExcessText)); }
                SetExcess(PlannerSettingsBridge.Current.ShowExcess && row?.IsOverTarget == true);
                textDirty = false;
            }
            SetVisible(true);
            if (!statisticsCurrent || !PlannerSettingsBridge.Current.ShowDetailedHints) EndOwnedHint();
            else if (hintActive && (changed || hintRevision != index.Revision)) ShowHint();
        }

        private void SetVisible(bool value)
        { if (visible != value) { visible = value; OnPropertyChangedWithValue(value, nameof(IsVisible)); } }
        private void SetExcess(bool value)
        {
            if (excessVisible == value) return;
            excessVisible = value; OnPropertyChanged(nameof(ExcessVisible)); OnPropertyChanged(nameof(BadgeHeight));
        }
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
            EndOwnedHint();
            hint = new HintViewModel(new TextObject(BuildHint())); hintRevision = index.Revision;
            hintActive = true; hint.ExecuteBeginHint();
        }
        private void EndOwnedHint()
        {
            var previous = hint; bool owned = hintActive;
            hintActive = false; hint = null; hintRevision = -1;
            if (owned) previous?.ExecuteEndHint();
        }

        // Called only by this badge's hover, or to refresh its own currently displayed hint.
        // Target lookups and output are bounded even for a source with thousands of reachable targets.
        private string BuildHint()
        {
            var row = rendered;
            var text = new StringBuilder(PlannerText.Get("member_heading", "NAME", nativeName ?? row.Entry.TroopId,
                "ID", row.Entry.TroopId, "COUNT", row.Entry.Count, "WOUNDED", row.Entry.WoundedCount));
            string key;
            switch (row.Status)
            {
                case TroopStatus.Target: key = "member_target_hint"; break;
                case TroopStatus.Training: key = "member_training_hint"; break;
                case TroopStatus.Ambiguous: key = "member_ambiguous_hint"; break;
                case TroopStatus.NonTarget: key = "member_nontarget_hint"; break;
                default: key = "member_unresolved_hint"; break;
            }
            text.AppendLine().Append(PlannerText.Get(key, "ASSIGNED", row.AssignedCount, "UNASSIGNED", row.UnassignedCount,
                "SLOTS", row.FreeSlots, "USED", row.FreeOccupation, "OVER", row.FreeOverflow));
            if (row.IsOverTarget) text.AppendLine().Append(PlannerText.Get("member_target_excess_hint"));
            var ids = row.Classification.ReachableTargetIds;
            for (int i = 0; i < Math.Min(ids.Count, HintTargetLimit); i++)
            {
                var target = index.FindTarget(ids[i]);
                if (target == null) continue;
                text.AppendLine().Append(PlannerText.Get("member_direction", "NAME", ResolveName(target.TroopId), "ID", target.TroopId,
                    "QUOTA", target.Quota, "ACTIVE", Display(target.ActiveCount), "TRAINING", Display(target.TrainingCount),
                    "DEFICIT", Display(target.Deficit), "FINAL", Display(target.FinalTroopDeficit), "EXCESS", Display(target.Excess)));
                if (row.Status == TroopStatus.Ambiguous)
                    text.Append(PlannerText.Get("member_direction_assigned", "COUNT", index.FindAssignedCount(row.Entry.TroopId, target.TroopId)));
            }
            if (ids.Count > HintTargetLimit) text.AppendLine().Append(PlannerText.Get("member_more", "COUNT", ids.Count - HintTargetLimit));
            if (row.IsIncomplete) text.AppendLine().Append(PlannerText.Get("member_partial"));
            return text.AppendLine().Append(PlannerText.Get("member_boundary")).ToString();
        }

        private static string Display(int? value) => value.HasValue ? value.Value.ToString(CultureInfo.CurrentCulture) : PlannerText.Get("unknown");
        private static string ResolveName(string id)
        {
            try { return MBObjectManager.Instance?.GetObject<CharacterObject>(id)?.Name?.ToString() ?? id; }
            catch (Exception exception) { new PlannerLog().Error("ResolveMemberTargetNameFailed", exception); return id; }
        }
        public override void OnFinalize()
        {
            try { EndOwnedHint(); index = null; rendered = null; renderedIdentity = null; }
            finally { base.OnFinalize(); }
        }
    }
}
