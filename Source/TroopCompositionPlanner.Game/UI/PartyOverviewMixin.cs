using System;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;
using TroopCompositionPlanner.Game.GameIntegration;

namespace TroopCompositionPlanner.Game.UI
{
    [ViewModelMixin("RefreshValues")]
    public sealed class PartyOverviewMixin : BaseViewModelMixin<PartyVM>
    {
        private CampaignPlannerSession session;
        private CompositionResult lastResult;
        private TroopCompositionPlanner.Core.Presentation.TransferRosterResult lastTransfer;
        private CompositionResult lastDisplay;
        private TroopCompositionPlanner.Core.Presentation.TransferRosterResult lastDisplayTransfer;
        private bool lastDisplayContext;
        private PlannerRefreshStatus lastStatus;
        private long lastConfigurationRevision;
        private bool lastContext, initialized, finalized;
        private string language;
        [DataSourceProperty] public PartyOverviewViewModel TcpOverview { get; }

        public PartyOverviewMixin(PartyVM viewModel) : base(viewModel)
        {
            try { language = MBTextManager.ActiveTextLanguage; TcpOverview = new PartyOverviewViewModel(); PlannerUiHost.Activate(this); }
            catch (Exception exception) { finalized = true; new PlannerLog().Error("CreateOverviewFailed", exception); }
        }

        public override void OnRefresh()
        {
            try
            {
                if (!finalized && PlannerUiHost.IsActive(this))
                {
                    Bind(PlannerUiHost.Session);
                    // Native RefreshValues is the language-change boundary, never a Tick poll.
                    string currentLanguage = MBTextManager.ActiveTextLanguage;
                    if (!string.Equals(language, currentLanguage, StringComparison.Ordinal))
                    {
                        language = currentLanguage; initialized = false;
                        TcpOverview.RefreshLanguage(); MemberStatusHost.InvalidateLanguage();
                    }
                    MemberStatusHost.InvalidateRows();
                    // RefreshValues also runs for text/localization changes. Roster stamps, not this
                    // generic callback, decide whether a copy/calculation is actually necessary.
                }
            }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }

        internal void Bind(CampaignPlannerSession next)
        {
            if (finalized || ReferenceEquals(session, next)) return;
            session?.DetachPartyScreen(ViewModel);
            session = next; initialized = false;
            TcpOverview.Editor.Bind(next);
            TcpOverview.Hide(); session?.AttachPartyScreen(ViewModel);
            MemberStatusHost.Bind(ViewModel, next);
        }

        internal void RefreshPreferences(bool languageChanged, bool hintsChanged)
        {
            if (finalized || (!languageChanged && !hintsChanged)) return;
            initialized = false;
            if (languageChanged) TcpOverview.RefreshLanguage();
            else TcpOverview.TargetDetails.RefreshLanguage();
        }

        internal void Update()
        {
            if (session == null || finalized) return;
            TcpOverview.Editor.Tick();
            var refresh = session.Refresh;
            bool context = session.HasCurrentScreenContext;
            bool displayContext = context && refresh.DisplayResult != null;
            if (initialized && ReferenceEquals(lastResult, refresh.Result) && ReferenceEquals(lastTransfer, refresh.TransferResult) && lastStatus == refresh.Status && lastContext == context &&
                ReferenceEquals(lastDisplay, refresh.DisplayResult) && ReferenceEquals(lastDisplayTransfer, refresh.DisplayTransferResult) && lastDisplayContext == displayContext &&
                lastConfigurationRevision == session.Presets.Revision) return;
            TcpOverview.Update(refresh.Result, refresh.Preset, refresh.Status, context, displayContext ? refresh.DisplayResult : null);
            TcpOverview.ConfigurationStatusText = session.Presets.IssueCode == null ? "" :
                PlannerText.Get(session.Presets.IssueCode == "ConfigurationLoadFailed" || session.Presets.IssueCode == "ConfigurationCaptureFailed"
                    ? "configuration_unavailable" : "configuration_preserved");
            MemberStatusHost.Publish(ViewModel, session);
            lastResult = refresh.Result; lastTransfer = refresh.TransferResult; lastStatus = refresh.Status; lastContext = context;
            lastDisplay = refresh.DisplayResult; lastDisplayTransfer = refresh.DisplayTransferResult; lastDisplayContext = displayContext;
            lastConfigurationRevision = session.Presets.Revision; initialized = true;
        }

        public override void OnFinalize()
        {
            if (finalized) return;
            try { Bind(null); }
            catch (Exception exception) { new PlannerLog().Error("DetachOverviewFailed", exception); }
            finally { finalized = true; PlannerUiHost.Deactivate(this); }
            try { TcpOverview?.OnFinalize(); }
            catch (Exception exception) { new PlannerLog().Error("FinalizeOverviewFailed", exception); }
        }
    }
}
