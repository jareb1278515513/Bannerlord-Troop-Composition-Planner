using System.IO;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TroopCompositionPlanner.Game.UI
{
    public abstract class MemberStatusPatchBase : PrefabExtensionInsertPatch
    {
        public const string ResourceName = "TroopCompositionPlanner.MemberStatus.xml";
        public override InsertType Type => InsertType.Child;
        // Local UIExtenderEx clamps an index past the child count to append.
        public override int Index => int.MaxValue;
        [PrefabExtensionText]
        public string GetContent()
        {
            using (var stream = typeof(MemberStatusPatchBase).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null) throw new FileNotFoundException("Missing embedded member status fragment.");
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
    }

    [PrefabExtension("PartyTroopTuple", "descendant::*[@Id='Main']/Children")]
    public sealed class PartyMemberStatusPatch : MemberStatusPatchBase { }

    [PrefabExtension("PartyTroopTupleLeft", "descendant::*[@Id='Main']/Children")]
    public sealed class PartyMemberStatusLeftPatch : MemberStatusPatchBase { }
}
