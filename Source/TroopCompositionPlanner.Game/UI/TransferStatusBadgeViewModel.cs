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
    // Outside-party identity only. No yellow excess marker or assignment counts on this side.
    public sealed class TransferStatusBadgeViewModel : ViewModel
    {
        private TransferStatusRow rendered;
        private TroopIdentity renderedIdentity;
        private bool statisticsCurrent;
        private MemberStatusIndex player;
        private bool prisoner, visible, dirty, hintActive;
        private string name, text = "";
        private Color color = Color.White;
        private HintViewModel hint;
        private long hintRevision = -1;
        [DataSourceProperty] public bool IsVisible => visible;
        [DataSourceProperty] public string BadgeText => text;
        [DataSourceProperty] public Color BadgeColor => color;
        internal void InvalidateText() { dirty = true; }
        internal void Update(TransferRosterResult result, MemberStatusIndex playerIndex, bool isPrisoner, string id, string nativeName,
            TroopIdentity identity = null, bool current = true)
        {
            var row = result?.Find(id, isPrisoner);
            var preferences = PlannerSettingsBridge.Current;
            if (!(isPrisoner ? preferences.ShowPrisonerLabels : preferences.ShowSoldierLabels) ||
                (row == null ? identity == null || !identity.IsVisible(isPrisoner) : !row.IsVisible(isPrisoner)))
            {
                EndOwnedHint(); rendered = null; renderedIdentity = null; statisticsCurrent = false; player = null; name = null; SetVisible(false); return;
            }
            bool changed = !ReferenceEquals(rendered, row) || !ReferenceEquals(renderedIdentity, identity) || name != nativeName || prisoner != isPrisoner || dirty;
            rendered = row; renderedIdentity = identity; player = playerIndex; name = nativeName; prisoner = isPrisoner; statisticsCurrent = current && row != null;
            if (changed)
            {
                string key, tint;
                switch (row?.Classification.Status ?? identity.Status)
                {
                    case TroopStatus.Target: key = prisoner ? "prisoner_target" : "member_target"; tint = "#87D99AFF"; break;
                    case TroopStatus.Training: key = prisoner ? "prisoner_training" : "member_training"; tint = "#8EC8FFFF"; break;
                    case TroopStatus.Ambiguous:
                        bool weighted = row?.HasPositiveRatio ?? identity.HasPositiveRatio;
                        key = prisoner ? "prisoner_training" : weighted ? "member_assigned" : "member_ambiguous";
                        tint = prisoner || weighted ? "#8EC8FFFF" : "#D3D6DFFF"; break;
                    case TroopStatus.NonTarget: key = "member_nontarget"; tint = "#FF9A88FF"; break;
                    default: key = prisoner ? "prisoner_unresolved" : "member_unresolved"; tint = "#D3D6DFFF"; break;
                }
                string nextText = PlannerText.Get(key); var nextColor = Color.ConvertStringToColor(tint); dirty = false;
                if (text != nextText) { text = nextText; OnPropertyChanged(nameof(BadgeText)); }
                if (!color.Equals(nextColor)) { color = nextColor; OnPropertyChanged(nameof(BadgeColor)); }
            }
            SetVisible(true);
            if (!statisticsCurrent || !preferences.ShowDetailedHints) EndOwnedHint();
            else if (hintActive && (changed || hintRevision != player?.Revision)) ShowHint();
        }
        private void SetVisible(bool value)
        { if (visible == value) return; visible = value; OnPropertyChanged(nameof(IsVisible)); }
        public void ExecuteBeginHint()
        {
            try { if (statisticsCurrent && visible && rendered != null && player?.Result != null && PlannerSettingsBridge.Current.ShowDetailedHints) ShowHint(); }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }
        public void ExecuteEndHint()
        { try { EndOwnedHint(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        private void ShowHint()
        {
            EndOwnedHint();
            var row = rendered;
            var content = new StringBuilder(PlannerText.Get(prisoner ? "prisoner_heading" : "member_heading",
                "NAME", name ?? row.Entry.TroopId, "ID", row.Entry.TroopId, "COUNT", row.Entry.Count, "WOUNDED", row.Entry.WoundedCount));
            content.AppendLine().Append(text).AppendLine().Append(PlannerText.Get("transfer_boundary"));
            if (row.Classification.Status == TroopStatus.Training || row.Classification.Status == TroopStatus.Ambiguous)
                content.AppendLine().Append(PlannerText.Get("transfer_training_hint"));
            if (row.Classification.Status == TroopStatus.Unresolved)
                content.AppendLine().Append(PlannerText.Get("transfer_unknown_hint"));
            var ids = row.Classification.ReachableTargetIds;
            for (int i = 0; i < Math.Min(ids.Count, MemberStatusBadgeViewModel.HintTargetLimit); i++)
            {
                var target = player.FindTarget(ids[i]);
                if (target == null) continue;
                content.AppendLine().Append(PlannerText.Get("member_direction", "NAME", ResolveName(ids[i]), "ID", ids[i],
                    "QUOTA", target.Quota, "ACTIVE", Display(target.ActiveCount), "TRAINING", Display(target.TrainingCount),
                    "DEFICIT", Display(target.Deficit), "FINAL", Display(target.FinalTroopDeficit), "EXCESS", Display(target.Excess)));
            }
            if (ids.Count > MemberStatusBadgeViewModel.HintTargetLimit)
                content.AppendLine().Append(PlannerText.Get("member_more", "COUNT", ids.Count - MemberStatusBadgeViewModel.HintTargetLimit));
            if (prisoner) content.AppendLine().Append(PlannerText.Get("prisoner_ready_hint"));
            if (!player.Result.IsComplete) content.AppendLine().Append(PlannerText.Get("member_partial"));
            hint = new HintViewModel(new TextObject(content.ToString())); hintActive = true; hintRevision = player.Revision; hint.ExecuteBeginHint();
        }
        private static string Display(int? value) => value?.ToString(CultureInfo.CurrentCulture) ?? PlannerText.Get("unknown");
        private static string ResolveName(string id)
        {
            try { return MBObjectManager.Instance?.GetObject<CharacterObject>(id)?.Name?.ToString() ?? id; }
            catch (Exception exception) { new PlannerLog().Error("ResolveTransferNameFailed", exception); return id; }
        }
        private void EndOwnedHint()
        {
            var previous = hint; bool owned = hintActive;
            hint = null; hintActive = false; hintRevision = -1;
            if (owned) previous?.ExecuteEndHint();
        }
        public override void OnFinalize()
        { try { EndOwnedHint(); rendered = null; renderedIdentity = null; player = null; name = null; } finally { base.OnFinalize(); } }
    }
}
