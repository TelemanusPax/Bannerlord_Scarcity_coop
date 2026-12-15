using System;
using System.Linq;
using System.Xml.Linq;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>The identity of a module, from its SubModule.xml.</summary>
    public sealed class ModuleInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
    }

    /// <summary>Reads the game's module and version files.</summary>
    public static class ModuleFiles
    {
        /// <summary>Id, Name and Version from a SubModule.xml, or null when the text isn't one.</summary>
        public static ModuleInfo ParseSubModule(string xml)
        {
            var root = Load(xml);
            if (root == null || !string.Equals(root.Name.LocalName, "Module", StringComparison.OrdinalIgnoreCase)) return null;
            return new ModuleInfo
            {
                Id = ValueOf(root, "Id"),
                Name = ValueOf(root, "Name"),
                Version = ValueOf(root, "Version"),
            };
        }

        /// <summary>The single-player version from bin\Win64_Shipping_Client\Version.xml, such as "v1.5.7".</summary>
        public static string ParseGameVersion(string xml)
        {
            var root = Load(xml);
            var singleplayer = root?.Elements().FirstOrDefault(e =>
                string.Equals(e.Name.LocalName, "Singleplayer", StringComparison.OrdinalIgnoreCase));
            return singleplayer == null ? null : Attribute(singleplayer, "value");
        }

        /// <summary>
        /// Below 0 when the first version ("v1.5.6") is older than the second, above 0 when it is newer, 0 when they are
        /// equal; null when either isn't a version.
        /// </summary>
        public static int? CompareVersions(string a, string b)
        {
            return Version.TryParse((a ?? string.Empty).TrimStart('v', 'e'), out var first) &&
                   Version.TryParse((b ?? string.Empty).TrimStart('v', 'e'), out var second)
                ? first.CompareTo(second)
                : (int?)null;
        }

        private static XElement Load(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return null;
            try
            {
                return XDocument.Parse(xml.TrimStart('﻿')).Root;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string ValueOf(XElement parent, string name)
        {
            var element = parent.Elements().FirstOrDefault(e =>
                string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
            return element == null ? null : Attribute(element, "value");
        }

        private static string Attribute(XElement element, string name)
        {
            return element.Attributes()
                .FirstOrDefault(a => string.Equals(a.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))?.Value;
        }
    }
}
