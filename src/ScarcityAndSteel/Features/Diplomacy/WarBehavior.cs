using System;
using System.Collections.Generic;
using System.Text;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// Owns the war ledger (every ongoing war between kingdoms with its claims, and the last ended war of each pair).
    /// <list type="bullet">
    /// <item>Authority (single-player or the Coop server): records wars as they start (any path: kingdom decisions,
    /// players, rebellions, calls to war; DeclareWarAction fires WarDeclared for all of them), chooses claims, closes
    /// wars at peace with their final exhaustion and claims taken, and once an hour reconciles the ledger with the
    /// game's actual wars (wars it missed, claims switched on later). Saved under "sns_war_v1".</item>
    /// <item>Co-op player's game: has the ledger from the save it joined with; asks the authority for the current
    /// one ("war.state") when the Governance window opens and when a war starts or ends, and shows the war messages
    /// once the answer arrives.</item>
    /// </list>
    /// </summary>
    internal sealed class WarBehavior : CampaignBehaviorBase
    {
        private const string SaveKey = "sns_war_v1";

        /// <summary>Ended wars older than this are left out of "war.state" answers (bounds the answer's size).</summary>
        private const double AnswerEndedHours = 30 * 24;

        /// <summary>When the answer grows too long with them, only the wars that ended within these many hours.</summary>
        private static readonly double[] AnswerEndedSteps = { AnswerEndedHours, 10 * 24, 3 * 24 };

        /// <summary>
        /// Longest answer sent with ended wars included. One SnsNet message carries about 42,000 escaped characters (200
        /// chat lines), and only the line breaks need escaping here. Middle-earth's great war alone, 74 wars at once,
        /// takes about 12,000.
        /// </summary>
        private const int MaxAnswerLength = 30000;

        /// <summary>A co-op player's game drops a war message still waiting for the host's answer after this long.</summary>
        private const double PendingHours = 24;

        /// <summary>Real-time spacing of a co-op player's "war.state" queries (milliseconds), so bursts coalesce.</summary>
        private const int QuerySpacingMs = 2000;

        private const int MaxLoggedErrors = 5;

        private static WarBehavior _instance;

        private WarLedger _ledger = new WarLedger();
        private WarLedger _answer;
        private readonly List<PendingNews> _pending = new List<PendingNews>();
        private readonly List<WarRecord> _untold = new List<WarRecord>();
        private int _lastQueryTick;
        private bool _queriedOnce;
        private double _lastQueryHour = double.NegativeInfinity;
        private int _errors;
        private int _warsSeen;
        private int _peacesSeen;

        public WarBehavior()
        {
            _instance = this;
        }

        internal static WarBehavior Instance => _instance;

        /// <summary>The ledger this machine sees (see <see cref="WarState.Ledger"/>).</summary>
        internal WarLedger View => NetworkRole.IsCoopClient && _answer != null ? _answer : _ledger;

        internal static void Forget()
        {
            _instance = null;
            EndlessWars.Forget();
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.WarDeclared.AddNonSerializedListener(this, OnWarDeclared);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, OnMakePeace);
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, OnKingdomDestroyed);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                string text = null;
                // A co-op player's game (if it saves at all) keeps the freshest ledger it has seen.
                if (dataStore.IsSaving) text = WarLedgerCodec.Write(View);
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                if (text == null)
                {
                    _ledger = new WarLedger();
                    Log.Info("[" + WarState.FeatureId + "] No war data in this save; the wars going on get their claims within the hour.");
                    return;
                }

                var read = WarLedgerCodec.Read(text, out var problem);
                if (read == null)
                {
                    _ledger = new WarLedger();
                    Log.Warn("[" + WarState.FeatureId + "] War data unreadable (" + problem + "); starting fresh.");
                    return;
                }

                _ledger = read;
            }
            catch (Exception ex)
            {
                _ledger = new WarLedger();
                Log.Error(WarState.FeatureId, ex, "SyncData");
            }
        }

        // ------------------------------------------------------------------ events

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                if (NetworkRole.IsAuthority) Reconcile();
                else EndlessWars.Follow(_ledger);
                Log.Info("[" + WarState.FeatureId + "] " + Describe());
            }
            catch (Exception ex)
            {
                ReportError(ex, "session launch");
            }
        }

        private void OnWarDeclared(IFaction faction1, IFaction faction2, DeclareWarAction.DeclareWarDetail detail)
        {
            try
            {
                if (!(faction1 is Kingdom declarer) || !(faction2 is Kingdom defender) || declarer == defender) return;
                _warsSeen++;
                if (NetworkRole.IsAuthority)
                {
                    var record = _ledger.Active(declarer.StringId, defender.StringId);
                    if (record == null)
                    {
                        record = _ledger.Start(declarer.StringId, defender.StringId, CampaignTime.Now.ToHours, detail.ToString());
                        ChooseClaims(record, declarer, defender);
                        record.Endless = EndlessWars.Between(declarer, defender);
                        Log.Info("[" + WarState.FeatureId + "] " + declarer.StringId + " declares war on " + defender.StringId + " (" +
                                 detail + "); claims: " + ClaimList(record) + (record.Endless ? "; no peace can end it." : "."));
                    }

                    // Told within the hour, so that many at once (Middle-earth's great war) make one message.
                    if (NetworkRole.HasLocalPlayer && !_untold.Contains(record)) _untold.Add(record);
                    GovernancePanels.NotifyChanged();
                }
                else
                {
                    _pending.Add(new PendingNews(declarer.StringId, defender.StringId, false, CampaignTime.Now.ToHours));
                    RequestState(true);
                }
            }
            catch (Exception ex)
            {
                ReportError(ex, "war declared");
            }
        }

        /// <summary>
        /// Authority, just before the game makes peace (and resets the war's statistics): keeps both sides' final
        /// exhaustion. Called from <see cref="MakePeaceSnapshotPatch"/>.
        /// </summary>
        internal void BeforePeace(IFaction faction1, IFaction faction2)
        {
            if (!(faction1 is Kingdom a) || !(faction2 is Kingdom b)) return;
            var record = _ledger.Active(a.StringId, b.StringId);
            if (record != null) Snapshot(record, a, b);
        }

        private void OnMakePeace(IFaction faction1, IFaction faction2, MakePeaceAction.MakePeaceDetail detail)
        {
            try
            {
                if (!(faction1 is Kingdom a) || !(faction2 is Kingdom b) || a == b) return;
                _peacesSeen++;
                if (NetworkRole.IsAuthority)
                {
                    var record = _ledger.Active(a.StringId, b.StringId);
                    if (record == null) return;
                    Close(record);
                    Log.Info("[" + WarState.FeatureId + "] " + record.Declarer + " and " + record.Defender + " make peace (" + detail +
                             "); exhaustion " + record.ExhaustionDeclarer.ToString("0") + "/" + record.ExhaustionDefender.ToString("0") +
                             "; claims " + ClaimList(record) + ".");
                    TellWars();
                    if (NetworkRole.HasLocalPlayer) WarNews.AnnouncePeace(record);
                    GovernancePanels.NotifyChanged();
                }
                else
                {
                    EndlessWars.Ended(a, b);
                    _pending.Add(new PendingNews(a.StringId, b.StringId, true, CampaignTime.Now.ToHours));
                    RequestState(true);
                }
            }
            catch (Exception ex)
            {
                ReportError(ex, "peace");
            }
        }

        private void OnKingdomDestroyed(Kingdom kingdom)
        {
            try
            {
                if (kingdom == null || !NetworkRole.IsAuthority) return;
                foreach (var record in _ledger.Wars.ToArray())
                {
                    if (record.IsActive && record.Involves(kingdom.StringId)) Close(record);
                }
            }
            catch (Exception ex)
            {
                ReportError(ex, "kingdom destroyed");
            }
        }

        private void OnHourlyTick()
        {
            try
            {
                if (NetworkRole.IsAuthority)
                {
                    Reconcile();
                    TellWars();
                }
                else if (_pending.Count > 0)
                {
                    DropStalePending();
                    if (_pending.Count > 0 && CampaignTime.Now.ToHours - _lastQueryHour >= 1.0) RequestState(true);
                }
            }
            catch (Exception ex)
            {
                ReportError(ex, "hourly tick");
            }
        }

        private void TellWars()
        {
            if (_untold.Count == 0) return;
            var wars = _untold.ToArray();
            _untold.Clear();
            WarNews.AnnounceWars(wars);
        }

        // ------------------------------------------------------------------ authority

        /// <summary>
        /// Brings the ledger in line with the game: closes wars that ended unseen, adds wars it never saw start (both
        /// sides then claim as attackers), chooses claims switched on since, and refreshes each war's exhaustion.
        /// </summary>
        private void Reconcile()
        {
            var t = WarState.Tuning();
            var now = CampaignTime.Now.ToHours;
            foreach (var record in _ledger.Wars.ToArray())
            {
                var a = WarState.FindKingdom(record.Declarer);
                var b = WarState.FindKingdom(record.Defender);
                if (!record.IsActive)
                {
                    // Ended wars of a realm that is gone matter only for the "recent peace" lines; drop them after that.
                    if ((a == null || b == null || a.IsEliminated || b.IsEliminated) && now - record.EndHour > AnswerEndedHours)
                        _ledger.Wars.Remove(record);
                    continue;
                }

                if (a == null || b == null || a.IsEliminated || b.IsEliminated || !a.IsAtWarWith(b))
                {
                    Close(record);
                    continue;
                }

                Snapshot(record, a, b);
                record.Endless = EndlessWars.Between(a, b);
                if (!record.ClaimsChosen && t.Claims) ChooseClaims(record, a, b);
            }

            var kingdoms = new List<Kingdom>();
            foreach (var k in Kingdom.All)
            {
                if (k != null && !k.IsEliminated) kingdoms.Add(k);
            }

            kingdoms.Sort((x, y) => string.CompareOrdinal(x.StringId, y.StringId));
            for (var i = 0; i < kingdoms.Count; i++)
            {
                for (var j = i + 1; j < kingdoms.Count; j++)
                {
                    var a = kingdoms[i];
                    var b = kingdoms[j];
                    if (!a.IsAtWarWith(b) || _ledger.Active(a.StringId, b.StringId) != null) continue;
                    var stance = a.GetStanceWith(b);
                    var start = stance != null ? Math.Min(CampaignTime.Now.ToHours, stance.WarStartDate.ToHours) : CampaignTime.Now.ToHours;
                    var record = _ledger.Start(a.StringId, b.StringId, Math.Max(0, start), WarRecord.UnknownOrigin);
                    ChooseClaims(record, a, b);
                    Snapshot(record, a, b);
                    record.Endless = EndlessWars.Between(a, b);
                    Log.Info("[" + WarState.FeatureId + "] found the war " + a.StringId + " / " + b.StringId + "; claims: " +
                             ClaimList(record) + ".");
                }
            }
        }

        private static void Snapshot(WarRecord record, Kingdom a, Kingdom b)
        {
            record.SetExhaustion(a.StringId, WarState.Exhaustion(a, b));
            record.SetExhaustion(b.StringId, WarState.Exhaustion(b, a));
        }

        private void Close(WarRecord record)
        {
            foreach (var c in record.Claims) c.FinalOwner = WarState.OwnerOf(c.Settlement);
            _ledger.End(record, CampaignTime.Now.ToHours);
        }

        /// <summary>
        /// Claims of a new war: the declarer claims up to "claims per war" towns of the defender nearest its own towns
        /// and castles; the defender counter-claims up to "counter-claims" of the declarer's. A war whose start was not
        /// seen gives both sides the declarer's share. Nothing when war goals are off (chosen later if switched on).
        /// </summary>
        private static void ChooseClaims(WarRecord record, Kingdom declarer, Kingdom defender)
        {
            var t = WarState.Tuning();
            if (!t.Claims) return;
            record.ClaimsChosen = true;
            AddClaims(record, declarer, defender, t.ClaimsPerWar, ClaimKind.War);
            if (record.KnownDeclarer) AddClaims(record, defender, declarer, t.CounterClaims, ClaimKind.Counter);
            else AddClaims(record, defender, declarer, t.ClaimsPerWar, ClaimKind.War);
        }

        private static void AddClaims(WarRecord record, Kingdom claimant, Kingdom holder, int count, ClaimKind kind)
        {
            if (count <= 0) return;
            var own = new List<MapPlace>();
            var towns = new List<MapPlace>();
            foreach (var s in Settlement.All)
            {
                if (s == null || !s.IsActive || !s.IsFortification) continue;
                var owner = s.MapFaction;
                if (ReferenceEquals(owner, claimant))
                {
                    own.Add(new MapPlace(s.StringId, s.Position.X, s.Position.Y));
                }
                else if (ReferenceEquals(owner, holder) && s.IsTown && !record.HasClaim(claimant.StringId, s.StringId))
                {
                    towns.Add(new MapPlace(s.StringId, s.Position.X, s.Position.Y));
                }
            }

            foreach (var id in ClaimPicker.NearestTowns(towns, own, count))
            {
                record.Claims.Add(new WarClaim(claimant.StringId, id, kind, holder.StringId));
            }
        }

        /// <summary>
        /// Authority: the "war.state" answer (ongoing wars and those ended in the last 30 days; fewer of the ended ones, or
        /// none, if that would not fit in one SnsNet message).
        /// </summary>
        internal static string AnswerState(SnsRequest request)
        {
            var behavior = _instance;
            if (behavior == null) return null;
            var now = CampaignTime.Now.ToHours;
            foreach (var record in behavior._ledger.Wars)
                if (record.IsActive) record.Endless = EndlessWars.Between(WarState.FindKingdom(record.Declarer), WarState.FindKingdom(record.Defender));
            foreach (var hours in AnswerEndedSteps)
            {
                var text = WarLedgerCodec.Write(behavior._ledger, now - hours);
                if (text.Length <= MaxAnswerLength) return text;
            }

            return WarLedgerCodec.Write(behavior._ledger, double.PositiveInfinity);
        }

        // ------------------------------------------------------------------ co-op player's game

        /// <summary>
        /// Every frame. In Middle-earth a war can become one without end while it goes on, which no event tells a player's
        /// game, so it asks for the host's ledger once after joining and then once a campaign day. (Coop runs the game's
        /// hourly event only at the host.)
        /// </summary>
        internal void PlayerTick()
        {
            if (!GameWorld.MiddleEarth || !NetworkRole.IsCoopClient || !CampaignState.Started) return;
            if (CampaignTime.Now.ToHours - _lastQueryHour >= CampaignTime.HoursInDay) RequestState(true);
        }

        /// <summary>
        /// A co-op player's game asks the authority for its ledger. <paramref name="urgent"/> (a war started or ended)
        /// skips the once-an-hour limit; queries still go out at most once every two seconds.
        /// </summary>
        internal void RequestState(bool urgent)
        {
            if (!NetworkRole.IsCoopClient || !SnsNet.Available) return;
            var now = CampaignTime.Now.ToHours;
            if (!urgent && _answer != null && now - _lastQueryHour < 1.0) return;
            var tick = Environment.TickCount;
            if (_queriedOnce && unchecked(tick - _lastQueryTick) < QuerySpacingMs) return;
            _queriedOnce = true;
            _lastQueryTick = tick;
            _lastQueryHour = now;
            SnsNet.Query(WarState.QueryTopic, WarState.QueryKey);
        }

        /// <summary>SnsNet.StateReceived: a "war.state" answer arrived (co-op player's game; also single-player if asked).</summary>
        internal static void OnStateReceived(string topic, string key)
        {
            if (!string.Equals(topic, WarState.QueryTopic, StringComparison.Ordinal)) return;
            var behavior = _instance;
            if (behavior == null) return;
            try
            {
                var text = SnsNet.Cached(topic, key);
                if (text == null) return;
                var ledger = WarLedgerCodec.Read(text, out var problem);
                if (ledger == null)
                {
                    Log.Warn("[" + WarState.FeatureId + "] unreadable war state from the host: " + problem);
                    return;
                }

                behavior._answer = ledger;
                EndlessWars.Follow(ledger);
                behavior.AnnouncePending();
                GovernancePanels.NotifyChanged();
            }
            catch (Exception ex)
            {
                behavior.ReportError(ex, "war state answer");
            }
        }

        private void AnnouncePending()
        {
            DropStalePending();
            if (_answer == null || _pending.Count == 0) return;
            var wars = new List<WarRecord>();
            for (var i = 0; i < _pending.Count; i++)
            {
                var p = _pending[i];
                WarRecord record;
                if (p.Peace)
                {
                    record = _answer.LastEnded(p.A, p.B);
                    if (record == null || record.EndHour < p.Hour - 1.0) continue;
                    if (Settings.On(K.WarMessages)) WarNews.AnnouncePeace(record);
                }
                else
                {
                    record = _answer.Active(p.A, p.B);
                    if (record == null) continue;
                    wars.Add(record);
                }

                _pending.RemoveAt(i);
                i--;
            }

            WarNews.AnnounceWars(wars);
        }

        private void DropStalePending()
        {
            var now = CampaignTime.Now.ToHours;
            _pending.RemoveAll(p => now - p.Hour > PendingHours || now < p.Hour - PendingHours);
        }

        // ------------------------------------------------------------------ status

        internal string Describe()
        {
            var view = View;
            var t = WarState.Tuning();
            var sb = new StringBuilder();
            sb.Append("exhaustion ").Append(t.Exhaustion ? "on" : "off")
                .Append(", claims ").Append(t.Claims ? "on" : "off")
                .Append(", reunify ").Append(t.Reunify ? "on" : "off")
                .Append(", AI ").Append(t.AiDecisions ? "on" : "off")
                .Append("; role ").Append(NetworkRole.Name)
                .Append("; ").Append(view.ActiveCount).Append(" wars tracked, ").Append(view.Wars.Count - view.ActiveCount)
                .Append(" ended kept");
            if (NetworkRole.IsCoopClient) sb.Append(_answer != null ? "; host's state received" : "; showing the joined save's state");
            sb.Append("; seen ").Append(_warsSeen).Append(" war starts, ").Append(_peacesSeen).Append(" peaces; errors ").Append(_errors)
                .Append("; fingerprint ").Append(view.Fingerprint());
            return sb.ToString();
        }

        /// <summary>Console report: every tracked war with exhaustion and claims.</summary>
        internal string Report()
        {
            var view = View;
            var sb = new StringBuilder();
            sb.AppendLine(Describe());
            foreach (var w in view.Wars)
            {
                var a = WarState.FindKingdom(w.Declarer);
                var b = WarState.FindKingdom(w.Defender);
                var exA = w.IsActive && a != null && b != null ? WarState.Exhaustion(a, b) : w.ExhaustionDeclarer;
                var exB = w.IsActive && a != null && b != null ? WarState.Exhaustion(b, a) : w.ExhaustionDefender;
                sb.Append(w.IsActive ? "WAR   " : "ENDED ").Append(w.Declarer).Append(" vs ").Append(w.Defender)
                    .Append(" (").Append(w.Origin).Append(", day ").Append((w.StartHour / CampaignTime.HoursInDay).ToString("0"));
                if (!w.IsActive) sb.Append(" to ").Append((w.EndHour / CampaignTime.HoursInDay).ToString("0"));
                sb.Append("); exhaustion ").Append(exA.ToString("0.0")).Append(" / ").Append(exB.ToString("0.0")).AppendLine();
                foreach (var c in w.Claims)
                {
                    var owner = w.IsActive ? WarState.OwnerOf(c.Settlement) : c.FinalOwner;
                    sb.Append("    ").Append(c.Claimant).Append(c.Kind == ClaimKind.Counter ? " counter-claims " : " claims ")
                        .Append(WarState.NameOf(c.Settlement)).Append(" (").Append(c.Settlement).Append("): ")
                        .Append(c.StateFor(owner)).Append(", held by ").Append(owner ?? "?").AppendLine();
                }
            }

            foreach (var id in WarState.ReunifyClaimants())
            {
                var k = WarState.FindKingdom(id);
                if (k == null) continue;
                var targets = WarState.ReunifyTargets(k);
                sb.Append("REUNIFY ").Append(id).Append(": ").Append(targets.Count).Append(" imperial towns held by others");
                if (targets.Count > 0)
                {
                    sb.Append(" (");
                    for (var i = 0; i < targets.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(targets[i].Name).Append('/').Append(targets[i].MapFaction?.StringId);
                    }

                    sb.Append(')');
                }

                sb.AppendLine();
            }

            AppendScores(sb);
            return sb.ToString();
        }

        /// <summary>
        /// Diagnostics: per kingdom, how many clans can afford to propose a war, and the full model chain's score of
        /// declaring war on each kingdom it is not at war with against the game's threshold (our bias in brackets);
        /// per war, each side's score of making peace and whether the other side accepts.
        /// </summary>
        private static void AppendScores(StringBuilder sb)
        {
            try
            {
                var model = Campaign.Current?.Models?.DiplomacyModel;
                if (model == null) return;
                var t = WarState.Tuning();
                foreach (var a in Kingdom.All)
                {
                    if (a == null || a.IsEliminated || a.RulingClan == null) continue;
                    var cost = model.GetInfluenceCostOfProposingWar(a.RulingClan);
                    int clans = 0, able = 0;
                    foreach (var c in a.Clans)
                    {
                        if (c == null || c.IsEliminated || c.IsUnderMercenaryService) continue;
                        clans++;
                        if (c.Influence >= 100f && c.Influence > cost) able++;
                    }

                    sb.Append("SCORES ").Append(a.StringId).Append(": ").Append(able).Append('/').Append(clans)
                        .Append(" clans can propose a war (cost ").Append(cost).Append(", ruler ")
                        .Append(a.RulingClan.Influence.ToString("0")).Append(')');
                    foreach (var b in Kingdom.All)
                    {
                        if (b == null || b == a || b.IsEliminated) continue;
                        if (a.IsAtWarWith(b))
                        {
                            var peace = model.GetScoreOfDeclaringPeace(a, b);
                            var accepted = model.IsPeaceSuitable(a, b);
                            sb.Append("; peace with ").Append(b.StringId).Append(' ').Append(Short(peace))
                                .Append(accepted ? "" : " REFUSED");
                            continue;
                        }

                        var score = model.GetScoreOfDeclaringWar(a, b, a.RulingClan, out _);
                        var threshold = model.GetDecisionMakingThreshold(b);
                        var wants = WarDecisions.WantsImperialWar(WarState.IsImperialPair(a, b), WarState.Residual(a, b),
                            WarState.WorstOngoingExhaustion(a), t);
                        var days = a.GetStanceWith(b)?.PeaceDeclarationDate.ElapsedDaysUntilNow ?? 0f;
                        sb.Append("; war on ").Append(b.StringId).Append(' ').Append(Short(score))
                            .Append(wants ? " [reunify]" : "").Append(" of ").Append(Short(threshold));
                        if (days <= 20f) sb.Append(" (truce)");
                    }

                    sb.AppendLine();
                }
            }
            catch (Exception ex)
            {
                sb.Append("SCORES failed: ").Append(ex.Message).AppendLine();
            }
        }

        private static string Short(float v)
        {
            if (float.IsNaN(v)) return "NaN";
            var abs = Math.Abs(v);
            if (abs >= 1000000f) return (v / 1000000f).ToString("0.0") + "M";
            if (abs >= 1000f) return (v / 1000f).ToString("0") + "k";
            return v.ToString("0");
        }

        private static string ClaimList(WarRecord record)
        {
            if (record.Claims.Count == 0) return "none";
            var sb = new StringBuilder();
            foreach (var c in record.Claims)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(c.Claimant).Append(c.Kind == ClaimKind.Counter ? " counter " : " ").Append(c.Settlement);
                if (c.FinalOwner != null) sb.Append(" (").Append(c.StateFor(c.FinalOwner)).Append(')');
            }

            return sb.ToString();
        }

        private void ReportError(Exception ex, string where)
        {
            _errors++;
            if (_errors <= MaxLoggedErrors)
            {
                Log.Error(WarState.FeatureId, ex, where);
                if (_errors == MaxLoggedErrors) Log.Warn("[" + WarState.FeatureId + "] further errors are counted but not logged.");
            }
        }

        private readonly struct PendingNews
        {
            public PendingNews(string a, string b, bool peace, double hour)
            {
                A = a;
                B = b;
                Peace = peace;
                Hour = hour;
            }

            public string A { get; }
            public string B { get; }
            public bool Peace { get; }
            public double Hour { get; }
        }
    }
}
