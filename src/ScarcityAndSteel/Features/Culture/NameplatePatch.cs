using System;
using System.Collections.Generic;
using System.Threading;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>
    /// The culture mixture texts of the day for the map's settlement names, published by the main thread after each
    /// daily step as an immutable snapshot, read by the nameplate view models (which refresh on worker threads). The
    /// names are composed in Features/Towns/SettlementNameplatePatch.cs; culture shows there only when
    /// culture.nameplate.enabled is on (off by default: the Governance window's Culture section shows it).
    /// </summary>
    internal static class NameplateText
    {
        private static IReadOnlyDictionary<string, string> _texts = new Dictionary<string, string>();
        private static int _version;

        public static int Version => Volatile.Read(ref _version);

        public static void Publish(IReadOnlyDictionary<string, string> texts)
        {
            Volatile.Write(ref _texts, texts ?? new Dictionary<string, string>());
            Interlocked.Increment(ref _version);
            Towns.SettlementNameplates.Touch();
        }

        public static string For(string settlementId)
        {
            if (settlementId == null) return null;
            var texts = Volatile.Read(ref _texts);
            return texts.TryGetValue(settlementId, out var text) ? text : null;
        }
    }
}
