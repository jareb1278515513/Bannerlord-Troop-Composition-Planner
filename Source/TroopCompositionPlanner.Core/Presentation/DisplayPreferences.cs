using System;

namespace TroopCompositionPlanner.Core.Presentation
{
    // Numeric values are persisted by MCM; append new languages instead of reordering.
    public enum PlannerLanguage
    {
        FollowGame = 0, English = 1, SimplifiedChinese = 2, Japanese = 3, Korean = 4,
        Spanish = 5, French = 6, German = 7, Russian = 8
    }

    public sealed class DisplayPreferences : IEquatable<DisplayPreferences>
    {
        public static readonly DisplayPreferences Default = new DisplayPreferences(0, true, true, true, true);
        public PlannerLanguage Language { get; }
        public bool ShowSoldierLabels { get; }
        public bool ShowPrisonerLabels { get; }
        public bool ShowExcess { get; }
        public bool ShowDetailedHints { get; }
        public DisplayPreferences(int language, bool soldiers, bool prisoners, bool excess, bool hints)
        {
            Language = language >= 0 && language <= 8 ? (PlannerLanguage)language : PlannerLanguage.FollowGame;
            ShowSoldierLabels = soldiers; ShowPrisonerLabels = prisoners; ShowExcess = excess; ShowDetailedHints = hints;
        }
        public bool Equals(DisplayPreferences other) => other != null && Language == other.Language &&
            ShowSoldierLabels == other.ShowSoldierLabels && ShowPrisonerLabels == other.ShowPrisonerLabels &&
            ShowExcess == other.ShowExcess && ShowDetailedHints == other.ShowDetailedHints;
        public override bool Equals(object obj) => Equals(obj as DisplayPreferences);
        public override int GetHashCode() => ((int)Language << 4) | (ShowSoldierLabels ? 8 : 0) |
            (ShowPrisonerLabels ? 4 : 0) | (ShowExcess ? 2 : 0) | (ShowDetailedHints ? 1 : 0);
    }

    public sealed class DisplayPreferenceController
    {
        public DisplayPreferences Current { get; private set; } = DisplayPreferences.Default;
        public long Revision { get; private set; }
        public bool Apply(DisplayPreferences next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            if (Current.Equals(next)) return false;
            Current = next; Revision++; return true;
        }
    }
}
