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
        private static WeakReference<PartyVM> owner;
        private static CampaignPlannerSession session;
        private static bool pending;

        internal static LinkedListNode<WeakReference<PartyMemberStatusMixin>> Register(PartyMemberStatusMixin row)
        { pending = true; return Rows.AddLast(new WeakReference<PartyMemberStatusMixin>(row)); }
        internal static void Unregister(LinkedListNode<WeakReference<PartyMemberStatusMixin>> node)
        { if (node?.List == Rows) Rows.Remove(node); }
        internal static void InvalidateRows() { pending = true; }

        internal static void Bind(PartyVM screen, CampaignPlannerSession next)
        {
            PartyVM previous;
            if (next == null && (owner == null || !owner.TryGetTarget(out previous) || !ReferenceEquals(previous, screen))) return;
            owner = next == null ? null : new WeakReference<PartyVM>(screen);
            session = next; Index.Clear(); pending = true;
            Flush();
        }

        internal static void Publish(PartyVM screen, CampaignPlannerSession current)
        {
            PartyVM active;
            if (owner == null || !owner.TryGetTarget(out active) || !ReferenceEquals(active, screen) || !ReferenceEquals(session, current)) return;
            CompositionResult result = current != null && current.IsValidScreenContext ? current.Refresh.Result : null;
            if (Index.SetResult(result)) pending = true;
        }

        internal static void Flush()
        {
            if (!pending) return;
            pending = false;
            PartyVM active = null;
            if (owner != null) owner.TryGetTarget(out active);
            var members = new HashSet<PartyCharacterVM>();
            if (active != null && session != null && session.IsValidScreenContext && Index.Result != null)
            {
                // Both sides may contain player rows. Roster identity/owner checks below decide scope.
                if (active.MainPartyTroops != null) foreach (var row in active.MainPartyTroops) members.Add(row);
                if (active.OtherPartyTroops != null) foreach (var row in active.OtherPartyTroops) members.Add(row);
            }
            var node = Rows.First;
            while (node != null)
            {
                var next = node.Next; PartyMemberStatusMixin row;
                if (!node.Value.TryGetTarget(out row)) Rows.Remove(node);
                else row.Update(members.Contains(row.NativeRow) && session != null && session.OwnsMemberRow(row.NativeRow) ? Index : null);
                node = next;
            }
        }

        internal static void Clear()
        { owner = null; session = null; Index.Clear(); pending = true; Flush(); }
    }
}
