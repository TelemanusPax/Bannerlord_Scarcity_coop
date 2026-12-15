using System;
using System.Collections.Generic;
using SandBox.Tournaments.MissionLogics;
using ScarcityAndSteel.Core.Cavalry;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Horse crashes (<see cref="HorseCrash"/>): every frame of a battle or a tournament match (CV21), each horse with a
    /// rider this machine simulates is watched. When a galloping horse is down to a stop within the stop time, the logic looks for what stopped it:
    /// a spear, pike or lance point that hit it just before (recorded from the hit), then something solid right in front
    /// of it (a short probe at chest and knee height that sees objects that block a horse: trees, rocks, walls, fences,
    /// never the ground), then, only when switched on, soldiers or horses in front of it. With a cause the horse takes damage and
    /// its rider may be thrown (with 1 damage, the least the game acts on), both as blows the horse and rider deal
    /// themselves (like the game's fall damage), so they run through the game's own damage, death and dismount handling.
    ///
    /// Coop: only riders this machine simulates are watched (the player's own troops in his game, the other parties'
    /// riders on the mission host), so each crash is decided once, on the machine that owns the horse and rider. Coop
    /// copies the dismount to the other games and never forwards a self-dealt blow, so nothing is applied twice.
    /// </summary>
    internal sealed class HorseCrashLogic : MissionLogic
    {
        // From the horse's centre: an object touching the chest of a stopped horse is within about 2 m.
        private const float ProbeLength = 2.5f;
        private const float ProbeLowHeight = 0.6f;
        private const float ProbeHighHeight = 1.4f;
        private const float ProbeThickness = 0.25f;
        private const float PointHitGrace = 0.5f;
        private const float Cooldown = 3f;
        private const float MenRadius = 3.5f;
        private const float MenCos = 0.6f;
        private const float TuningInterval = 2f;

        /// <summary>
        /// Mission seconds between two looks at the galloping horses (DECISIONS PF3): 20 a second instead of every frame. A
        /// look reads every ridden horse's velocity from the engine, which at 1000 soldiers cost 0.38 ms a frame. A stop's
        /// time since the last gallop is measured between looks, so up to two intervals long; one interval is taken off.
        /// </summary>
        private const float WatchInterval = 0.05f;

        /// <summary>
        /// Mission seconds between two scans for the battle's horses (DECISIONS PF3). Telling a horse from a soldier is an
        /// engine call; asking it for every agent at every look cost more than the looks themselves. A horse that arrives
        /// between scans (a reinforcement) is watched from the next one, at most a second later.
        /// </summary>
        private const float MountScanInterval = 1f;
        private const float ThrowCheckDelay = 1.5f;
        private const int ThrowDamage = 1;

        private MountRecord[] _records = new MountRecord[512];
        private readonly List<ThrowCheck> _checks = new List<ThrowCheck>();
        private CrashTuning _t = CrashTuning.Defaults;
        private bool _on;
        private bool _tournament;
        private bool _impactOn;
        private float _impactFactor, _impactMin, _impactGallop;
        private float _nextTuning = -1f;
        private float _nextWatch;
        private float _nextMountScan;
        private readonly List<Agent> _mounts = new List<Agent>(256);
        private CrashStats _stats = new CrashStats();

        /// <summary>The logic of the battle in progress, or null.</summary>
        internal static HorseCrashLogic Current { get; private set; }

        /// <summary>
        /// Autotest only: whether the last forced test crash's rider was seen on foot at the throw check
        /// (<see cref="ThrowCheckDelay"/> after the throw); null until that check has run. A thrown AI rider may get back
        /// on the same horse soon after, so a later look can't tell whether the throw worked.
        /// </summary>
        internal bool? LastTestThrowOnFoot { get; private set; }

        /// <summary>What happened in the last battle that ended (for the status line and the autotest).</summary>
        internal static CrashStats LastBattle { get; private set; }

        /// <summary>What has happened in this battle so far.</summary>
        internal CrashStats Stats => _stats;

        private struct MountRecord
        {
            public Agent Mount;
            public float TopSpeed;
            public float GallopAt;
            public float GallopSpeed;
            public float DirX, DirY;
            public float PointHitAt;
            public float CooldownUntil;
        }

        private struct ThrowCheck
        {
            public Agent Rider;
            public Agent Mount;
            public float At;
            public bool Test;
        }

        // Not OnBehaviorInitialize: the game calls that before it asks the modules for their behaviours, so a logic
        // added in OnMissionBehaviorInitialize never gets it. EarlyStart runs for every behaviour after that step.
        public override void EarlyStart()
        {
            base.EarlyStart();
            Current = this;
            _stats = new CrashStats();
            try
            {
                // A tournament's arena (CV21): its matches are fought in battle mode but are none of the battle kinds.
                _tournament = Mission?.GetMissionBehavior<TournamentBehavior>() != null;
                _stats.Where = _tournament ? "tournament" : "battle";
            }
            catch (Exception ex)
            {
                _tournament = false;
                Log.Error(CavalryIds.Crash, ex, "init");
            }
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                if (ReferenceEquals(Current, this)) Current = null;
                // Town, tavern and practice-arena scenes get the logic too (it watches only battles and tournament matches):
                // they leave the last counts alone.
                if (_stats.Watched)
                {
                    LastBattle = _stats;
                    Log.Info("cavalry: horse crashes this " + _stats.Where + ": " + _stats.Describe());
                }
                _checks.Clear();
                _mounts.Clear();
                _records = new MountRecord[0];
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Crash, ex, "remove");
            }

            base.OnRemoveBehavior();
        }

        public override void OnMissionTick(float dt)
        {
            var mission = Mission;
            if (mission == null) return;
            try
            {
                var now = mission.CurrentTime;
                if (now >= _nextTuning) ReadTuning(now);
                if (_checks.Count > 0) RunThrowChecks(now);
                if (!_on || mission.Mode != MissionMode.Battle) return;
                if (!(mission.IsFieldBattle || mission.IsSiegeBattle || mission.IsSallyOutBattle || _tournament)) return;
                if (now < _nextWatch) return;
                _nextWatch = now + WatchInterval;
                Watch(mission, now);
            }
            catch (Exception ex)
            {
                _nextTuning = mission.CurrentTime + 5f;
                _on = false;
                Log.Error(CavalryIds.Crash, ex, "tick");
            }
        }

        /// <summary>Remembers a spear, pike or lance point hitting a horse (a possible cause of a dead stop).</summary>
        public override void OnAgentHit(Agent affectedAgent, Agent affectorAgent, in MissionWeapon affectorWeapon, in Blow blow,
            in AttackCollisionData attackCollisionData)
        {
            try
            {
                if (!_on || affectedAgent == null || !affectedAgent.IsMount || blow.IsMissile) return;
                var cls = blow.WeaponRecord.WeaponClass;
                var polearm = cls == WeaponClass.OneHandedPolearm || cls == WeaponClass.TwoHandedPolearm || cls == WeaponClass.LowGripPolearm;
                if (!polearm) return;
                var kind = HorseDamage.Classify(false, false, true, blow.StrikeType == StrikeType.Thrust, blow.DamageType == DamageTypes.Pierce,
                    affectorAgent != null && affectorAgent.IsDoingPassiveAttack);
                if (kind != HorseHitKind.PolearmPoint) return;
                RecordOf(affectedAgent).PointHitAt = Mission?.CurrentTime ?? 0f;
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Crash, ex, "hit");
            }
        }

        private void ReadTuning(float now)
        {
            _nextTuning = now + TuningInterval;
            _on = Settings.On(K.CavCrash);
            _t = new CrashTuning
            {
                GallopShare = Settings.Float(K.CavCrashGallopShare),
                FullShare = Settings.Float(K.CavCrashFullShare),
                StopSpeed = Settings.Float(K.CavCrashStopSpeed),
                StopTime = Settings.Float(K.CavCrashStopTime),
                MaxThrowChance = Settings.Float(K.CavCrashThrowChance),
                DamageMult = Settings.Float(K.CavCrashDamageMult),
                RidingLow = Settings.Int(K.CavCrashRidingLow),
                RidingHigh = Settings.Int(K.CavCrashRidingHigh),
                CountMen = Settings.On(K.CavCrashMen),
            };
            _impactOn = Settings.On(K.CavImpact);
            _impactFactor = Settings.Float(K.CavImpactSpeedFactor);
            _impactMin = Settings.Float(K.CavImpactMinSpeed);
            _impactGallop = Settings.Float(K.CavImpactGallopSpeed);
        }

        private void ScanMounts(Mission mission)
        {
            _mounts.Clear();
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent != null && agent.IsMount) _mounts.Add(agent);
            }
        }

        private void Watch(Mission mission, float now)
        {
            if (now >= _nextMountScan)
            {
                _nextMountScan = now + MountScanInterval;
                ScanMounts(mission);
            }

            for (var i = 0; i < _mounts.Count; i++)
            {
                var horse = _mounts[i];
                if (horse == null || !horse.IsActive()) continue;
                var rider = horse.RiderAgent;
                if (rider == null || !rider.IsActive())
                {
                    ForgetGallop(horse);
                    continue;
                }

                // Only riders this machine simulates (in Coop the others are puppets with no controller).
                if (rider.Controller != AgentControllerType.AI && rider.Controller != AgentControllerType.Player) continue;

                ref var r = ref RecordOf(horse);
                if (r.TopSpeed <= 0f)
                {
                    r.TopSpeed = TopSpeedOf(horse);
                    _stats.NoteHorse(r.TopSpeed);
                }

                var velocity = horse.GetCurrentVelocity();
                var speed = velocity.Length;
                if (speed >= HorseCrash.GallopSpeed(r.TopSpeed, in _t))
                {
                    r.GallopAt = now;
                    r.GallopSpeed = speed;
                    r.DirX = velocity.x / speed;
                    r.DirY = velocity.y / speed;
                    continue;
                }

                if (r.GallopAt <= 0f || speed > _t.StopSpeed) continue;

                // Down to a stop since the last galloping moment: classify it once.
                var since = Math.Max(0f, now - r.GallopAt - WatchInterval);
                r.GallopAt = 0f;
                _stats.NoteStop(since);
                if (!HorseCrash.IsDeadStop(since, speed, in _t))
                {
                    _stats.Gradual++;
                    continue;
                }

                _stats.DeadStops++;
                if (now < r.CooldownUntil) continue;
                var cause = FindCause(mission, horse, rider, in r, now);
                if (cause == CrashCause.None)
                {
                    _stats.NoCause++;
                    continue;
                }

                r.CooldownUntil = now + Cooldown;
                Crash(horse, rider, r.GallopSpeed, r.TopSpeed, r.DirX, r.DirY, cause, now, false);
            }
        }

        private CrashCause FindCause(Mission mission, Agent horse, Agent rider, in MountRecord r, float now)
        {
            var pointHit = r.PointHitAt > 0f && now - r.PointHitAt <= _t.StopTime + PointHitGrace;
            if (pointHit) return HorseCrash.Cause(true, false, false, _t.CountMen);
            var position = horse.Position;
            if (ObstacleAhead(mission.Scene, position, r.DirX, r.DirY, out var distance, out var steepGround))
            {
                _stats.NoteObstacle(distance);
                return HorseCrash.Cause(false, true, false, _t.CountMen);
            }

            // Men and horses in front are looked for even when they don't count, for the battle's log line.
            var men = MenAhead(mission, horse, rider, position, r.DirX, r.DirY);
            if (men && !_t.CountMen) _stats.MenNotCounted++;
            if (steepGround) _stats.SteepGround++;
            return HorseCrash.Cause(false, false, men, _t.CountMen);
        }

        /// <summary>
        /// An object right in front of the horse, at chest height (a tree, a wall) or knee height (a rock, a fence). The
        /// ground never counts, however steep: a horse is stopped the same way where the ground it may cross ends, at the
        /// foot of a hill or the battlefield's edge, without running into anything (in the 1.3.0 test battles that was most
        /// of the chest probe's hits). <paramref name="steepGround"/> reports ground at chest height, for the log only.
        /// The probes ignore what a horse walks through (bodies, dropped items, water).
        /// </summary>
        private static bool ObstacleAhead(Scene scene, Vec3 position, float dirX, float dirY, out float distance, out bool steepGround)
        {
            distance = 0f;
            steepGround = false;
            if (scene == null) return false;
            var reach = new Vec3(dirX * ProbeLength, dirY * ProbeLength, 0f);
            var high = position + new Vec3(0f, 0f, ProbeHighHeight);
            if (scene.RayCastForClosestEntityOrTerrain(high, high + reach, out var highDistance, out WeakGameEntity highEntity, ProbeThickness,
                    BodyFlags.CommonCollisionExcludeFlagsForAgent) && highDistance <= ProbeLength)
            {
                if (highEntity.IsValid)
                {
                    distance = highDistance;
                    return true;
                }

                steepGround = true;
            }

            var low = position + new Vec3(0f, 0f, ProbeLowHeight);
            if (scene.RayCastForClosestEntityOrTerrain(low, low + reach, out var lowDistance, out WeakGameEntity lowEntity, ProbeThickness,
                    BodyFlags.CommonCollisionExcludeFlagsForAgent) && lowDistance <= ProbeLength && lowEntity.IsValid)
            {
                distance = lowDistance;
                return true;
            }

            return false;
        }

        private static bool MenAhead(Mission mission, Agent horse, Agent rider, Vec3 position, float dirX, float dirY)
        {
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a == null || ReferenceEquals(a, horse) || ReferenceEquals(a, rider) || !a.IsActive()) continue;
                var p = a.Position;
                var dx = p.x - position.x;
                var dy = p.y - position.y;
                var d2 = dx * dx + dy * dy;
                if (d2 > MenRadius * MenRadius || d2 < 1e-4f) continue;
                if ((dx * dirX + dy * dirY) / (float)Math.Sqrt(d2) >= MenCos) return true;
            }

            return false;
        }

        private void Crash(Agent horse, Agent rider, float speed, float topSpeed, float dirX, float dirY, CrashCause cause, float now, bool test)
        {
            var horseTier = TierOf(horse, rider, EquipmentIndex.Horse);
            var saddleTier = TierOf(horse, rider, EquipmentIndex.HorseHarness);
            var riding = RidingOf(rider);
            var protection = test ? 0f : HorseCrash.Protection(horseTier, saddleTier, riding, in _t);
            var severity = test ? 1f : HorseCrash.Severity(speed, HorseCrash.FullGallopSpeed(topSpeed, in _t));
            var charge = horse.GetAgentDrivenPropertyValue(DrivenProperty.MountChargeDamage);
            var impact = _impactOn ? ChargeImpact.MagnitudeMultiplier(speed, _impactFactor, _impactMin, _impactGallop) : 1f;
            var damage = HorseCrash.HorseDamage(HorseCrash.ChargeDamage(speed, charge) * impact, protection, test ? 1f : _t.DamageMult);
            var chance = test ? 1f : HorseCrash.ThrowChance(severity, protection, _t.MaxThrowChance);
            var roll = MBRandom.RandomFloat;
            var throwRider = chance > 0f && roll < chance;

            if (test) _stats.TestCrashes++;
            else _stats.NoteCrash(cause);

            var dir = new Vec3(dirX, dirY, 0f);
            var dealt = (int)Math.Round(damage);
            if (dealt > 0)
            {
                HitHorse(horse, dealt, dir);
                _stats.Damage += dealt;
                if (dealt > _stats.MaxDamage) _stats.MaxDamage = dealt;
                if (!horse.IsActive() || horse.Health <= 0f) _stats.HorsesKilled++;
            }

            var thrown = false;
            if (throwRider && rider.IsActive() && ReferenceEquals(rider.MountAgent, horse))
            {
                ThrowRider(rider, dir, speed);
                _checks.Add(new ThrowCheck { Rider = rider, Mount = horse, At = now + ThrowCheckDelay, Test = test });
                _stats.Thrown++;
                thrown = true;
            }

            Log.Debug("cavalry: " + (test ? "test crash" : "crash (" + cause + ")") + " at " + speed.ToString("0.0") + " m/s (top " +
                      topSpeed.ToString("0.0") + "): horse tier " + horseTier + ", saddle tier " + saddleTier + ", Riding " + riding +
                      " -> protection " + protection.ToString("0.00") + ", horse damage " + dealt + ", throw chance " + chance.ToString("0.00") +
                      (thrown ? ", rider thrown" : ", rider kept his seat"));
        }

        /// <summary>The crash's damage, dealt by the horse to itself (as the game deals fall damage), silently.</summary>
        private static void HitHorse(Agent horse, int damage, Vec3 dir)
        {
            var blow = new Blow(horse.Index);
            blow.DamageType = DamageTypes.Blunt;
            blow.BlowFlag = BlowFlags.NoSound;
            blow.AttackType = AgentAttackType.Collision;
            blow.StrikeType = StrikeType.Invalid;
            blow.VictimBodyPart = BoneBodyPartType.Chest;
            blow.BoneIndex = 0;
            blow.GlobalPosition = horse.Position + dir + new Vec3(0f, 0f, 1f);
            blow.Direction = dir * -1f;
            blow.SwingDirection = blow.Direction;
            blow.InflictedDamage = damage;
            blow.BaseMagnitude = damage;
            blow.DamageCalculated = true;
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
            var collision = default(AttackCollisionData);
            horse.RegisterBlow(blow, in collision);
        }

        /// <summary>
        /// Throws the rider off forward: a blow of 1 damage that lets the game dismount him. Agent.HandleBlow returns
        /// before it applies a blow's flags (here CanDismount) when the blow deals no damage, so 1 is the least that
        /// works.
        /// </summary>
        private static void ThrowRider(Agent rider, Vec3 dir, float speed)
        {
            var blow = new Blow(rider.Index);
            blow.DamageType = DamageTypes.Blunt;
            blow.BlowFlag = BlowFlags.CanDismount | BlowFlags.NoSound;
            blow.AttackType = AgentAttackType.Collision;
            blow.StrikeType = StrikeType.Invalid;
            blow.VictimBodyPart = BoneBodyPartType.Chest;
            blow.BoneIndex = 0;
            blow.GlobalPosition = rider.Position + new Vec3(0f, 0f, 1.5f);
            blow.Direction = dir;
            blow.SwingDirection = dir;
            blow.InflictedDamage = ThrowDamage;
            blow.BaseMagnitude = Math.Max(1f, speed);
            blow.DamageCalculated = true;
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
            var collision = default(AttackCollisionData);
            rider.RegisterBlow(blow, in collision);
        }

        /// <summary>Checks, a moment later, that thrown riders really came off (for the log and the autotest).</summary>
        private void RunThrowChecks(float now)
        {
            for (var i = _checks.Count - 1; i >= 0; i--)
            {
                var c = _checks[i];
                if (now < c.At) continue;
                _checks.RemoveAt(i);
                if (c.Rider == null || !c.Rider.IsActive()) continue;
                var onFoot = !ReferenceEquals(c.Rider.MountAgent, c.Mount);
                if (onFoot) _stats.ThrowsConfirmed++;
                else _stats.ThrowsFailed++;
                if (c.Test) LastTestThrowOnFoot = onFoot;
            }
        }

        /// <summary>
        /// Autotest only: crashes this rider's horse as the worst case (no protection, a sure throw) at its full-gallop
        /// speed. Returns what was done, or null if the rider has no horse.
        /// </summary>
        internal string ForceTestCrash(Agent rider)
        {
            var horse = rider?.MountAgent;
            if (horse == null || !horse.IsActive() || !rider.IsActive()) return null;
            var now = Mission?.CurrentTime ?? 0f;
            ref var r = ref RecordOf(horse);
            if (r.TopSpeed <= 0f) r.TopSpeed = TopSpeedOf(horse);
            var speed = HorseCrash.FullGallopSpeed(r.TopSpeed, in _t);
            var heading = horse.GetMovementDirection();
            if (heading.LengthSquared < 1e-4f) heading = new Vec2(1f, 0f);
            heading.Normalize();
            var before = horse.Health;
            r.CooldownUntil = now + Cooldown;
            LastTestThrowOnFoot = null;
            Crash(horse, rider, speed, r.TopSpeed, heading.x, heading.y, CrashCause.Obstacle, now, true);
            return "horse " + before.ToString("0") + " -> " + (horse.IsActive() ? horse.Health.ToString("0") : "dead") + " hp at " +
                   speed.ToString("0.0") + " m/s (charge " + horse.GetAgentDrivenPropertyValue(DrivenProperty.MountChargeDamage).ToString("0.00") +
                   ")";
        }

        private ref MountRecord RecordOf(Agent horse)
        {
            var i = horse.Index;
            if (i >= _records.Length)
            {
                var grown = new MountRecord[Math.Max(i + 1, _records.Length * 2)];
                Array.Copy(_records, grown, _records.Length);
                _records = grown;
            }

            ref var r = ref _records[i];
            if (!ReferenceEquals(r.Mount, horse)) r = new MountRecord { Mount = horse };
            return ref r;
        }

        private void ForgetGallop(Agent horse)
        {
            var i = horse.Index;
            if (i >= 0 && i < _records.Length && ReferenceEquals(_records[i].Mount, horse)) _records[i].GallopAt = 0f;
        }

        private static float TopSpeedOf(Agent horse)
        {
            try
            {
                return horse.GetMaximumForwardUnlimitedSpeed();
            }
            catch
            {
                return 0f;
            }
        }

        /// <summary>Tier of the item in the horse or harness slot, 0 to 6 (0 for an empty slot or an item below tier 1).</summary>
        private static int TierOf(Agent horse, Agent rider, EquipmentIndex slot)
        {
            var item = horse.SpawnEquipment?[slot].Item ?? rider?.SpawnEquipment?[slot].Item;
            return item == null ? 0 : Math.Max(0, (int)item.Tier + 1);
        }

        private static int RidingOf(Agent rider)
        {
            try
            {
                var model = MissionGameModels.Current?.AgentStatCalculateModel;
                if (model != null) return model.GetEffectiveSkill(rider, DefaultSkills.Riding);
            }
            catch (Exception)
            {
                // Fall back to the character's own skill.
            }

            return rider.Character?.GetSkillValue(DefaultSkills.Riding) ?? 0;
        }

        /// <summary>Counts for one battle, logged when it ends.</summary>
        internal sealed class CrashStats
        {
            public int Mounts, Stops, Gradual, DeadStops, NoCause, ByPoint, ByObstacle, ByMen, Crashes, Thrown, ThrowsConfirmed, ThrowsFailed,
                HorsesKilled, TestCrashes, SteepGround, MenNotCounted;

            /// <summary>"battle" or "tournament" (for the log line).</summary>
            public string Where = "battle";

            /// <summary>Obstacle crashes by the obstacle's distance from the horse's centre: up to 1, 1.5, 2, 2.5 m.</summary>
            public readonly int[] ObstacleDistances = new int[4];

            public float Damage, MaxDamage;
            public float TopMin = float.MaxValue, TopMax, TopSum;
            public int TopCount, UnknownTop;

            /// <summary>Anything was watched or tested (a battle or tournament match, not a town or practice scene).</summary>
            public bool Watched => Mounts > 0 || Crashes > 0 || TestCrashes > 0;

            /// <summary>Stops from a gallop by how long they took: up to 0.25 s, 0.5 s, 1 s, 2 s, longer.</summary>
            public readonly int[] StopTimes = new int[5];

            public void NoteHorse(float topSpeed)
            {
                Mounts++;
                if (!(topSpeed > 1f))
                {
                    UnknownTop++;
                    return;
                }

                TopCount++;
                TopSum += topSpeed;
                if (topSpeed < TopMin) TopMin = topSpeed;
                if (topSpeed > TopMax) TopMax = topSpeed;
            }

            public void NoteStop(float seconds)
            {
                Stops++;
                StopTimes[seconds <= 0.25f ? 0 : seconds <= 0.5f ? 1 : seconds <= 1f ? 2 : seconds <= 2f ? 3 : 4]++;
            }

            public void NoteObstacle(float distance)
            {
                ObstacleDistances[distance <= 1f ? 0 : distance <= 1.5f ? 1 : distance <= 2f ? 2 : 3]++;
            }

            public void NoteCrash(CrashCause cause)
            {
                Crashes++;
                if (cause == CrashCause.PolearmPoint) ByPoint++;
                else if (cause == CrashCause.Obstacle) ByObstacle++;
                else if (cause == CrashCause.MenOrHorses) ByMen++;
            }

            public string Describe()
            {
                var top = TopCount > 0
                    ? "top speeds " + TopMin.ToString("0.0") + "-" + TopMax.ToString("0.0") + " m/s (average " + (TopSum / TopCount).ToString("0.0") + ")"
                    : "no top speeds";
                return Mounts + " horse(s) with riders watched, " + top + (UnknownTop > 0 ? ", " + UnknownTop + " without a top speed" : "") +
                       "; " + Stops + " stop(s) from a gallop (by time taken: up to 0.25 s " + StopTimes[0] + ", 0.5 s " + StopTimes[1] +
                       ", 1 s " + StopTimes[2] + ", 2 s " + StopTimes[3] + ", longer " + StopTimes[4] + "), " + DeadStops + " dead stop(s), " +
                       NoCause + " of them with nothing in front that counts (" + MenNotCounted + " with men or horses there, " + SteepGround +
                       " with steep ground)" + ", " + Gradual + " gradual; " + Crashes + " crash(es) (points " + ByPoint + ", obstacles " + ByObstacle +
                       ", men " + ByMen + (ByObstacle > 0 ? "; obstacles at up to 1 m " + ObstacleDistances[0] + ", 1.5 m " + ObstacleDistances[1] +
                                                           ", 2 m " + ObstacleDistances[2] + ", 2.5 m " + ObstacleDistances[3] : "") +
                       "), " + Thrown + " rider(s) thrown (" + ThrowsConfirmed + " seen on foot, " +
                       ThrowsFailed + " still mounted), horse damage " + Damage.ToString("0") + " in all (most " + MaxDamage.ToString("0") + "), " +
                       HorsesKilled + " horse(s) killed" + (TestCrashes > 0 ? "; " + TestCrashes + " test crash(es)" : "");
            }
        }
    }
}
