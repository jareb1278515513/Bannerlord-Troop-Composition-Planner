using System.IO;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TroopCompositionPlanner.Game.UI
{
    public abstract class PrisonerStatusPatchBase : PrefabExtensionInsertPatch
    {
        public const string ResourceName = "TroopCompositionPlanner.PrisonerStatus.xml";
        public override InsertType Type => InsertType.Child;
        public override int Index => int.MaxValue;
        [PrefabExtensionText]
        public string GetContent()
        {
            using (var stream = typeof(PrisonerStatusPatchBase).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null) throw new FileNotFoundException("Missing embedded prisoner status fragment.");
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
    }
    [PrefabExtension("PartyTroopTuple", "descendant::*[@Id='Main']/Children")]
    public sealed class PartyPrisonerStatusPatch : PrisonerStatusPatchBase { }
    [PrefabExtension("PartyTroopTupleLeft", "descendant::*[@Id='Main']/Children")]
    public sealed class PartyPrisonerStatusLeftPatch : PrisonerStatusPatchBase { }
}
