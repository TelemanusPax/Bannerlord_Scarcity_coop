using System;
using System.Reflection;
using HarmonyLib;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>The two fast-forward buttons of Tales from the Age of Men's map bar, by name: the ordinary one and Extra Fast Forward.</summary>
    internal static class TaomTime
    {
        private const string Service = "TAOM.Features.TimeAcceleration.TimeAccelerationService";
        private const string Contract = "TAOM.Features.TimeAcceleration.ITimeAccelerationService";
        private const string Without = "co-op players have no Extra Fast Forward button";

        private static bool _searched;
        private static MethodInfo _extra;
        private static MethodInfo _ordinary;
        private static MethodInfo _offered;
        private static MethodInfo _active;

        /// <summary>This version of TAOM has all four members below.</summary>
        internal static bool Found
        {
            get
            {
                Search();
                return _extra != null && _ordinary != null && _offered != null && _active != null;
            }
        }

        /// <summary>What a click on the Extra Fast Forward button calls first.</summary>
        internal static MethodInfo ExtraPressed => Found ? _extra : null;

        /// <summary>What a click on the fast-forward button calls first.</summary>
        internal static MethodInfo OrdinaryPressed => Found ? _ordinary : null;

        /// <summary>Whether the map bar shows the Extra Fast Forward button.</summary>
        internal static MethodInfo IsOffered => Found ? _offered : null;

        /// <summary>Whether that button is lit.</summary>
        internal static MethodInfo IsActive => Found ? _active : null;

        /// <summary>Presses one of the two buttons in this game. TAOM's own settings say how fast each one is.</summary>
        internal static bool Press(bool extra)
        {
            if (!Found) return false;
            var service = AccessTools.Method(AccessTools.TypeByName("TAOM.IoC"), "Resolve")?.MakeGenericMethod(AccessTools.TypeByName(Contract)).Invoke(null, null);
            if (service == null) return false;
            (extra ? _extra : _ordinary).Invoke(service, null);
            return true;
        }

        private static void Search()
        {
            if (_searched) return;
            _searched = true;
            if (!GameWorld.MiddleEarth) return;
            _extra = TaomMethods.Find(Service, "EnterExtraFastForward", Without) as MethodInfo;
            _ordinary = TaomMethods.Find(Service, "EnterFastForward", Without) as MethodInfo;
            _offered = TaomMethods.Find(Service, "get_IsExtraFastForwardAvailable", Without) as MethodInfo;
            _active = TaomMethods.Find(Service, "get_IsExtraFastForwardActive", Without) as MethodInfo;
        }
    }
}
