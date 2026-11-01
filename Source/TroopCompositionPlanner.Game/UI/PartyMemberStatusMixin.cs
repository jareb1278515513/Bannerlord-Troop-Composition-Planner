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
        private TroopIdentity identity;
        private bool statisticsCurrent;
        internal PartyCharacterVM NativeRow => ViewModel;
        [DataSourceProperty] public MemberStatusBadgeViewModel TcpMemberStatus { get; }
        [DataSourceProperty] public PrisonerStatusBadgeViewModel TcpPrisonerStatus { get; }
        [DataSourceProperty] public TransferStatusBadgeViewModel TcpTransferStatus { get; }

        public PartyMemberStatusMixin(PartyCharacterVM viewModel) : base(viewModel)
        {
            try { TcpMemberStatus = new MemberStatusBadgeViewModel(); TcpPrisonerStatus = new PrisonerStatusBadgeViewModel(); TcpTransferStatus = new TransferStatusBadgeViewModel(); registration = MemberStatusHost.Register(this); }
            catch (Exception exception) { finalized = true; new PlannerLog().Error("CreateMemberBadgeFailed", exception); }
        }
        public override void OnRefresh()
        {
            try { if (!finalized) { TcpMemberStatus.InvalidateText(); TcpPrisonerStatus.InvalidateText(); TcpTransferStatus.InvalidateText(); MemberStatusHost.InvalidateRows(); } }
            catch (Exception exception) { PlannerUiHost.Fail(exception); }
        }
        internal void InvalidateDisplay(bool members, bool prisoners)
        {
            if (finalized) return;
            if (members) TcpMemberStatus.InvalidateText();
            if (prisoners) TcpPrisonerStatus.InvalidateText();
            if (ViewModel.IsPrisoner ? prisoners : members) TcpTransferStatus.InvalidateText();
        }

        internal void Update(MemberStatusIndex index)
        {
            if (!finalized) TcpMemberStatus.Update(index, index == null ? null : ViewModel.Character?.StringId, index == null ? null : ViewModel.Name,
                index == null ? null : identity, statisticsCurrent);
        }
        internal void UpdatePrisoners(PrisonerStatusIndex index)
        {
            if (!finalized) TcpPrisonerStatus.Update(index, index == null ? null : ViewModel.Character?.StringId, index == null ? null : ViewModel.Name,
                index == null ? null : identity, statisticsCurrent);
        }
        internal void UpdateTransfer(TransferRosterResult result, MemberStatusIndex player)
        {
            if (!finalized) TcpTransferStatus.Update(result, player, ViewModel.IsPrisoner,
                result == null ? null : ViewModel.Character?.StringId, result == null ? null : ViewModel.Name,
                result == null ? null : identity, statisticsCurrent);
        }
        internal void SetIdentity(TroopIdentity value, bool current) { identity = value; statisticsCurrent = current; }
        public override void OnFinalize()
        {
            if (finalized) return;
            finalized = true; identity = null; MemberStatusHost.Unregister(registration); registration = null;
            try { try { TcpMemberStatus?.OnFinalize(); } finally { try { TcpPrisonerStatus?.OnFinalize(); } finally { TcpTransferStatus?.OnFinalize(); } } }
            catch (Exception exception) { new PlannerLog().Error("FinalizeMemberBadgeFailed", exception); }
        }
    }
}
