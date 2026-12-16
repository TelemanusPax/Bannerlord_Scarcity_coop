using System;
using System.Collections.Generic;
using System.Globalization;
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

        /// <summary>The Bannerlord it says it is made for, such as "v1.5.7" or "v1.5.7.*"; null when it doesn't say.</summary>
        public string MadeFor { get; set; }

        /// <summary>The modules it can't do without.</summary>
        public IReadOnlyList<string> Needs { get; set; } = new string[0];
    }

    /// <summary>Reads the game's module and version files.</summary>
    public static class ModuleFiles
    {
        private const string GameId = "Native";

        /// <summary>What a SubModule.xml says, or null when the text isn't one.</summary>
        public static ModuleInfo ParseSubModule(string xml)
        {
            var root = Load(xml);
            if (root == null || !string.Equals(root.Name.LocalName, "Module", StringComparison.OrdinalIgnoreCase)) return null;

            // The game's own list of what a module depends on, and the longer one that the launchers of the community read.
            var needs = Children(root, "DependedModules", "DependedModule")
                .Concat(Children(root, "DependedModuleMetadatas", "DependedModuleMetadata")
                    .Where(e => string.Equals(Attribute(e, "order"), "LoadBeforeThis", StringComparison.OrdinalIgnoreCase)))
                .Where(e => !string.IsNullOrEmpty(Attribute(e, "id")) && !string.Equals(Attribute(e, "optional"), "true", StringComparison.OrdinalIgnoreCase))
                .ToList();
            return new ModuleInfo
            {
                Id = ValueOf(root, "Id"),
                Name = ValueOf(root, "Name"),
                Version = ValueOf(root, "Version"),
                MadeFor = needs.Where(e => string.Equals(Attribute(e, "id"), GameId, StringComparison.OrdinalIgnoreCase))
                    .Select(e => Attribute(e, "version") ?? Attribute(e, "DependentVersion")).LastOrDefault(v => !string.IsNullOrEmpty(v)),
                Needs = needs.Select(e => Attribute(e, "id")).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            };
        }

        /// <summary>
        /// Whether a module made for that version ("v1.5.7.*") is for this game ("v1.5.7"): the first three numbers count, as
        /// far as it names them. One that doesn't say, or in a way setup can't read, is taken for this game.
        /// </summary>
        public static bool IsFor(string madeFor, string game)
        {
            string[] wanted = (madeFor ?? string.Empty).Trim().TrimStart('v', 'e').Split('.'), has = (game ?? string.Empty).Trim().TrimStart('v', 'e').Split('.');
            for (int i = 0; i < Math.Min(3, Math.Min(wanted.Length, has.Length)); i++)
            {
                if (!int.TryParse(wanted[i], NumberStyles.None, CultureInfo.InvariantCulture, out int one) ||
                    !int.TryParse(has[i], NumberStyles.None, CultureInfo.InvariantCulture, out int other)) return true;
                if (one != other) return false;
            }
            return true;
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

        private static IEnumerable<XElement> Children(XElement root, string list, string name) => root.Elements()
            .Where(e => string.Equals(e.Name.LocalName, list, StringComparison.OrdinalIgnoreCase)).Elements()
            .Where(e => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));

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
