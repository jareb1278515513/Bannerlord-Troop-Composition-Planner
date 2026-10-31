using System;
using TaleWorlds.CampaignSystem;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    // A single primitive string in this behavior's data store. No filesystem or game-save access here.
    internal static class PlannerConfigurationStore
    {
        internal const string PayloadKey = "troop_composition_planner.configuration";
        internal static void Sync(IDataStore store, CampaignPlannerSession session, IPlannerLog log)
        {
            bool saving = false;
            try
            {
                if (store == null) throw new ArgumentNullException(nameof(store));
                saving = store.IsSaving;
                bool loading = store.IsLoading;
                if (saving == loading) throw new InvalidOperationException("InvalidDataStoreMode");
                string payload = null;
                if (loading)
                {
                    // Local v1.4.8 BehaviorSaveData IL: false means key absent; type errors throw.
                    bool found = store.SyncData(PayloadKey, ref payload);
                    session.LoadConfiguration(found ? payload : null);
                    if (session.Presets.IssueCode != null)
                        log.Error("ConfigurationReadOnly", new InvalidOperationException(session.Presets.IssueCode));
                }
                else if (session.TryPrepareSave(out payload))
                {
                    if (!store.SyncData(PayloadKey, ref payload)) throw new InvalidOperationException("ConfigurationSaveRejected");
                }
                else log.Error("ConfigurationSaveSkipped", new InvalidOperationException("NoTrustedConfigurationPayload"));
            }
            catch (Exception exception)
            {
                // Contain extension errors. Never let them interrupt native campaign save processing.
                if (!saving)
                {
                    try { session.ConfigurationLoadFailed(); }
                    catch (Exception) { /* Even recovery must not escape the save callback. */ }
                }
                log.Error(saving ? "ConfigurationSaveFailed" : "ConfigurationLoadFailed",
                    new InvalidOperationException(exception.GetType().Name));
            }
        }
    }
}
