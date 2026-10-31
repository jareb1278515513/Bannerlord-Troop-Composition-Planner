using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TroopCompositionPlanner.Game.GameIntegration;

namespace TroopCompositionPlanner.Game
{
    public sealed class PlannerLog : IPlannerLog
    {
        public void Warning(string code, string detail) => Write(code + ": " + detail);
        public void Error(string code, Exception exception) => Write(code + ": " + exception);
        private static void Write(string message)
        {
            try { TaleWorlds.Library.Debug.Print("[TroopCompositionPlanner] " + message, 0,
                TaleWorlds.Library.Debug.DebugColor.Yellow, 0); }
            catch (Exception) { }
        }
    }

    public sealed class SubModule : MBSubModuleBase
    {
        private readonly IPlannerLog log = new PlannerLog();
        private PlannerCampaignBehavior behavior;
        private TaleWorlds.Core.Game activeGame;

        protected override void OnGameStart(TaleWorlds.Core.Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            if (ReferenceEquals(activeGame, game)) return;
            StopSession();
            var campaign = game?.GameType as Campaign;
            var starter = gameStarterObject as CampaignGameStarter;
            if (campaign == null || starter == null) return;
            try
            {
                behavior = new PlannerCampaignBehavior(campaign, log);
                starter.AddBehavior(behavior); activeGame = game;
            }
            catch (Exception exception) { StopSession(); log.Error("StartSessionFailed", exception); }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            try { behavior?.Tick(dt); }
            catch (Exception exception) { log.Error("SessionTickFailed", exception); StopSession(); }
        }

        public override void OnGameEnd(TaleWorlds.Core.Game game)
        {
            if (ReferenceEquals(activeGame, game)) StopSession();
            base.OnGameEnd(game);
        }

        protected override void OnSubModuleUnloaded()
        {
            StopSession(); base.OnSubModuleUnloaded();
        }

        private void StopSession()
        {
            var previous = behavior;
            behavior = null; activeGame = null;
            try { previous?.Dispose(); }
            catch (Exception exception) { log.Error("StopSessionFailed", exception); }
        }
    }
}
