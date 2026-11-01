using System;
using System.Collections.Generic;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Library;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Game.UI
{
    [ViewModelMixin("RefreshValues")]
    public sealed class PartyMemberStatusMixin : BaseViewModelMixin<PartyCharacterVM>
    {
        private LinkedListNode<WeakReference<PartyMemberStatusMixin>> registration;
        private bool finalized;
        internal PartyCharacterVM NativeRow => ViewModel;
        [DataSourceProperty] public MemberStatusBadgeViewModel TcpMemberStatus { get; }
        [DataSourceProperty] public PrisonerStatusBadgeViewModel TcpPrisonerStatus { get; }

        public PartyMemberStatusMixin(PartyCharacterVM viewModel) : base(viewModel)
        {
            try { TcpMemberStatus = new MemberStatusBadgeViewModel(); TcpPrisonerStatus = new PrisonerStatusBadgeViewModel(); registration = MemberStatusHost.Register(this); }
            catch (Exception exception) { finalized = true; new PlannerLog().Error("CreateMemberBadgeFailed", exception); }
        }
        public override void OnRefresh()
        {
            try { if (!finalized) { TcpMemberStatus.InvalidateText(); TcpPrisonerStatus.InvalidateText(); MemberStatusHost.InvalidateRows(); } }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }
        internal void InvalidateDisplay(bool members, bool prisoners)
        {
            if (finalized) return;
            if (members) TcpMemberStatus.InvalidateText();
            if (prisoners) TcpPrisonerStatus.InvalidateText();
        }

        internal void Update(MemberStatusIndex index)
        {
            if (!finalized) TcpMemberStatus.Update(index, index == null ? null : ViewModel.Character?.StringId, index == null ? null : ViewModel.Name);
        }
        internal void UpdatePrisoners(PrisonerStatusIndex index)
        {
            if (!finalized) TcpPrisonerStatus.Update(index, index == null ? null : ViewModel.Character?.StringId, index == null ? null : ViewModel.Name);
        }
        public override void OnFinalize()
        {
            if (finalized) return;
            finalized = true; MemberStatusHost.Unregister(registration); registration = null;
            try { try { TcpMemberStatus?.OnFinalize(); } finally { TcpPrisonerStatus?.OnFinalize(); } }
            catch (Exception exception) { new PlannerLog().Error("FinalizeMemberBadgeFailed", exception); }
        }
    }
}
