// Stage 1 compile-only probe. This is not a loadable Bannerlord module.
// No methods in this file are executed by the validation script.
using System.Reflection;
using Bannerlord.UIExtenderEx;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.ObjectSystem;

namespace TroopCompositionPlanner.Probes
{
    internal static class ApiSurfaceProbe
    {
        // Compile-time access checks only: never attach this to game callbacks.
        public static object[] ReadSurface(PartyVM viewModel, PartyCharacterVM row)
        {
            MobileParty party = MobileParty.MainParty;
            TroopRoster members = party.MemberRoster;
            TroopRoster prisoners = party.PrisonRoster;
            int limit = party.Party.PartySizeLimit;
            TroopRosterElement element = members.GetElementCopyAtIndex(0);
            CharacterObject troop = element.Character;
            PartyScreenLogic logic = viewModel.PartyScreenLogic;
            return new object[]
            {
                limit, members.Count, members.VersionNo, members.TotalManCount,
                members.TotalWounded, members.GetTroopRoster(), prisoners,
                element.Number, element.WoundedNumber, troop.IsHero,
                troop.StringId, troop.UpgradeTargets, CharacterObject.All,
                MBObjectManager.Instance.GetObjectTypeList<CharacterObject>(),
                viewModel.MainPartyTroops, viewModel.MainPartyPrisoners,
                row.Character, row.Troop, row.IsHero, row.IsPrisoner,
                logic.MemberRosters, logic.PrisonerRosters,
                logic.LeftOwnerParty, logic.RightOwnerParty,
                CampaignEvents.OnPartySizeChangedEvent,
                CampaignEvents.PlayerUpgradedTroopsEvent
            };
        }

        public static bool CheckSaveSignature(IDataStore store, ref string payload)
        {
            return store.SyncData("troop_composition_planner_probe", ref payload);
        }

        // Validates registration signatures without invoking them.
        public static void CheckExtensionSignatures(UIExtender extender, Assembly assembly)
        {
            extender.Register(assembly);
            extender.Enable();
            extender.Disable();
        }
    }

    [ViewModelMixin("RefreshValues")]
    internal sealed class PartySurfaceMixinProbe : BaseViewModelMixin<PartyVM>
    {
        public PartySurfaceMixinProbe(PartyVM viewModel) : base(viewModel) { }
        public override void OnRefresh() { }
        public override void OnFinalize() { }
    }
}
