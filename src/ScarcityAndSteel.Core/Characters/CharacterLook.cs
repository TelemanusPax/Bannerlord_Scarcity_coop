using System;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Characters
{
    /// <summary>
    /// A character's looks as they travel from a player's game to the authority (DECISIONS CH2): the game's eight face
    /// keys, weight and build, and whether the character is a woman. Pure.
    /// </summary>
    public sealed class CharacterLook
    {
        public const int KeyCount = 8;

        public ulong[] Keys = new ulong[KeyCount];
        public float Weight = 0.5f;
        public float Build = 0.5f;
        public bool IsFemale;

        /// <summary>One line without the characters the co-op chat line has to escape; about 110 characters.</summary>
        public string Write()
        {
            var bytes = new byte[KeyCount * 8];
            for (var i = 0; i < KeyCount; i++)
                for (var b = 0; b < 8; b++)
                    bytes[i * 8 + b] = (byte)(Keys[i] >> (56 - 8 * b));
            return Convert.ToBase64String(bytes) + ";" + Weight.ToString("0.####", CultureInfo.InvariantCulture) + ";" +
                   Build.ToString("0.####", CultureInfo.InvariantCulture) + ";" + (IsFemale ? "f" : "m");
        }

        /// <summary>Null when the text isn't a face.</summary>
        public static CharacterLook Read(string text)
        {
            var parts = (text ?? "").Split(';');
            if (parts.Length != 4) return null;
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(parts[0]);
            }
            catch (FormatException)
            {
                return null;
            }

            if (bytes.Length != KeyCount * 8) return null;
            if (!Share(parts[1], out var weight) || !Share(parts[2], out var build)) return null;
            if (parts[3] != "f" && parts[3] != "m") return null;
            var look = new CharacterLook { Weight = weight, Build = build, IsFemale = parts[3] == "f" };
            for (var i = 0; i < KeyCount; i++)
            {
                ulong key = 0;
                for (var b = 0; b < 8; b++) key = key << 8 | bytes[i * 8 + b];
                look.Keys[i] = key;
            }

            return look;
        }

        private static bool Share(string text, out float value)
        {
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || float.IsNaN(value)) return false;
            value = Math.Max(0, Math.Min(1, value));
            return true;
        }
    }

    /// <summary>Names players give their characters (DECISIONS CH1). Pure.</summary>
    public static class CharacterName
    {
        public const int MaxLength = 50;

        /// <summary>
        /// The name as it will be kept: single spaces, none at the ends, no control characters. The game reads braces in a
        /// text as markup, so they are left out, too.
        /// </summary>
        public static string Clean(string name)
        {
            var text = new StringBuilder();
            foreach (var c in name ?? "")
            {
                if (c == '{' || c == '}' || char.IsControl(c) && !char.IsWhiteSpace(c)) continue;
                if (char.IsWhiteSpace(c))
                {
                    if (text.Length > 0 && text[text.Length - 1] != ' ') text.Append(' ');
                    continue;
                }

                text.Append(c);
            }

            return text.ToString().Trim();
        }

        /// <summary>A clean name that has a letter in it and isn't too long.</summary>
        public static bool IsUsable(string clean)
        {
            if (string.IsNullOrEmpty(clean) || clean.Length > MaxLength) return false;
            foreach (var c in clean)
                if (char.IsLetter(c)) return true;
            return false;
        }
    }
}
