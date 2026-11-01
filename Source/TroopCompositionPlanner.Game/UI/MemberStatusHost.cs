using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Game.GameIntegration;

namespace TroopCompositionPlanner.Game.UI
{
    // Push updates only for new result/context/rows. Stable ticks do not enumerate native UI lists.
    internal static class MemberStatusHost
    {
        private static readonly LinkedList<WeakReference<PartyMemberStatusMixin>> Rows = new LinkedList<WeakReference<PartyMemberStatusMixin>>();
        private static readonly MemberStatusIndex Index = new MemberStatusIndex();
        private static readonly PrisonerStatusIndex PrisonerIndex = new PrisonerStatusIndex();
        private static WeakReference<PartyVM> owner;
        private static CampaignPlannerSession session;
        private static bool pending, prisonersPending;
        private static TransferRosterResult transfer;

        internal static LinkedListNode<WeakReference<PartyMemberStatusMixin>> Register(PartyMemberStatusMixin row)
        { pending = prisonersPending = true; return Rows.AddLast(new WeakReference<PartyMemberStatusMixin>(row)); }
        internal static void Unregister(LinkedListNode<WeakReference<PartyMemberStatusMixin>> node)
        { if (node?.List == Rows) Rows.Remove(node); }
        internal static void InvalidateRows() { pending = prisonersPending = true; }

        internal static void InvalidateLanguage()
        { InvalidateDisplay(true, true); }

        internal static void InvalidateDisplay(bool members, bool prisoners)
        {
            if (!members && !prisoners) return;
            var node = Rows.First;
            while (node != null)
            {
                var next = node.Next;
                PartyMemberStatusMixin row;
                if (node.Value.TryGetTarget(out row)) row.InvalidateDisplay(members, prisoners);
                node = next;
            }
            pending |= members; prisonersPending |= prisoners;
        }

        internal static void Bind(PartyVM screen, CampaignPlannerSession next)
        {
            PartyVM previous;
            if (next == null && (owner == null || !owner.TryGetTarget(out previous) || !ReferenceEquals(previous, screen))) return;
            owner = next == null ? null : new WeakReference<PartyVM>(screen);
            session = next; transfer = null; Index.Clear(); PrisonerIndex.Clear(); pending = prisonersPending = true;
            Flush();
        }

        internal static void Publish(PartyVM screen, CampaignPlannerSession current)
        {
            PartyVM active;
            if (owner == null || !owner.TryGetTarget(out active) || !ReferenceEquals(active, screen) || !ReferenceEquals(session, current)) return;
            CompositionResult result = current != null && current.IsValidScreenContext ? current.Refresh.Result : null;
            if (Index.SetResult(result)) { pending = true; if (transfer?.HasPrisoners == true) prisonersPending = true; }
            if (PrisonerIndex.SetResult(result?.Prisoners)) prisonersPending = true;
            var next = result == null ? null : current.Refresh.TransferResult;
            if (!ReferenceEquals(transfer, next) && (next == null || !next.HasSameMembers(transfer))) pending = true;
            if (!ReferenceEquals(transfer, next) && (next == null || !next.HasSamePrisoners(transfer))) prisonersPending = true;
            transfer = next;
        }

        internal static void Flush()
        {
            if (!pending && !prisonersPending) return;
            bool updateMembers = pending, updatePrisoners = prisonersPending;
            pending = prisonersPending = false;
            PartyVM active = null;
            if (owner != null) owner.TryGetTarget(out active);
            var members = updateMembers ? new HashSet<PartyCharacterVM>() : null;
            var prisoners = updatePrisoners ? new HashSet<PartyCharacterVM>() : null;
            if (active != null && session != null && session.IsValidScreenContext && Index.Result != null)
            {
                // Both sides may contain player rows. Roster identity/owner checks below decide scope.
                if (updateMembers)
                {
                    if (active.MainPartyTroops != null) foreach (var row in active.MainPartyTroops) members.Add(row);
                    if (active.OtherPartyTroops != null) foreach (var row in active.OtherPartyTroops) members.Add(row);
                }
                if (updatePrisoners)
                {
                    if (active.MainPartyPrisoners != null) foreach (var row in active.MainPartyPrisoners) prisoners.Add(row);
                    if (active.OtherPartyPrisoners != null) foreach (var row in active.OtherPartyPrisoners) prisoners.Add(row);
                }
            }
            var node = Rows.First;
            while (node != null)
            {
                var next = node.Next; PartyMemberStatusMixin row;
                if (!node.Value.TryGetTarget(out row)) Rows.Remove(node);
                else
                {
                    if (updateMembers) row.Update(members.Contains(row.NativeRow) && session != null && session.OwnsMemberRow(row.NativeRow) ? Index : null);
                    if (updatePrisoners) row.UpdatePrisoners(prisoners.Contains(row.NativeRow) && session != null && session.OwnsPrisonerRow(row.NativeRow) ? PrisonerIndex : null);
                    if (row.NativeRow.IsPrisoner ? updatePrisoners : updateMembers)
                    {
                        bool present = row.NativeRow.IsPrisoner ? prisoners.Contains(row.NativeRow) : members.Contains(row.NativeRow);
                        row.UpdateTransfer(present && session != null && session.IsTransferRow(row.NativeRow) ? transfer : null, Index);
                    }
                }
                node = next;
            }
        }

        internal static void Clear()
        { owner = null; session = null; transfer = null; Index.Clear(); PrisonerIndex.Clear(); pending = prisonersPending = true; Flush(); }
    }
}
