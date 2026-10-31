using System;
using Bannerlord.UIExtenderEx;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TroopCompositionPlanner.Game.GameIntegration;
using TroopCompositionPlanner.Game.UI;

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
        private UIExtender extender;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            if (extender != null) return;
            try
            {
                extender = UIExtender.Create("TroopCompositionPlanner");
                extender.Register(typeof(SubModule).Assembly); extender.Enable();
            }
            catch (Exception exception) { DisableUi(); log.Error("RegisterUiFailed", exception); }
        }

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
                PlannerUiHost.SetSession(behavior.Session);
            }
            catch (Exception exception) { StopSession(); log.Error("StartSessionFailed", exception); }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            try { behavior?.Tick(dt); PlannerUiHost.Tick(); }
            catch (Exception exception) { log.Error("SessionTickFailed", exception); StopSession(); }
        }

        public override void OnGameEnd(TaleWorlds.Core.Game game)
        {
            if (ReferenceEquals(activeGame, game)) StopSession();
            base.OnGameEnd(game);
        }

        protected override void OnSubModuleUnloaded()
        {
            StopSession(); PlannerUiHost.Clear(); DisableUi(); base.OnSubModuleUnloaded();
        }

        private void StopSession()
        {
            PlannerUiHost.SetSession(null);
            var previous = behavior;
            behavior = null; activeGame = null;
            try { previous?.Dispose(); }
            catch (Exception exception) { log.Error("StopSessionFailed", exception); }
        }

        private void DisableUi()
        {
            var previous = extender; extender = null;
            try { previous?.Disable(); }
            catch (Exception exception) { log.Error("DisableUiFailed", exception); }
            try { previous?.Deregister(); }
            catch (Exception exception) { log.Error("DeregisterUiFailed", exception); }
        }
    }
}
