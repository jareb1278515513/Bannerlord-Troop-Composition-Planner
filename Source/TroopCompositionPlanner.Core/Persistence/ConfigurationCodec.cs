using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Persistence
{
    // Schema 1 is the first persisted format. Unknown data is never silently migrated.
    public static class ConfigurationCodec
    {
        public const int Schema = 1;
        public const int MaxPayloadCharacters = 4 * 1024 * 1024;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static bool TryEncode(PlannerConfiguration configuration, out string payload, out string issue)
        {
            payload = null; issue = ConfigurationValidator.Validate(configuration);
            if (issue != null) return false;
            try
            {
                using (var output = new BoundedWriter())
                {
                    using (var writer = XmlWriter.Create(output, new XmlWriterSettings {
                        OmitXmlDeclaration = true, CheckCharacters = true, NewLineHandling = NewLineHandling.Entitize }))
                    {
                        writer.WriteStartElement("planner");
                        writer.WriteAttributeString("schema", Schema.ToString(Invariant));
                        writer.WriteAttributeString("active", configuration.ActivePresetId);
                        foreach (var preset in configuration.Presets)
                        {
                            writer.WriteStartElement("preset");
                            writer.WriteAttributeString("id", preset.Id); writer.WriteAttributeString("name", preset.Name);
                            writer.WriteAttributeString("mode", preset.CapacityMode.ToString());
                            writer.WriteAttributeString("capacity", preset.ManualCapacity.ToString(Invariant));
                            writer.WriteStartElement("targets");
                            foreach (var target in preset.Targets)
                            {
                                writer.WriteStartElement("target"); writer.WriteAttributeString("id", target.TroopId);
                                writer.WriteAttributeString("percent", target.Percentage.ToString(Invariant)); writer.WriteEndElement();
                            }
                            writer.WriteEndElement(); writer.WriteStartElement("allocations");
                            foreach (var allocation in preset.TrainingAllocations)
                            {
                                writer.WriteStartElement("allocation"); writer.WriteAttributeString("source", allocation.SourceTroopId);
                                writer.WriteAttributeString("target", allocation.TargetTroopId);
                                writer.WriteAttributeString("count", allocation.Count.ToString(Invariant)); writer.WriteEndElement();
                            }
                            writer.WriteEndElement(); writer.WriteEndElement();
                        }
                        writer.WriteEndElement();
                    }
                    payload = output.ToString(); return true;
                }
            }
            catch (FormatException) { issue = "PayloadTooLarge"; }
            catch (ArgumentException) { issue = "InvalidConfigurationText"; }
            catch (XmlException) { issue = "InvalidConfigurationText"; }
            return false;
        }

        public static bool TryDecode(string payload, out PlannerConfiguration configuration, out string issue)
        {
            configuration = null; issue = null;
            if (payload == null) { issue = "PayloadRequired"; return false; }
            if (payload.Length > MaxPayloadCharacters) { issue = "PayloadTooLarge"; return false; }
            try
            {
                using (var input = new StringReader(payload))
                using (var reader = XmlReader.Create(input, new XmlReaderSettings {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                    MaxCharactersInDocument = MaxPayloadCharacters, IgnoreWhitespace = true }))
                {
                    Element(reader, "planner", "schema", "active");
                    if (reader.GetAttribute("schema") != Schema.ToString(Invariant))
                    { issue = "UnsupportedSchema"; return false; }
                    string active = Text(reader, "active", ConfigurationValidator.MaxIdLength);
                    var presets = new List<CompositionPreset>();
                    bool empty = reader.IsEmptyElement; reader.ReadStartElement();
                    if (!empty)
                    {
                        while (reader.MoveToContent() == XmlNodeType.Element)
                        {
                            if (presets.Count >= ConfigurationValidator.MaxPresets) throw new FormatException();
                            presets.Add(ReadPreset(reader));
                        }
                        reader.ReadEndElement();
                    }
                    if (reader.MoveToContent() != XmlNodeType.None) throw new FormatException();
                    var candidate = new PlannerConfiguration(presets, active);
                    issue = ConfigurationValidator.Validate(candidate);
                    if (issue != null) return false;
                    configuration = candidate; return true;
                }
            }
            catch (XmlException) { issue = "InvalidPayload"; }
            catch (FormatException) { issue = "InvalidPayload"; }
            catch (OverflowException) { issue = "InvalidPayload"; }
            catch (ArgumentException) { issue = "InvalidPayload"; }
            return false;
        }

        private static CompositionPreset ReadPreset(XmlReader reader)
        {
            Element(reader, "preset", "id", "name", "mode", "capacity");
            string id = Text(reader, "id", ConfigurationValidator.MaxIdLength);
            string name = Text(reader, "name", ConfigurationValidator.MaxNameLength);
            string modeText = reader.GetAttribute("mode");
            CapacityMode mode;
            if (modeText == "Automatic") mode = CapacityMode.Automatic;
            else if (modeText == "Manual") mode = CapacityMode.Manual;
            else throw new FormatException();
            int capacity = Integer(reader.GetAttribute("capacity"));
            if (reader.IsEmptyElement) throw new FormatException();
            reader.ReadStartElement(); Element(reader, "targets");
            var targets = new List<TroopTarget>();
            bool empty = reader.IsEmptyElement; reader.ReadStartElement();
            if (!empty)
            {
                while (reader.MoveToContent() == XmlNodeType.Element)
                {
                    if (targets.Count >= ConfigurationValidator.MaxTargetsPerPreset) throw new FormatException();
                    Element(reader, "target", "id", "percent");
                    targets.Add(new TroopTarget(Text(reader, "id", ConfigurationValidator.MaxIdLength), Percentage(reader.GetAttribute("percent"))));
                    Leaf(reader);
                }
                reader.ReadEndElement();
            }
            Element(reader, "allocations"); var allocations = new List<TrainingAllocation>();
            empty = reader.IsEmptyElement; reader.ReadStartElement();
            if (!empty)
            {
                while (reader.MoveToContent() == XmlNodeType.Element)
                {
                    if (allocations.Count >= ConfigurationValidator.MaxAllocationsPerPreset) throw new FormatException();
                    Element(reader, "allocation", "source", "target", "count");
                    allocations.Add(new TrainingAllocation(Text(reader, "source", ConfigurationValidator.MaxIdLength),
                        Text(reader, "target", ConfigurationValidator.MaxIdLength), Integer(reader.GetAttribute("count"))));
                    Leaf(reader);
                }
                reader.ReadEndElement();
            }
            reader.MoveToContent(); reader.ReadEndElement();
            return new CompositionPreset(id, name, targets, mode, capacity, allocations);
        }

        private static void Element(XmlReader reader, string name, params string[] attributes)
        {
            if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != name || reader.NamespaceURI.Length != 0)
                throw new FormatException();
            if (reader.AttributeCount != attributes.Length) throw new FormatException();
            foreach (string attribute in attributes) if (reader.GetAttribute(attribute) == null) throw new FormatException();
        }
        private static string Text(XmlReader reader, string attribute, int limit)
        {
            string value = reader.GetAttribute(attribute);
            if (value == null || value.Length > limit) throw new FormatException();
            return value;
        }
        private static void Leaf(XmlReader reader)
        {
            bool empty = reader.IsEmptyElement; reader.ReadStartElement();
            if (!empty) { reader.MoveToContent(); reader.ReadEndElement(); }
        }
        private static int Integer(string text)
        {
            int value;
            if (!int.TryParse(text, NumberStyles.None, Invariant, out value)) throw new FormatException();
            return value;
        }
        private static decimal Percentage(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 32) throw new FormatException();
            foreach (char c in text) if ((c < '0' || c > '9') && c != '.') throw new FormatException();
            decimal value;
            if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, Invariant, out value) ||
                NormalizeDecimal(text) != NormalizeDecimal(value.ToString(Invariant))) throw new FormatException();
            return value;
        }
        private static string NormalizeDecimal(string text)
        {
            if (text.IndexOf('.') >= 0) text = text.TrimEnd('0').TrimEnd('.');
            text = text.TrimStart('0');
            return text.Length == 0 ? "0" : text;
        }
        private sealed class BoundedWriter : StringWriter
        {
            private int count;
            public override Encoding Encoding => Encoding.UTF8;
            private void Reserve(int length)
            { if (length > MaxPayloadCharacters - count) throw new FormatException(); count += length; }
            public override void Write(char value) { Reserve(1); base.Write(value); }
            public override void Write(string value) { if (value != null) Reserve(value.Length); base.Write(value); }
            public override void Write(char[] buffer, int index, int length) { Reserve(length); base.Write(buffer, index, length); }
        }
    }
}
