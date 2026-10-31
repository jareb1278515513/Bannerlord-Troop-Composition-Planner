using System.IO;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TroopCompositionPlanner.Game.UI
{
    [PrefabExtension("PartyScreen", "descendant::*[@Id='MainPartyInnerPanel']/Children")]
    public sealed class PartyOverviewPatch : PrefabExtensionInsertPatch
    {
        public const string ResourceName = "TroopCompositionPlanner.PartyOverview.xml";
        public override InsertType Type => InsertType.Child;
        public override int Index => 0;

        [PrefabExtensionText]
        public string GetContent()
        {
            using (var stream = typeof(PartyOverviewPatch).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null) throw new FileNotFoundException("Missing embedded party overview fragment.");
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
    }
}
