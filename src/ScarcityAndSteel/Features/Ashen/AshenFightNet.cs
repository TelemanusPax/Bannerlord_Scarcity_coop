using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// A co-op battle's few facts that Coop doesn't carry: how much health a champion has left, known only to the machine that
    /// runs him, and that a horn was sounded. Whoever knows tells the authority, the others ask it, every two seconds and only
    /// while two players fight on the same field. Everything is forgotten after some seconds.
    /// </summary>
    internal static class AshenFightNet
    {
        internal const string Topic = "ashen.fight";
        internal const string HornMark = "horn:";
        private const double FreshSeconds = 20;
        private const int Most = 24;

        private static readonly Dictionary<string, KeyValuePair<string, DateTime>> Told = new Dictionary<string, KeyValuePair<string, DateTime>>(StringComparer.Ordinal);

        internal static void Register()
        {
            Told.Clear();
            SnsNet.OnRequest(Topic, request =>
            {
                if (request.Key.Length == 0 || request.Key.Length > 80 || request.Body.Length > 20 || request.Key.IndexOfAny(new[] { '=', '\n', '\r' }) >= 0) return null;
                Forget();
                if (Told.Count < Most || Told.ContainsKey(request.Key)) Told[request.Key] = new KeyValuePair<string, DateTime>(request.Body, DateTime.UtcNow);
                return null;
            });
            SnsNet.OnQuery(Topic, _ =>
            {
                Forget();
                return string.Join("\n", Told.Select(each => each.Key + "=" + each.Value.Key));
            });
        }

        private static void Forget()
        {
            foreach (var old in Told.Where(each => (DateTime.UtcNow - each.Value.Value).TotalSeconds > FreshSeconds).Select(each => each.Key).ToList()) Told.Remove(old);
        }

        internal static void TellHealth(string lordId, float share) => SnsNet.Send(Topic, lordId, share.ToString("0.000", CultureInfo.InvariantCulture));

        internal static void TellHorn(string heroId) => SnsNet.Send(Topic, HornMark + heroId, ((long)(DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalSeconds).ToString(CultureInfo.InvariantCulture));

        internal static void Ask() => SnsNet.Query(Topic, "");

        /// <summary>The last answer, line by line.</summary>
        internal static IEnumerable<KeyValuePair<string, string>> Read()
        {
            var text = SnsNet.Cached(Topic, "");
            if (string.IsNullOrEmpty(text)) yield break;
            foreach (var line in text.Split('\n'))
            {
                var at = line.IndexOf('=');
                if (at > 0) yield return new KeyValuePair<string, string>(line.Substring(0, at), line.Substring(at + 1).Trim());
            }
        }
    }
}
