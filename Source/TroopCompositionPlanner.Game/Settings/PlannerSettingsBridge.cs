using System;
using System.ComponentModel;
using System.Threading;
using MCM.Abstractions.Base;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Game.UI;

namespace TroopCompositionPlanner.Game.Settings
{
    internal static class PlannerSettingsBridge
    {
        private static PlannerSettings bound;
        private static DisplayPreferences pending;
        private static readonly DisplayPreferenceController State = new DisplayPreferenceController();
        internal static DisplayPreferences Current => State.Current;
        internal static void Attach()
        {
            try
            {
                var next = PlannerSettings.Instance;
                if (ReferenceEquals(bound, next)) return;
                if (bound != null) bound.PropertyChanged -= Saved;
                bound = next;
                if (bound == null) return;
                bound.PropertyChanged += Saved;
                QueueSnapshot();
            }
            catch (Exception exception) { new PlannerLog().Error("GlobalSettingsAttachFailed", exception); }
        }
        private static void Saved(object sender, PropertyChangedEventArgs args)
        {
            if (!ReferenceEquals(sender, bound) ||
                (args.PropertyName != BaseSettings.SaveTriggered && args.PropertyName != BaseSettings.LoadingComplete)) return;
            try { QueueSnapshot(); }
            catch (Exception exception) { new PlannerLog().Error("GlobalSettingsReadFailed", exception); }
        }
        private static void QueueSnapshot()
        {
            var next = new DisplayPreferences(bound.Language?.SelectedIndex ?? 0, bound.ShowSoldierLabels,
                bound.ShowPrisonerLabels, bound.ShowExcess, bound.ShowDetailedHints);
            PlannerText.PrepareLanguage(next.Language);
            Interlocked.Exchange(ref pending, next);
        }
        internal static void ApplyPending()
        {
            // One constant-time queue check; never reads MCM settings/files or game rosters here.
            var next = Interlocked.Exchange(ref pending, null);
            if (next == null || State.Current.Equals(next)) return;
            var previous = State.Current;
            bool languageChanged = previous.Language != next.Language;
            bool hintsChanged = previous.ShowDetailedHints != next.ShowDetailedHints;
            bool membersChanged = languageChanged || hintsChanged || previous.ShowSoldierLabels != next.ShowSoldierLabels || previous.ShowExcess != next.ShowExcess;
            bool prisonersChanged = languageChanged || hintsChanged || previous.ShowPrisonerLabels != next.ShowPrisonerLabels;
            if (languageChanged) PlannerText.SetLanguage(next.Language);
            State.Apply(next);
            PlannerUiHost.RefreshPreferences(languageChanged, hintsChanged, membersChanged, prisonersChanged);
        }
        internal static void Detach()
        {
            if (bound != null) bound.PropertyChanged -= Saved;
            bound = null; Interlocked.Exchange(ref pending, null);
        }
    }
}
