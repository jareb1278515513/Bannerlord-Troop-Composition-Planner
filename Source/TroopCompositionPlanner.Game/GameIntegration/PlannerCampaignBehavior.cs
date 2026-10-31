using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    public sealed class PlannerCampaignBehavior : CampaignBehaviorBase, IDisposable
    {
        private readonly Campaign campaign;
        private readonly IPlannerLog log;
        private readonly List<Action> unsubscribe = new List<Action>();
        private bool registered, ready, disposed;
        public CampaignPlannerSession Session { get; }

        public PlannerCampaignBehavior(Campaign campaign, IPlannerLog log)
        {
            this.campaign = campaign ?? throw new ArgumentNullException(nameof(campaign));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            Session = new CampaignPlannerSession(log);
        }

        public override void RegisterEvents()
        {
            if (registered || disposed) return;
            registered = true;
            try
            {
                var launched = CampaignEvents.OnSessionLaunchedEvent;
                unsubscribe.Add(() => launched.ClearListeners(this));
                launched.AddNonSerializedListener(this, OnSessionLaunched);
                var loaded = CampaignEvents.OnGameLoadedEvent;
                unsubscribe.Add(() => loaded.ClearListeners(this));
                loaded.AddNonSerializedListener(this, OnGameLoaded);
                var changed = CampaignEvents.OnPartySizeChangedEvent;
                unsubscribe.Add(() => changed.ClearListeners(this));
                changed.AddNonSerializedListener(this, OnPartySizeChanged);
                var upgraded = CampaignEvents.PlayerUpgradedTroopsEvent;
                unsubscribe.Add(() => upgraded.ClearListeners(this));
                upgraded.AddNonSerializedListener(this, OnPlayerUpgradedTroops);
                var heroJoined = CampaignEvents.OnHeroJoinedPartyEvent;
                unsubscribe.Add(() => heroJoined.ClearListeners(this));
                heroJoined.AddNonSerializedListener(this, OnHeroJoinedParty);
            }
            catch (Exception exception) { Dispose(); log.Error("RegisterEventsFailed", exception); }
        }

        // Persistence is deliberately absent until stage 5. No campaign payload is written.
        public override void SyncData(IDataStore dataStore) { }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (disposed || !ReferenceEquals(Campaign.Current, campaign)) return;
            Session.Refresh.InvalidateCatalog(); ready = true;
        }

        private void OnGameLoaded(CampaignGameStarter starter)
        {
            if (!disposed && ReferenceEquals(Campaign.Current, campaign)) Session.Refresh.InvalidateCatalog();
        }

        private void OnPartySizeChanged(PartyBase party)
        {
            if (!disposed && ReferenceEquals(party, MobileParty.MainParty?.Party)) Session.Refresh.NotifyMainRosterChanged();
        }

        private void OnPlayerUpgradedTroops(CharacterObject source, CharacterObject target, int count)
        {
            if (!disposed) Session.Refresh.NotifyMainRosterChanged();
        }

        private void OnHeroJoinedParty(Hero hero, MobileParty party)
        {
            if (!disposed && ReferenceEquals(party, MobileParty.MainParty)) Session.Refresh.NotifyMainRosterChanged();
        }

        // Application tick also runs while the party screen pauses campaign time.
        public void Tick(float elapsedSeconds)
        {
            if (!disposed && ready && ReferenceEquals(Campaign.Current, campaign)) Session.Refresh.Tick(elapsedSeconds);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true; ready = false;
            try
            {
                foreach (var clear in unsubscribe)
                    try { clear(); }
                    catch (Exception exception) { log.Error("ClearListenerFailed", exception); }
            }
            finally { unsubscribe.Clear(); Session.Dispose(); }
        }
    }
}
