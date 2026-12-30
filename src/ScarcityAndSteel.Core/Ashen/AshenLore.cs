using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Legends;

namespace ScarcityAndSteel.Core.Ashen
{
    /// <summary>A warlord a Host can come under.</summary>
    public sealed class AshenWarlord
    {
        public string Name;
        public string ByName;
        public bool IsWoman;

        /// <summary>What he shouts when the battle begins, when a third and two thirds of his strength are gone, and as he falls.</summary>
        public string[] Words;

        /// <summary>The relic he carries himself.</summary>
        public string RelicId;

        public string FullName => Name + " " + ByName;
    }

    /// <summary>The names and words of the Ashen Host. All of them are the mod's own.</summary>
    public static class AshenLore
    {
        public const string RealmName = "The Ashen Host";
        public const string InformalName = "Ashen Host";

        public static readonly AshenWarlord[] Warlords =
        {
            new AshenWarlord
            {
                Name = "Odrak", ByName = "the Ash King", RelicId = Relics.Cinderbrand,
                Words = new[]
                {
                    "Calradia! I have come to put you out.",
                    "Is this all? Bring me your kings!",
                    "Burn with me, then! BURN!",
                    "The fire... goes on... without me...",
                },
            },
            new AshenWarlord
            {
                Name = "Yselka", ByName = "Widow of Embers", IsWoman = true, RelicId = Relics.Heart,
                Words = new[]
                {
                    "Every hearth in this land was mine to begin with.",
                    "You cut well. So did my husband.",
                    "Come closer. It is warm here.",
                    "Cold... at last...",
                },
            },
            new AshenWarlord
            {
                Name = "Hrothmar", ByName = "Kiln-Born", RelicId = Relics.Mantle,
                Words = new[]
                {
                    "I was fired once already. You will not crack me.",
                    "A chip. Nothing more.",
                    "Harder! Harder! That is how iron is made!",
                    "So this... is what cracks...",
                },
            },
            new AshenWarlord
            {
                Name = "Sarvane", ByName = "of the Last Pyre", IsWoman = true, RelicId = Relics.Horn,
                Words = new[]
                {
                    "The last pyre is for the last king. Which of you is it?",
                    "I have buried better than you. I have burned better than you.",
                    "Sound the horns! Let the whole coast hear them die!",
                    "Light it... for me...",
                },
            },
        };

        private static readonly string[] Captains =
        {
            "Brannoc Soot-Hand", "Keth of the Nine Pyres", "Ragna Coal-Tongue", "Mael the Drowned", "Vey Bell-Ringer", "Ilmar Cold-Hearth", "Torvald Wick", "Dagna Smoke-Eater",
            "Oskar Black-Oar", "Sunna the Unburnt", "Grim Tallow", "Asta Cinder-Hair", "Wulf Half-Burnt", "Maren Salt-and-Ash", "Rurik the Charred", "Ylva Night-Torch",
        };

        private static readonly string[] Women = { "Ragna", "Dagna", "Sunna", "Asta", "Maren", "Ylva" };

        private static readonly string[] Seconds =
        {
            "Hadd", "Jorund", "Skaldi", "Brenna", "Eyvind", "Tove", "Kolgrim", "Signy", "Orm", "Hild", "Finnvar", "Runa", "Bolli", "Gyda", "Starkad", "Thyra",
        };

        private static readonly string[] SecondWomen = { "Brenna", "Tove", "Signy", "Hild", "Runa", "Gyda", "Thyra" };

        private static readonly string[] Houses = { "the Kindled", "the Nine Pyres", "the Black Oars", "the Unburnt", "the Cold Hearths", "the Bell-Ringers" };

        public static AshenWarlord WarlordOf(int coming) => Warlords[Math.Max(0, coming - 1) % Warlords.Length];

        /// <summary>The captains of a Host, the same on every machine and never twice in one Host.</summary>
        public static string[] CaptainsOf(int coming, int count) => Pick(Captains, coming, count);

        public static string[] SecondsOf(int coming, int count) => Pick(Seconds, coming, count);

        /// <summary>The bands of a Host: the warlord's own first.</summary>
        public static string[] HousesOf(int coming, int count) => new[] { Houses[0] }.Concat(Pick(Houses.Skip(1).ToArray(), coming, count - 1)).ToArray();

        public static bool IsWoman(string name)
        {
            var first = (name ?? "").Split(' ')[0];
            return Women.Contains(first) || SecondWomen.Contains(first) || Warlords.Any(each => each.IsWoman && each.Name == first);
        }

        private static string[] Pick(string[] from, int coming, int count)
        {
            // Walks through the list, so the next Host has other names until all have been used.
            var picked = new string[Math.Max(0, Math.Min(count, from.Length))];
            for (var i = 0; i < picked.Length; i++) picked[i] = from[(Math.Max(0, coming - 1) * count + i) % from.Length];
            return picked;
        }

        // ------------------------------------------------------------------------------------------------- the story

