using System;
using System.Reflection;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Tales from the Age of Men gives the player's character a career (a few perks and one ability in battle) beside the game's
    /// skills, and opens it from the character screen, which the skill tree stands in front of. The skill tree therefore
    /// has a button of its own for it (DECISIONS ME10). TAOM's screen is opened by name; it closes back to the map.
    /// </summary>
    internal static class TaomCareer
    {
        /// <summary>TAOM's careers (v2.0.42.3) give points at levels 1, 5, 10, 15, 20 and 25.</summary>
        private const int LastLevel = 25;

        private static bool _resolved;
        private static MethodBase _open;

        internal static bool Available
        {
            get
            {
                if (_resolved) return _open != null;
                _resolved = true;
                if (GameWorld.MiddleEarth)
                {
                    _open = TaomMethods.Find("TAOM.Features.CareerSystem.UI.GauntletCareerScreen", "OpenCareerScreen",
                        "the skill tree has no Career button; the career is in the Classic view", typeof(bool), typeof(bool));
                }

                return _open != null;
            }
        }

        /// <summary>
        /// The character's level-up to this level brings career points, so the character button lights up: TAOM itself only
        /// notes them in its log.
        /// </summary>
        internal static bool GivesPointsAt(int level) => Available && level <= LastLevel && (level == 1 || level % 5 == 0);

        internal static void Open()
        {
            if (!Available) return;
            try
            {
                // Not to choose another career (TAOM has a conversation for that), and not back to the character screen.
                _open.Invoke(null, new object[] { false, false });
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "opening TAOM's career screen");
            }
        }
    }
}
