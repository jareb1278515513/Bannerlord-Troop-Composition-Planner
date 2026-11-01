using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace TroopCompositionPlanner.Core.Presentation
{
    // Read a selected embedded catalog once, never from a frame or roster calculation.
    public sealed class TranslationCatalog
    {
        private readonly Dictionary<string, string> values;
        private TranslationCatalog(Dictionary<string, string> values) { this.values = values; }
        public bool TryGet(string id, out string text) => values.TryGetValue(id, out text);
        public int Count => values.Count;
        public static TranslationCatalog Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 };
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var reader = XmlReader.Create(stream, settings))
            {
                reader.MoveToContent();
                if (reader.Name != "base" || reader.GetAttribute("type") != "string" || !reader.ReadToDescendant("strings"))
                    throw new FormatException("Invalid translation catalog.");
                using (var entries = reader.ReadSubtree())
                {
                    while (entries.Read())
                    {
                        if (entries.NodeType != XmlNodeType.Element || entries.Depth == 0) continue;
                        if (entries.Depth != 1 || entries.Name != "string" || values.Count >= 512)
                            throw new FormatException("Invalid translation entry.");
                        string id = entries.GetAttribute("id"), text = entries.GetAttribute("text");
                        if (string.IsNullOrEmpty(id) || !id.StartsWith("tcp_", StringComparison.Ordinal) || id.Length > 256 ||
                            string.IsNullOrWhiteSpace(text) || text.Length > 32768 || values.ContainsKey(id))
                            throw new FormatException("Invalid translation value.");
                        values.Add(id, text);
                    }
                }
                while (reader.Read()) { } // Validate the entire bounded document, including its tail.
            }
            if (values.Count == 0) throw new FormatException("Empty translation catalog.");
            return new TranslationCatalog(values);
        }
    }
}