        /// <summary>The three signs before a landing: a title and what is told.</summary>
        public static KeyValuePair<string, string> Omen(int index, int coming, string coast)
        {
            var again = coming > 1;
            var warlord = WarlordOf(coming);
            switch (index)
            {
                case 0:
                    return Pair(again ? "The smell of smoke" : "A red star",
                        again
                            ? "The wells near " + coast + " taste of ash again. The old people know what that means and have begun to pack."
                            : "For three nights a red star has stood over the sea off " + coast + ". The fishermen say it is not a star. It moves, and it has oars.");
                case 1:
                    return Pair("The burnt ship",
                        "A ship drifted ashore near " + coast + ", black to the waterline, with nobody aboard. On the mast somebody had carved a name: " + warlord.FullName + ".");
                default:
                    return Pair("The sea is on fire",
                        "From the walls of " + coast + " they counted two hundred lights on the water last night. This morning there is smoke where they were, and it is coming closer.");
            }
        }

        public static KeyValuePair<string, string> Landing(int coming, string seat, int men)
            => Pair("The Ashen Host has landed",
                WarlordOf(coming).FullName + " came ashore with " + Number(men) + " soldiers and " + seat + " burned until morning. They want no tribute, and they send no heralds.");

        public static string Wave(int number, string seat, int men)
            => (number == 2 ? "More ships" : "Still more ships") + " have come in under the smoke at " + seat + ": " + Number(men) + " soldiers of the Ashen Host.";

        public static KeyValuePair<string, string> Broken(int coming, string by, string place)
        {
            var name = WarlordOf(coming).FullName;
            return Pair("The Ashen Host is broken",
                string.IsNullOrEmpty(by)
                    ? "The Ashen Host is gone: starved, scattered or drowned. Nobody saw what became of " + name + "."
                    : name + " fell to " + by + (string.IsNullOrEmpty(place) ? "" : " near " + place) + ". The Host threw down its torches, and the towns it held have opened their gates.");
        }

        /// <summary>Whether a name begins like a place the sentence can go on with "the".</summary>
        private static KeyValuePair<string, string> Pair(string title, string text) => new KeyValuePair<string, string>(title, text);

        public static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
    }

    /// <summary>What a relic is and does, for the windows.</summary>
    public sealed class RelicSort
    {
        public string Id;
        public string Name;
        public string Text;

        /// <summary>One line on what it does, with the numbers in force.</summary>
        public string Effect;
    }

    /// <summary>The seven relics of the Host and their numbers.</summary>
    public static class Relics
    {
        public const string Cinderbrand = "cinderbrand";
        public const string Heart = "heart";
        public const string Mantle = "mantle";
        public const string Horn = "horn";
        public const string Spurs = "spurs";
        public const string Standard = "standard";
        public const string Eye = "eye";

        /// <summary>Damage of a burning weapon on top of the blow.</summary>
        public const double BrandDamage = 0.25;

        /// <summary>Damage a second to somebody it set alight, and for how long.</summary>
        public const int BurnDamage = 4;

        public const int BurnSeconds = 5;

        public const double MantleMissiles = 0.6;
        public const double SpursSpeed = 0.15;
        public const double HeartHealth = 0.5;
        public const float HornRadius = 45f;
        public const float HornSeconds = 20f;
        public const float HornAgainSeconds = 120f;
        public const double HornDamage = 0.25;
        public const float HornMorale = 30f;
        public const float StandardMorale = 15f;
        public const double EyeSight = 0.35;

        public static readonly RelicSort[] All =
        {
            Sort(Cinderbrand, "Cinderbrand", "Not a sword: the fire of one. It takes to whatever blade you carry.",
                "Your melee weapon burns: 25% more damage, and those it strikes go on burning."),
            Sort(Heart, "Heart of the Pyre", "A coal the size of a fist that has not gone out in a hundred years.",
                "Once per battle a blow that would fell you leaves you standing in a ring of fire, with half your health."),
            Sort(Mantle, "Mantle of Smoke", "Archers swear they aimed true.", "Arrows, bolts and javelins do 40% less damage to you."),
            Sort(Horn, "The Horn of Ash", "It is heard in the chest first and in the ear after.",
                "Press the horn's key in battle: your soldiers near you take heart and strike 25% harder for 20 seconds, and the enemy's courage breaks. Again after two minutes."),
            Sort(Spurs, "Emberstride", "Spurs that leave a smoking print.", "Your horse is 15% faster in battle."),
            Sort(Standard, "The Black Standard", "It has never been washed, and nobody asks what with.", "Your soldiers begin every battle with higher morale and don't run while you stand."),
            Sort(Eye, "The Hollow Eye", "Something still looks through it.", "Your party sees 35% further on the map, and the War Table shows where every lord of the Host is."),
        };

        /// <summary>What the captains of a Host carry, first to last; the warlord carries his own.</summary>
        public static string[] OfCaptains(int coming, int count)
        {
            var warlords = AshenLore.WarlordOf(coming).RelicId;
            var others = All.Select(each => each.Id).Where(id => id != warlords).ToArray();
            var start = Math.Max(0, coming - 1) * count;
            return Enumerable.Range(0, Math.Min(count, others.Length)).Select(i => others[(start + i) % others.Length]).ToArray();
        }

        public static RelicSort Of(string id) => Array.Find(All, each => each.Id == id);

        public static string NameOf(string id) => Of(id)?.Name ?? "a relic";

        private static RelicSort Sort(string id, string name, string text, string effect) => new RelicSort { Id = id, Name = name, Text = text, Effect = effect };
    }
}
