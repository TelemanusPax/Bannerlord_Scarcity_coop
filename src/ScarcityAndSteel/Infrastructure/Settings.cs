using System;
using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Read access to the settings in force right now: the campaign's copy while a campaign is running (in co-op the
    /// host's), otherwise this machine's local defaults. Cheap and thread-safe (immutable snapshot swapped
    /// atomically), so it can be called from models, AI ticks and mission ticks.
    ///
    /// Usage: <c>if (!Settings.On(K.EconomyWages)) return baseResult; var m = Settings.Float(K.EconomyWageMult);</c>
    /// </summary>
    public static class Settings
    {
        private static volatile SettingsValues _current = SettingsValues.Defaults(GameWorld.Edition);

        public static SettingsValues Current => _current;

        public static bool On(string key) => _current.GetBool(key);

        public static int Int(string key) => _current.GetInt(key);

        public static float Float(string key) => _current.GetFloat(key);

        public static double Double(string key) => _current.Get(key);

        /// <summary>Raised (on the caller's thread) whenever the settings in force change.</summary>
        public static event Action Changed;

        internal static void Replace(SettingsValues values, string reason)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            _current = values;
            Log.Info("Settings now from " + reason + "; fingerprint " + values.Fingerprint() + ".");
            try
            {
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error("settings", ex, "Settings.Changed handler");
            }
        }
    }
}
