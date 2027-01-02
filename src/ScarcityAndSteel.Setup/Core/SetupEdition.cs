using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// What one setup exe installs, checks and starts. Two exes are built from the same sources (DECISIONS ME2): the
    /// game's own Calradia, and Middle-earth with Tales from the Age of Men. Both carry the same mod build, so a PC can
    /// have both, and each exe starts the game with its own list of modules.
    /// </summary>
    public sealed class SetupEdition
    {
        /// <summary>The key of the assembly metadata that says which edition an exe is.</summary>
        public const string MetadataKey = "SetupEdition";

        public static readonly SetupEdition Calradia = new SetupEdition
        {
            Id = "calradia",
            Title = Pins.ModName,
            ExeName = "ScarcityAndSteel-Setup.exe",
            LoadOrder = Pins.OfficialModules.Concat(new[] { Pins.CoopId, Pins.ModId }).ToArray(),
            Installs = new[] { Pins.CoopId, Pins.ModId },
            SettingsFile = "settings.ini",
            CampaignZip = "ScarcityAndSteel-Campaign",
            // 5.9 to 6.1 measured, with a campaign of about 300 days.
            ServerGigabytes = 6,
            HostGigabytes = 16,
            TakesWarSails = true,
        };

        public static readonly SetupEdition MiddleEarth = new SetupEdition
        {
            Id = "middle-earth",
            Title = Pins.ModName + " in Middle-earth",
            ExeName = "ScarcityAndSteel-MiddleEarth-Setup.exe",
            LoadOrder = TaomPins.LoadOrder,
            Installs = new[] { Pins.CoopId, TaomPins.CompatId, Pins.ModId },
            SettingsFile = "settings-middle-earth.ini",
            CampaignZip = "ScarcityAndSteel-MiddleEarth-Campaign",
            ServerGigabytes = 10,
            HostGigabytes = 32,
            NeedsTaom = true,
        };

        private SetupEdition()
        {
        }

        public string Id { get; private set; }

        /// <summary>What the player plays, for the first line on the screen.</summary>
        public string Title { get; private set; }

        /// <summary>The name of this edition's exe.</summary>
        public string ExeName { get; private set; }

        /// <summary>Everything the game loads, in order, whatever its launcher has ticked.</summary>
        public IReadOnlyList<string> LoadOrder { get; private set; }

        /// <summary>The modules this setup installs itself.</summary>
        public IReadOnlyList<string> Installs { get; private set; }

        /// <summary>The mod's settings file of this edition, in Documents\...\Configs\ScarcityAndSteel.</summary>
        public string SettingsFile { get; private set; }

        /// <summary>
        /// The name of a packed campaign, without ".zip". Each edition has its own, so a setup only offers a campaign that
        /// its own list of modules can load.
        /// </summary>
        public string CampaignZip { get; private set; }

        /// <summary>The memory Coop's server takes when this PC hosts, and what a host's PC should have.</summary>
        public int ServerGigabytes { get; private set; }
        public int HostGigabytes { get; private set; }

        /// <summary>Tales from the Age of Men has to be installed, with everything <see cref="TaomPins"/> lists.</summary>
        public bool NeedsTaom { get; private set; }

        /// <summary>It can be played with War Sails. Tales from the Age of Men has a map of its own, without the sea's rules.</summary>
        public bool TakesWarSails { get; private set; }

        /// <summary>The edition's modules, with War Sails in its place after the game's own ones or without it.</summary>
        public IEnumerable<string> Modules(bool warSails)
        {
            foreach (var id in LoadOrder)
            {
                yield return id;
                if (warSails && TakesWarSails && id == Pins.OfficialModules[Pins.OfficialModules.Length - 1]) yield return Pins.WarSailsId;
            }
        }

        /// <summary>The edition with this id; Calradia for an exe that says nothing.</summary>
        public static SetupEdition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return Calradia;
            foreach (var edition in new[] { Calradia, MiddleEarth })
            {
                if (string.Equals(edition.Id, id, StringComparison.OrdinalIgnoreCase)) return edition;
            }

            throw new ArgumentException("There is no setup edition \"" + id + "\".");
        }
    }
}
