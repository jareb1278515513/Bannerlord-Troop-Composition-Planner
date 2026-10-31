using System;
using System.Collections.ObjectModel;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Presentation
{
    public sealed class TargetDetailRow
    {
        public TargetResult Target { get; }
        // EffectiveCount already includes unique precursors and explicitly assigned shared troops.
        // Unknown data stays null; prisoners and unassigned shared troops are excluded.
        public int? ActualCount => Target.EffectiveCount;
        public bool HasUnresolvedMembers { get; }
        internal TargetDetailRow(TargetResult target, bool hasUnresolvedMembers)
        { Target = target; HasUnresolvedMembers = hasUnresolvedMembers; }
        internal bool Matches(TargetResult other, bool hasUnresolvedMembers) => HasUnresolvedMembers == hasUnresolvedMembers &&
            string.Equals(Target.TroopId, other.TroopId, StringComparison.Ordinal) && Target.Percentage == other.Percentage &&
            Target.Quota == other.Quota && Target.IsAvailable == other.IsAvailable && Target.ActiveCount == other.ActiveCount &&
            Target.TrainingCount == other.TrainingCount && Target.Deficit == other.Deficit &&
            Target.FinalTroopDeficit == other.FinalTroopDeficit && Target.Excess == other.Excess;
    }

    // Materialize at most one small page, only while expanded. No game references or text formatting.
    public sealed class TargetDetailsPresenter
    {
        private static readonly ReadOnlyCollection<TargetDetailRow> Empty = Array.AsReadOnly(new TargetDetailRow[0]);
        private CompositionResult latest, rendered;
        private int pageIndex, renderedPage = -1;
        public const int PageSize = 3;
        public bool IsExpanded { get; private set; }
        public ReadOnlyCollection<TargetDetailRow> Rows { get; private set; } = Empty;
        public int TotalTargets => latest == null ? 0 : latest.Targets.Count;
        public int PageCount => TotalTargets == 0 ? 0 : (TotalTargets - 1) / PageSize + 1;
        public int PageNumber => PageCount == 0 ? 0 : pageIndex + 1;
        public bool CanPrevious => IsExpanded && pageIndex > 0;
        public bool CanNext => IsExpanded && pageIndex + 1 < PageCount;

        public void SetResult(CompositionResult result)
        {
            if (ReferenceEquals(latest, result)) return;
            latest = result;
            pageIndex = Math.Min(pageIndex, Math.Max(0, PageCount - 1));
            if (result == null) { Rows = Empty; rendered = null; renderedPage = -1; }
            else if (IsExpanded) RefreshPage();
            else rendered = null; // Release an old full snapshot while collapsed.
        }

        public void SetExpanded(bool value)
        {
            if (IsExpanded == value) return;
            IsExpanded = value;
            if (value) RefreshPage();
        }

        public bool MovePage(int direction)
        {
            if (!IsExpanded || direction == 0 || PageCount == 0) return false;
            int next = Math.Max(0, Math.Min(PageCount - 1, pageIndex + Math.Sign(direction)));
            if (next == pageIndex) return false;
            pageIndex = next; RefreshPage(); return true;
        }

        private void RefreshPage()
        {
            if (ReferenceEquals(rendered, latest) && renderedPage == pageIndex) return;
            if (latest == null || TotalTargets == 0) Rows = Empty;
            else
            {
                int first = pageIndex * PageSize;
                var rows = new TargetDetailRow[Math.Min(PageSize, TotalTargets - first)];
                bool changed = Rows.Count != rows.Length;
                for (int i = 0; i < rows.Length; i++)
                {
                    var target = latest.Targets[first + i]; bool partial = latest.UnresolvedMemberCount > 0;
                    if (i < Rows.Count && Rows[i].Matches(target, partial)) rows[i] = Rows[i];
                    else { rows[i] = new TargetDetailRow(target, partial); changed = true; }
                }
                if (changed) Rows = Array.AsReadOnly(rows);
            }
            rendered = latest; renderedPage = pageIndex;
        }

        public void Clear()
        {
            latest = rendered = null; Rows = Empty; pageIndex = 0; renderedPage = -1; IsExpanded = false;
        }
    }
}
