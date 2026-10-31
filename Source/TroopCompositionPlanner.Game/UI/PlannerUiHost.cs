using System;
using TroopCompositionPlanner.Game.GameIntegration;

namespace TroopCompositionPlanner.Game.UI
{
    // Only the latest PartyVM owns the temporary roster context. No static strong VM references.
    internal static class PlannerUiHost
    {
        private static WeakReference<PartyOverviewMixin> active;
        private static readonly IPlannerLog Log = new PlannerLog();
        public static CampaignPlannerSession Session { get; private set; }
        private static PartyOverviewMixin Current
        {
            get { PartyOverviewMixin value; return active != null && active.TryGetTarget(out value) ? value : null; }
        }

        public static bool IsActive(PartyOverviewMixin value) => ReferenceEquals(Current, value);
        public static void Activate(PartyOverviewMixin value)
        {
            try
            {
                Current?.Bind(null); active = new WeakReference<PartyOverviewMixin>(value);
                value.Bind(Session);
            }
            catch (Exception exception) { Fail(exception); }
        }

        public static void Deactivate(PartyOverviewMixin value)
        {
            if (IsActive(value)) active = null;
        }

        public static void SetSession(CampaignPlannerSession value)
        {
            Session = value;
            try { Current?.Bind(value); }
            catch (Exception exception) { Fail(exception); }
        }

        public static void Tick()
        {
            try { Current?.Update(); MemberStatusHost.Flush(); }
            catch (Exception exception) { Fail(exception); }
            finally { ConfigurationLayerHost.Tick(); }
        }

        public static void Fail(Exception exception)
        {
            var previous = Current; active = null;
            try { previous?.Bind(null); } catch (Exception) { }
            try { MemberStatusHost.Clear(); } catch (Exception) { }
            Log.Error("PartyOverviewDisabled", exception);
        }

        public static void Clear()
        {
            SetSession(null); active = null; MemberStatusHost.Clear(); ConfigurationLayerHost.Clear();
        }
    }
}
