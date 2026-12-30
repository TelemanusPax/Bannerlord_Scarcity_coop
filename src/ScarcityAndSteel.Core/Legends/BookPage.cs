using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>The whole chronicle as one web page that needs nothing else: a keepsake to read or send.</summary>
    public static class BookPage
    {
        public static string Html(Chronicle book, string title, string ownClan, string playerId, int today)
        {
            var page = new StringBuilder();
            page.Append("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>")
                .Append(Text(title)).Append("</title>\n<style>\n").Append(Style).Append("</style></head><body><main>\n");
            page.Append("<header><h1>").Append(Text(title)).Append("</h1><p>Written down to ").Append(Text(ChronicleDate.Long(today))).Append("</p></header>\n");

            Standings(page, book);
            foreach (var year in book.Years())
            {
                page.Append("<section><h2>").Append(N(year));
                if (book.YearTitles.TryGetValue(year, out var name)) page.Append(" <small>").Append(Text(name)).Append("</small>");
                page.Append("</h2>\n");
                foreach (var entry in book.OfYear(year))
                {
                    page.Append("<p class=\"").Append(entry.Kind.ToString().ToLowerInvariant()).Append(entry.Concerns(ownClan) ? " own" : "").Append("\"><time>")
                        .Append(Text(ChronicleDate.Short(entry.Day))).Append("</time>").Append(Text(entry.Text)).Append("</p>\n");
                }

                if (book.YearTitles.ContainsKey(year))
                {
                    page.Append("<ul>");
                    foreach (var line in YearReview.Lines(book, year, ownClan)) page.Append("<li>").Append(Text(line)).Append("</li>");
                    page.Append("</ul>\n");
                }

                page.Append("</section>\n");
            }

            if (book.Battles.Count > 0)
            {
                page.Append("<section><h2>Great battles</h2><div class=\"wide\"><table><tr><th>Battle</th><th>Day</th><th>Soldiers</th><th>Fallen</th><th>Victor</th></tr>\n");
                foreach (var battle in book.Battles.OrderByDescending(each => each.Total).Take(40))
                {
                    page.Append("<tr><td>").Append(Text(BattleProse.Capital(battle.Name))).Append("</td><td>").Append(Text(ChronicleDate.Long(battle.Day)))
                        .Append("</td><td>").Append(BattleProse.Number(battle.Total)).Append("</td><td>").Append(BattleProse.Number(battle.Lost)).Append("</td><td>")
                        .Append(Text(battle.AttackerWon ? battle.Attacker : battle.Defender)).Append("</td></tr>\n");
                }

                page.Append("</table></div></section>\n");
            }

            var legends = book.Lords.Values.Where(each => each.Epithet.Length > 0).OrderByDescending(each => each.Fame).Take(40).ToList();
            if (legends.Count > 0)
            {
                page.Append("<section><h2>Names of renown</h2>\n");
                foreach (var lord in legends)
                    page.Append("<p><b>").Append(Text(lord.Applied.Length > 0 ? lord.Applied : lord.FullName(false))).Append("</b>, ")
                        .Append(Text(Epithets.Reason(lord.Epithet))).Append(". ").Append(Text(lord.Tell())).Append(".</p>\n");
                page.Append("</section>\n");
            }

            var rivals = book.Rivals.Where(each => each.PlayerId == playerId && each.Level > 0).OrderByDescending(each => each.Grudge).ToList();
            if (rivals.Count > 0)
            {
                page.Append("<section><h2>Rivals</h2>\n");
                foreach (var rival in rivals)
                    page.Append("<p><b>").Append(Text(rival.LordName)).Append("</b>, ").Append(Text(rival.Ended ? "dead" : rival.Title.ToLowerInvariant())).Append(". ")
                        .Append(Text(rival.Tell(today))).Append("</p>\n");
                page.Append("</section>\n");
            }

            return page.Append("</main></body></html>\n").ToString();
        }

        private static void Standings(StringBuilder page, Chronicle book)
        {
            if (book.Standings.Count == 0) return;
            page.Append("<section><h2>The realms</h2>\n");
            foreach (var day in book.Standings.GroupBy(each => each.Day).OrderBy(each => each.Key))
            {
                var total = Math.Max(1, day.Sum(each => each.Fiefs));
                page.Append("<div class=\"bar\"><time>").Append(Text(ChronicleDate.Long(day.Key))).Append("</time><div>");
                foreach (var realm in day.Where(each => each.Fiefs > 0).OrderByDescending(each => each.Fiefs))
                {
                    if (!book.Realms.TryGetValue(realm.Realm, out var name)) continue;
                    var colour = "#" + (name.Color & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);
                    page.Append("<i style=\"width:").Append((100.0 * realm.Fiefs / total).ToString("0.##", CultureInfo.InvariantCulture)).Append("%;background:")
                        .Append(colour).Append("\" title=\"").Append(Text(name.Name + ": " + realm.Fiefs + " fiefs, " + BattleProse.Number(realm.Soldiers) + " soldiers")).Append("\"></i>");
                }

                page.Append("</div></div>\n");
            }

            page.Append("<p class=\"key\">");
            var last = book.Standings.Max(each => each.Day);
            foreach (var realm in book.Standings.Where(each => each.Day == last && each.Fiefs > 0).OrderByDescending(each => each.Fiefs))
            {
                if (!book.Realms.TryGetValue(realm.Realm, out var name)) continue;
                page.Append("<span><i style=\"background:#").Append((name.Color & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture)).Append("\"></i>")
                    .Append(Text(name.Name)).Append(' ').Append(N(realm.Fiefs)).Append("</span>");
            }

            page.Append("</p></section>\n");
        }

        /// <summary>Names come from the game and from players: never let one be read as markup.</summary>
        public static string Text(string text)
            => (text ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        private const string Style =
            "body{margin:0;background:#2a2119;color:#2f2417;font:18px/1.6 Georgia,'Times New Roman',serif}\n" +
            "main{max-width:760px;margin:0 auto;padding:48px 56px;background:#e9dcc0;box-shadow:0 0 60px #000}\n" +
            "header{text-align:center;border-bottom:2px solid #8a2f1f;margin-bottom:32px}h1{font-size:38px;line-height:1.15;margin:0 0 8px;font-weight:normal}\n" +
            "header p{font-style:italic;color:#6b563a}h2{font-weight:normal;font-size:28px;color:#8a2f1f;border-bottom:1px solid #b9a478;margin:40px 0 16px}\n" +
            "h2 small{font-size:18px;font-style:italic;color:#6b563a;margin-left:12px}p{margin:0 0 12px}time{color:#7a6340;font-size:14px;margin-right:12px;white-space:nowrap}\n" +
            ".own{border-left:3px solid #8a2f1f;padding-left:12px}ul{font-style:italic;color:#54421f}.wide{overflow-x:auto}table{border-collapse:collapse;width:100%;font-size:15px}\n" +
            "th,td{text-align:left;padding:6px 10px 6px 0;border-bottom:1px solid #cdb98f;vertical-align:top}.bar{display:flex;align-items:center;margin:4px 0}\n" +
            ".bar time{width:130px;flex:none}.bar div{display:flex;flex:1;height:18px}.bar i{display:block;height:100%}.key span{display:inline-block;margin:0 16px 4px 0;font-size:15px}\n" +
            ".key i{display:inline-block;width:12px;height:12px;margin-right:6px}@media(max-width:600px){main{padding:24px 16px}}\n";
    }
}
