using System.IO;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace TroopCompositionPlanner.Game.UI
{
    public abstract class TransferStatusPatchBase : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => int.MaxValue;
        [PrefabExtensionText]
        public string GetContent()
        {
            using (var stream = typeof(TransferStatusPatchBase).Assembly.GetManifestResourceStream("TroopCompositionPlanner.TransferStatus.xml"))
            {
                if (stream == null) throw new FileNotFoundException("Missing transfer status fragment.");
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }
    }
    [PrefabExtension("PartyTroopTuple", "descendant::*[@Id='Main']/Children")]
    public sealed class PartyTransferStatusPatch : TransferStatusPatchBase { }
    [PrefabExtension("PartyTroopTupleLeft", "descendant::*[@Id='Main']/Children")]
    public sealed class PartyTransferStatusLeftPatch : TransferStatusPatchBase { }
}
