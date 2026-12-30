using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// A battle with the Ashen Host in it, or with somebody who carries a relic: the warlord's fight in three thirds, fire on
    /// blades, arrows and men, and what the relics do. Co-op: who strikes computes the damage (AshenDamageModel) and who
    /// controls a fighter burns him, so each blow and each flame counts once; what is only seen is drawn by every machine.
    /// </summary>
    internal sealed class AshenBattle : MissionLogic
    {
        private const float BarRange = 90f;
        private const float CaptainBarRange = 35f;
        private const int MostTorches = 48;
        private const int MostBurningMen = 24;
        private const int MostArrows = 60;
        private const float RingSeconds = 5f;

        private sealed class Champion
        {
            public Agent Agent;
            public AshenLord Lord;
            public int Third;
            public bool Spoke;

            /// <summary>Where another machine runs him: the share of his health it told last.</summary>
            public float Told = 1f;

            public float LastSent = 1f;
            public float SentAt = -10f;

            public float Share => MissionAgents.IsRemotePuppet(Agent) ? Told : Agent.Health / Math.Max(1f, Agent.HealthLimit);
        }

        /// <summary>A hero on this field with a relic.</summary>
        private sealed class Bearer
        {
            public Agent Agent;
            public string Relic;
            public bool Spent;
            public float Ready;
            public Agent Mount;
            public float MountSpeed;
        }

        private sealed class Brand
        {
            public Agent Agent;
            public List<ParticleSystem> Flames;
            public bool IsLit = true;
        }

        private sealed class Flame
        {
            public readonly List<ParticleSystem> Particles = new List<ParticleSystem>();
        }

        private readonly List<Champion> _champions = new List<Champion>();
        private readonly List<Bearer> _bearers = new List<Bearer>();
        private readonly Burning _burning = new Burning();
        private readonly Dictionary<int, Flame> _flames = new Dictionary<int, Flame>();
        private readonly Dictionary<int, float> _arrows = new Dictionary<int, float>();
        private readonly List<GameEntity> _pyres = new List<GameEntity>();
        private readonly MBList<Agent> _near = new MBList<Agent>();

        /// <summary>Who heard a friend's horn, and until when.</summary>
        private readonly Dictionary<int, float> _heart = new Dictionary<int, float>();

        /// <summary>The last horn of each bearer another machine told of.</summary>
        private readonly Dictionary<string, string> _horns = new Dictionary<string, string>(StringComparer.Ordinal);

        private AshenState _state;
        private string _warlordId;
        private bool _host;
        private bool _relics;
        private bool _lit;
        private bool _dressed;
        private bool _striking;
        private int _torches;
        private readonly Dictionary<Agent, GameEntity> _glows = new Dictionary<Agent, GameEntity>();
        private readonly List<Agent> _unlit = new List<Agent>();

        /// <summary>The flames on weapons, by the agent number of who holds them.</summary>
        private readonly Dictionary<int, Brand> _brands = new Dictionary<int, Brand>();

        /// <summary>The Host's soldiers with burning weapons, by agent number.</summary>
        private readonly HashSet<int> _torchBearers = new HashSet<int>();
        private readonly List<KeyValuePair<GameEntity, float>> _ring = new List<KeyValuePair<GameEntity, float>>();
        private int _arrowsSeen;
        private int _fire;
        private int _torchPercent;
        private int _arrowPercent;
        private bool _burns;
        private double _bossHealth;
        private double _bossDamage;
        private float _second;
        private float _askedAt = -10f;
        private InputKey _hornKey = InputKey.Invalid;
        private int _errors;
        private PassiveLayer _bar;
        private AshenBarVM _barView;
        private PassiveLayer _card;

        internal static AshenBattle Current { get; private set; }

        /// <summary>For the automated test and the log.</summary>
        internal readonly Dictionary<string, int> Seen = new Dictionary<string, int>(StringComparer.Ordinal);

        internal Agent WarlordAgent => _champions.FirstOrDefault(each => each.Lord.IsWarlord)?.Agent;

        internal bool IsHostHere => _host;

        internal Agent Foremost => _champions.Where(each => each.Agent.IsActive()).OrderBy(each => each.Lord.Rank).FirstOrDefault()?.Agent;

        internal bool Carries(Agent agent, string relic) => Bears(agent, relic);

        // Not OnBehaviorInitialize: a logic added in OnMissionBehaviorInitialize never gets it.
        public override void EarlyStart()
        {
            base.EarlyStart();
            Guard("the battle's start", () =>
            {
                _state = AshenClient.Now;
                if (_state == null) return;
                var battle = MobileParty.MainParty?.MapEvent;
                _host = battle != null && (Has(battle.AttackerSide) || Has(battle.DefenderSide));
                // Only where a party fights: not in the arena, a tavern or a tournament.
                _relics = battle != null && Settings.On(K.AshenRelics) && _state.Relics.Count > 0;
                if (!_host && !_relics) return;
                Current = this;
                _warlordId = _state.Warlord?.Id;
                _fire = SettingsService.LocalDefaults.GetInt(K.UiAshenFire);
                _torchPercent = Settings.Int(K.AshenTorches);
                _arrowPercent = Settings.Int(K.AshenArrows);
                _burns = Settings.On(K.AshenBurning);
                _bossHealth = Settings.Double(K.AshenBossHealth);
                _bossDamage = Settings.Double(K.AshenBossDamage);
                var keys = new[] { InputKey.Invalid, InputKey.H, InputKey.I, InputKey.J, InputKey.K, InputKey.N, InputKey.U };
                _hornKey = keys[Math.Max(0, Math.Min(keys.Length - 1, SettingsService.LocalDefaults.GetInt(K.UiHornKey)))];
            });
        }

        private static bool Has(TaleWorlds.CampaignSystem.MapEvents.MapEventSide side) => side != null && side.Parties.Any(each => AshenRealm.IsHost(each?.Party?.MapFaction));

        /// <summary>For the test's pictures.</summary>
        internal bool IsTorchBearer(Agent agent) => _torchBearers.Contains(agent.Index);

        internal bool IsBurning(Agent agent) => _flames.ContainsKey(agent.Index);

        private static Hero HeroOf(Agent agent) => (agent?.Character as CharacterObject)?.HeroObject;

        /// <summary>Whether this fighter came with the Host.</summary>
        private static bool IsHosts(Agent agent)
        {
            var party = agent?.Origin?.BattleCombatant as PartyBase;
            return party != null && AshenRealm.IsHost(party.MapFaction);
        }

        // ----------------------------------------------------------------------------------------------- who is who

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (Current != this || agent == null || !agent.IsHuman) return;
            Guard("a fighter", () =>
            {
                var hero = HeroOf(agent);
                if (hero != null)
                {
                    var lord = _host && _state.IsAshore ? _state.LordOf(hero.StringId) : null;
                    if (lord != null && (lord.IsWarlord || lord.IsCaptain) && !lord.Fallen && _champions.All(each => each.Agent != agent))
                    {
                        _champions.Add(new Champion { Agent = agent, Lord = lord });
                        Note(lord.IsWarlord ? "warlord" : "captain");
                    }

                    if (_relics)
                        foreach (var relic in _state.Relics)
                            if (relic.BearerId == hero.StringId) Bear(agent, relic.Id);
                    // The Host's own carry theirs until they are beaten.
                    if (lord != null && !lord.Fallen && _relics | Settings.On(K.AshenRelics))
                    {
                        var own = lord.IsWarlord ? AshenLore.WarlordOf(_state.Coming).RelicId : lord.IsCaptain ? RelicOf(lord.Rank) : null;
                        if (own != null && own != Relics.Heart && _state.RelicOf(own) == null) Bear(agent, own);
                    }

                    return;
                }

                if (!_host || agent.HasMount || agent.Character == null || agent.Character.IsRanged || !IsHosts(agent) || !AshenFight.IsTorch(Looks(agent), _torchPercent)) return;
                _torchBearers.Add(agent.Index);
                if (_torches >= (_fire == 1 ? MostTorches / 3 : MostTorches)) return;
                _torches++;
                _unlit.Add(agent);
                Note("burning weapons");
            });
        }

        private string RelicOf(int rank)
        {
            var relics = Relics.OfCaptains(_state.Coming, AshenRealm.Captains);
            return rank <= relics.Length ? relics[rank - 1] : null;
        }

        private void Bear(Agent agent, string relic)
        {
            if (_bearers.Any(each => each.Agent == agent && each.Relic == relic)) return;
            _bearers.Add(new Bearer { Agent = agent, Relic = relic });
            Note("relic " + relic);
        }

        private bool Bears(Agent agent, string relic)
        {
            for (var i = 0; i < _bearers.Count; i++)
                if (_bearers[i].Agent == agent && _bearers[i].Relic == relic) return true;
            return false;
        }

        /// <summary>
        /// The same number for the same fighter on every machine: Coop sends looks and gear along, agent numbers differ. The
        /// game gives 160 soldiers some 30 faces, so the gear counts too.
        /// </summary>
        private static int Looks(Agent agent)
        {
            var looks = agent.BodyPropertiesValue.StaticProperties;
            unchecked
            {
                // Soldiers of one kind differ in a few bits only, so all of them count.
                var mixed = 14695981039346656037UL;
                foreach (var part in new[] { looks.KeyPart1, looks.KeyPart2, looks.KeyPart3, looks.KeyPart4, looks.KeyPart5, looks.KeyPart6, looks.KeyPart7, looks.KeyPart8 })
                {
                    mixed = (mixed ^ part) * 1099511628211UL;
                    mixed ^= mixed >> 29;
                }

                for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.ArmorItemEndSlot; slot++)
                {
                    var item = agent.SpawnEquipment?[slot].Item?.StringId ?? "-";
                    foreach (var letter in item) mixed = (mixed ^ letter) * 1099511628211UL;
                }

                return (int)(mixed ^ mixed >> 32);
            }
        }

        private Champion ChampionOf(Agent agent)
        {
            for (var i = 0; i < _champions.Count; i++)
                if (_champions[i].Agent == agent) return _champions[i];
            return null;
        }

        // --------------------------------------------------------------------------------------------------- damage

        /// <summary>For <see cref="AshenDamageModel"/>.</summary>
        internal float Weigh(Agent attacker, Agent victim, bool missile, float damage)
        {
            try
            {
                if (victim != null && victim.IsHuman)
                {
                    var struck = ChampionOf(victim);
                    if (struck != null) damage = AshenFight.Taken(damage, struck.Lord.IsWarlord ? _bossHealth : AshenFight.CaptainsHealth(_bossHealth));
                    if (missile && _bearers.Count > 0 && Bears(victim, Relics.Mantle)) damage *= (float)Relics.MantleMissiles;
                }

                if (attacker == null || attacker == victim) return damage;
                var striking = ChampionOf(attacker);
                if (striking != null) damage = AshenFight.Dealt(damage, striking.Lord.IsWarlord ? _bossDamage : AshenFight.CaptainsDamage(_bossDamage), striking.Lord.IsWarlord ? striking.Third : 0);
                if (!missile && _bearers.Count > 0 && Bears(attacker, Relics.Cinderbrand)) damage *= 1f + (float)Relics.BrandDamage;
                if (_heart.Count > 0 && _heart.TryGetValue(attacker.Index, out var until) && Mission.CurrentTime < until) damage *= 1f + (float)Relics.HornDamage;
                return damage;
            }
            catch (Exception ex)
            {
                Report(ex, "weighing a blow");
                return damage;
            }
        }

        internal bool IsUnshaken(Agent agent)
        {
            var champion = agent == null ? null : ChampionOf(agent);
            return champion != null && champion.Lord.IsWarlord;
        }

        public override void OnAgentHit(Agent victim, Agent attacker, in MissionWeapon weapon, in Blow blow, in AttackCollisionData collision)
        {
            if (Current != this || victim == null || !victim.IsHuman) return;
            // The game asks here first and lets a fighter below one point of health die after: the moment for the Heart, whatever struck.
            Guard("the Heart", () => TryHeart(victim));
            if (_striking || attacker == null || attacker == victim) return;
            var damage = blow.InflictedDamage;
            // A blow Coop brings from another machine has lost its own mark as a missile.
            var missile = blow.IsMissile || collision.IsMissile;
            var index = missile ? collision.AffectorWeaponSlotOrMissileIndex : -1;
            Guard("a blow", () =>
            {
                if (!_burns || damage <= 0 || !victim.IsActive() || MissionAgents.IsRemotePuppet(victim) || victim.Team == null || attacker.Team == null || !victim.Team.IsEnemyOf(attacker.Team)) return;
                if (ChampionOf(victim) != null) return; // they came out of the fire
                bool burns;
                if (missile) burns = _host && IsHosts(attacker) && (_arrows.ContainsKey(index) || attacker.IsMainAgent == false && MissionAgents.IsRemotePuppet(attacker) && AshenFight.Burns(++_arrowsSeen, _arrowPercent));
                else burns = Bears(attacker, Relics.Cinderbrand) || ChampionOf(attacker)?.Lord.IsWarlord == true || _torchBearers.Contains(attacker.Index);
                if (burns) Ignite(victim, attacker);
            });
        }

        private void Ignite(Agent victim, Agent by)
        {
            if (!_burning.Light(victim.Index, by.Index, Relics.BurnSeconds)) return;
            Note("set alight");
            if (_fire == 0 || _flames.Count >= (_fire == 1 ? MostBurningMen / 3 : MostBurningMen)) return;
            var skeleton = victim.AgentVisuals?.GetSkeleton();
            if (skeleton == null) return;
            var flame = new Flame();
            foreach (var bone in new[] { victim.Monster.SpineUpperBoneIndex, victim.Monster.RightUpperArmBoneIndex, victim.Monster.LeftUpperArmBoneIndex })
            {
                if (bone < 0) continue;
                var frame = MatrixFrame.Identity;
                frame.Scale(new Vec3(1.8f, 1.8f, 1.8f)); // else the fire stays inside the body
                flame.Particles.Add(ParticleSystem.CreateParticleSystemAttachedToBone("psys_game_burning_agent", skeleton, bone, ref frame));
            }

            _flames[victim.Index] = flame;
        }

        private void BurnTick(float dt)
        {
            _burning.Tick(dt, (who, by) =>
            {
                var victim = Mission.FindAgentWithIndex(who);
                if (victim == null || !victim.IsActive()) return;
                Scorch(victim, Relics.BurnDamage, Mission.FindAgentWithIndex(by), false);
            }, Quench);
        }

        private void Quench(int who)
        {
            if (!_flames.TryGetValue(who, out var flame)) return;
            _flames.Remove(who);
            foreach (var each in flame.Particles) each?.SetEnable(false);
        }

        /// <summary>Damage by fire to a fighter this machine controls, credited to whoever lit it.</summary>
        internal void Scorch(Agent victim, int damage, Agent by, bool knocks)
        {
            if (damage <= 0 || !victim.IsActive() || MissionAgents.IsRemotePuppet(victim)) return;
            var blow = new Blow(by != null ? by.Index : victim.Index)
            {
                DamageType = DamageTypes.Blunt,
                BlowFlag = knocks ? BlowFlags.KnockDown | BlowFlags.NoSound : BlowFlags.NoSound | BlowFlags.ShrugOff,
                AttackType = AgentAttackType.Collision,
                StrikeType = StrikeType.Invalid,
                VictimBodyPart = BoneBodyPartType.Chest,
                BoneIndex = 0,
                GlobalPosition = victim.Position + new Vec3(0f, 0f, 1f),
                InflictedDamage = damage,
                BaseMagnitude = damage,
                DamageCalculated = true,
            };
            blow.Direction = by != null && by != victim ? (victim.Position - by.Position).NormalizedCopy() : victim.LookDirection * -1f;
            blow.SwingDirection = blow.Direction;
            blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
            var collision = default(AttackCollisionData);
            _striking = true;
            try
            {
                victim.RegisterBlow(blow, in collision);
            }
            finally
            {
                _striking = false;
            }

            Note("fire damage", damage);
        }

        /// <summary>The Heart of the Pyre: a blow that would have felled its bearer.</summary>
        private void TryHeart(Agent agent)
        {
            if (_bearers.Count == 0 || agent.Health >= 1f) return;
            var bearer = _bearers.Find(each => each.Agent == agent && each.Relic == Relics.Heart && !each.Spent);
            if (bearer == null || MissionAgents.IsRemotePuppet(agent)) return;
            bearer.Spent = true;
            agent.Health = Math.Max(agent.Health, agent.HealthLimit * (float)Relics.HeartHealth);
            Note("the Heart");
            Nova(agent, 1f);
            if (agent.IsMainAgent) Say("The Heart of the Pyre flares, and you are still standing.");
        }

        // ----------------------------------------------------------------------------------------------------- fire

        /// <summary>Sets a fighter's weapons alight: flames along the blade, and a light for the few who matter.</summary>
        private void Kindle(Agent agent, bool light)
        {
            if (_fire == 0 || !agent.IsActive() || _brands.ContainsKey(agent.Index)) return;
            var skeleton = agent.AgentVisuals?.GetSkeleton();
            if (skeleton == null) return;
            // Tied to the hand that holds it: a weapon's own model is made anew whenever it is drawn, and an effect on it is lost.
            var longest = 0f;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                var weapon = agent.Equipment[slot].CurrentUsageItem;
                if (weapon != null && weapon.IsMeleeWeapon) longest = Math.Max(longest, weapon.WeaponLength * 0.01f);
            }

            if (longest <= 0) return;
            var reach = Math.Max(0.45f, Math.Min(1.1f, longest * 0.65f));
            var bone = agent.Monster.MainHandItemBoneIndex;
            var flames = new List<ParticleSystem>();
            foreach (var part in light ? new[] { 0.5f, 0.8f, 1.1f } : new[] { 1f })
            {
                var frame = MatrixFrame.Identity;
                if (light) frame.Scale(new Vec3(1.5f, 1.5f, 1.5f));
                frame.origin = new Vec3(0f, 0f, reach * part);
                flames.Add(ParticleSystem.CreateParticleSystemAttachedToBone("psys_game_burning_agent", skeleton, bone, ref frame));
            }

            _brands[agent.Index] = new Brand { Agent = agent, Flames = flames };
            if (!light || _fire < 2) return;
            // A light of its own that goes along: one tied to the skeleton crashes the game as the battle closes.
            var glow = GameEntity.CreateEmpty(Mission.Scene, false, false, false);
            glow.AddLight(EmberLight(7f, 70f));
            _glows[agent] = glow;
        }

        /// <summary>No fire on an empty hand or a bow.</summary>
        private void Sheathe()
        {
            foreach (var brand in _brands.Values)
            {
                if (!brand.Agent.IsActive()) continue;
                var weapon = brand.Agent.WieldedWeapon;
                var lit = !weapon.IsEmpty && weapon.CurrentUsageItem?.IsMeleeWeapon == true;
                if (lit == brand.IsLit) continue;
                brand.IsLit = lit;
                foreach (var flame in brand.Flames) flame?.SetEnable(lit);
                foreach (var each in _glows)
                    if (each.Key == brand.Agent) each.Value.SetVisibilityExcludeParents(lit);
            }
        }

        private void Glow()
        {
            foreach (var each in _glows)
            {
                var frame = MatrixFrame.Identity;
                frame.origin = each.Key.Position + new Vec3(0f, 0f, each.Key.HasMount ? 2.6f : 1.7f) + each.Key.LookDirection * 0.5f;
                each.Value.SetGlobalFrame(in frame);
            }
        }

        private void Drop(int who)
        {
            if (!_brands.TryGetValue(who, out var brand)) return;
            _brands.Remove(who);
            foreach (var flame in brand.Flames) flame?.SetEnable(false);
            foreach (var each in _glows.Where(one => one.Key.Index == who).ToList())
            {
                each.Value.Remove(0);
                _glows.Remove(each.Key);
            }
        }

        private static Light EmberLight(float radius, float intensity)
        {
            var light = Light.CreatePointLight(radius);
            light.Intensity = intensity;
            light.LightColor = new Vec3(1f, 0.45f, 0.12f);
            light.SetLightFlicker(3f, 0.2f);
            light.ShadowEnabled = false;
            return light;
        }

        /// <summary>The ring of fire around the warlord as he turns, or around the bearer of the Heart.</summary>
        private void Nova(Agent centre, float share)
        {
            if (_fire > 0)
            {
                // A ring of plain flames for some seconds: the game's explosions bring smoke that hides the whole fight.
                var ring = _fire == 1 ? 9 : 20;
                for (var i = 0; i < ring; i++)
                {
                    var angle = i * 2f * (float)Math.PI / ring;
                    var at = centre.Position + new Vec3((float)Math.Cos(angle) * 3.4f, (float)Math.Sin(angle) * 3.4f, 0f);
                    var frame = MatrixFrame.Identity;
                    frame.origin = new Vec3(at.x, at.y, Math.Max(at.z - 0.5f, Mission.Scene.GetTerrainHeight(at.AsVec2)));
                    frame.Scale(new Vec3(2.4f, 2.4f, 2.4f));
                    var flame = GameEntity.CreateEmpty(Mission.Scene, false, false, false);
                    flame.SetGlobalFrame(in frame);
                    var none = MatrixFrame.Identity;
                    ParticleSystem.CreateParticleSystemAttachedToEntity("psys_campfire", flame, ref none);
                    if (_fire > 1 && i % 8 == 0) flame.AddLight(EmberLight(9f, 90f));
                    _ring.Add(new KeyValuePair<GameEntity, float>(flame, Mission.CurrentTime + RingSeconds));
                }

                var middle = MatrixFrame.Identity;
                middle.origin = centre.Position + new Vec3(0f, 0f, 0.2f);
                Mission.AddParticleSystemBurstByName("psys_burning_projectile_default_coll_small", middle, false);
            }

            MissionSound("event:/mission/siege/mangonel/fire", centre.Position);
            if (share <= 0) return;
            _near.Clear();
            Mission.GetNearbyAgents(centre.Position.AsVec2, AshenFight.NovaRadius, _near);
            foreach (var agent in _near.ToList())
            {
                if (agent == centre || !agent.IsActive() || agent.IsMount || agent.Team == null || centre.Team == null || !agent.Team.IsEnemyOf(centre.Team) || ChampionOf(agent) != null) continue;
                if (Math.Abs(agent.Position.z - centre.Position.z) > 3f) continue;
                Scorch(agent, (int)(AshenFight.Nova(agent.Position.Distance(centre.Position)) * share), centre, true);
                if (_burns && agent.IsActive() && !MissionAgents.IsRemotePuppet(agent)) Ignite(agent, centre);
            }

            Note("rings of fire");
        }

        private static void MissionSound(string name, Vec3 at)
        {
            try
            {
                Mission.Current.MakeSound(SoundEvent.GetEventIdFromString(name), at, false, true, -1, -1);
            }
            catch (Exception ex)
            {
                Log.Debug("[" + AshenFeature.FeatureId + "] sound " + name + ": " + ex.Message);
            }
        }

        /// <summary>Fires and smoke around the Host's first line, and a red haze over the field.</summary>
        private void Dress()
        {
            _dressed = true;
            if (!_host || _fire == 0) return;
            var scene = Mission.Scene;
            var hosts = Mission.Agents.Where(each => each.IsHuman && IsHosts(each)).Select(each => each.Position).ToList();
            if (scene == null || hosts.Count == 0) return;
            var ambient = new Vec3(0.30f, 0.15f, 0.08f);
            var fog = new Vec3(0.62f, 0.30f, 0.14f);
            scene.SetFog(Math.Max(scene.GetFog(), 1.6f), ref fog, 0.35f);
            scene.SetFogAmbientColor(ref ambient);
            if (Mission.IsSiegeBattle || Mission.IsSallyOutBattle || Mission.IsNavalBattle) return;
            var middle = new Vec3(hosts.Average(each => each.x), hosts.Average(each => each.y), hosts.Average(each => each.z));
            var wide = Math.Max(25f, Math.Min(90f, hosts.Max(each => each.Distance(middle)) + 8f));
            var count = _fire == 1 ? 5 : 14;
            for (var i = 0; i < count; i++)
            {
                // Evenly around, at different distances; the same places on every machine as far as the lines are the same.
                var angle = i * 2.39996f;
                var far = wide * (0.55f + 0.45f * ((i * 37 % 100) / 100f));
                var at = new Vec2(middle.x + (float)Math.Cos(angle) * far, middle.y + (float)Math.Sin(angle) * far);
                if (!Mission.IsPositionInsideBoundaries(at)) continue;
                var frame = MatrixFrame.Identity;
                frame.origin = new Vec3(at.x, at.y, scene.GetTerrainHeight(at));
                var pyre = GameEntity.CreateEmpty(scene, false, false, false);
                pyre.SetGlobalFrame(in frame);
                var none = MatrixFrame.Identity;
                ParticleSystem.CreateParticleSystemAttachedToEntity(i % 3 == 0 ? "psys_battleground_env_fire" : "psys_campfire", pyre, ref none);
                if (i % 3 == 0) ParticleSystem.CreateParticleSystemAttachedToEntity("psys_fire_smoke_env_point", pyre, ref none);
                if (_fire > 1 && i % 3 == 0)
                {
                    var light = EmberLight(14f, 120f);
                    pyre.AddLight(light);
                }

                _pyres.Add(pyre);
            }

            Note("pyres", _pyres.Count);
        }

        public override void OnAgentShootMissile(Agent shooter, EquipmentIndex slot, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            if (Current != this || !_host || _arrowPercent <= 0 || shooter == null || HeroOf(shooter) != null || !IsHosts(shooter)) return;
            if (!AshenFight.Burns(++_arrowsSeen, _arrowPercent)) return;
            _due.Add(shooter.Index);
        }

        private readonly List<int> _due = new List<int>();

        /// <summary>The arrows just loosed: the game has made them by now.</summary>
        private void LightArrows()
        {
            if (_due.Count == 0) return;
            var missiles = Mission.MissilesList;
            foreach (var who in _due)
            {
                Mission.Missile newest = null;
                foreach (var missile in missiles)
                    if (missile?.ShooterAgent != null && missile.ShooterAgent.Index == who && !_arrows.ContainsKey(missile.Index) && (newest == null || missile.Index > newest.Index)) newest = missile;
                if (newest == null) continue;
                _arrows[newest.Index] = Mission.CurrentTime;
                Note("burning arrows");
                if (_fire == 0 || _arrows.Count > (_fire == 1 ? MostArrows / 3 : MostArrows) || newest.Entity == null) continue;
                var frame = MatrixFrame.Identity;
                ParticleSystem.CreateParticleSystemAttachedToEntity("psys_game_missile_flame", newest.Entity, ref frame);
            }

            _due.Clear();
        }

        public override void OnMissileRemoved(int missileIndex)
        {
            // Kept a moment longer: the blow it struck is told after it is gone.
            if (_arrows.ContainsKey(missileIndex)) _arrows[missileIndex] = Mission.CurrentTime - 28f;
        }

        // ------------------------------------------------------------------------------------------------ the clock

        public override void OnMissionTick(float dt)
        {
            if (Current != this) return;
            Guard("the battle", () =>
            {
                Bar();
                if (_card != null)
                {
                    _card.Tick();
                    if (_card.IsOver) _card = null;
                }

                if (!_lit && (Mission.IsDeploymentFinished || Mission.IsNavalBattle && Mission.CurrentTime > 15f))
                {
                    _lit = true;
                    Open();
                }

                LightArrows();
                BurnTick(dt);
                Glow();
                Turns();
                Horn();
                _second -= dt;
                if (_second > 0) return;
                _second = 1f;
                Second();
            });
        }

        private void Open()
        {
            if (!_dressed) Dress();
            // Somebody who comes wounded has turned already. Coop sets the health a moment after the fighter is made.
            foreach (var champion in _champions) champion.Third = AshenFight.Third(champion.Share);
            foreach (var champion in _champions) if (champion.Agent.IsActive()) Kindle(champion.Agent, champion.Lord.IsWarlord);
            foreach (var bearer in _bearers)
            {
                if (bearer.Relic == Relics.Cinderbrand && ChampionOf(bearer.Agent) == null) Kindle(bearer.Agent, true);
                if (bearer.Relic == Relics.Standard)
                    foreach (var agent in PartyOf(bearer.Agent)) AgentComponentExtensions.ChangeMorale(agent, Relics.StandardMorale);
            }

            if (_host)
            {
                var foot = Mission.Agents.Where(each => each.IsHuman && !each.HasMount && HeroOf(each) == null && each.Character?.IsRanged == false && IsHosts(each)).ToList();
                Log.Info("[" + AshenFeature.FeatureId + "] its men on foot: " + foot.Count + ", different looks " + foot.Select(Looks).Distinct().Count() + ", with burning weapons " + _torchBearers.Count + ".");
            }

            if (_host) Log.Info("[" + AshenFeature.FeatureId + "] battle with the Host: " + string.Join(", ", Seen.Select(each => each.Key + " " + each.Value)) + ".");
        }

        private IEnumerable<Agent> PartyOf(Agent bearer)
        {
            var party = bearer.Origin?.BattleCombatant;
            return party == null ? Enumerable.Empty<Agent>() : Mission.Agents.Where(each => each.IsHuman && each.IsActive() && each != bearer && !each.IsMainAgent && each.IsAIControlled && each.Origin?.BattleCombatant == party).ToList();
        }

        private void Second()
        {
            var now = Mission.CurrentTime;
            foreach (var spent in _ring.Where(each => each.Value < now)) spent.Key.Remove(0);
            _ring.RemoveAll(each => each.Value < now);
            Share(now);
            if (_arrows.Count > 0)
                foreach (var old in _arrows.Where(each => now - each.Value > 30f).Select(each => each.Key).ToList()) _arrows.Remove(old);
            if (_lit)
            {
                foreach (var agent in _unlit) Kindle(agent, false);
                _unlit.Clear();
                Sheathe();
            }

            foreach (var who in _flames.Keys.Where(each => !_burning.Has(each)).ToList()) Quench(who);

            foreach (var champion in _champions)
            {
                // The game keeps a general behind his lines. This one walks in the first.
                if (!champion.Lord.IsWarlord || !_lit || !MissionAgents.IsLocalAi(champion.Agent)) continue;
                var line = champion.Agent.Team?.GetFormation(FormationClass.Infantry);
                if (line != null && line.CountOfUnits > 5 && champion.Agent.Formation != line) champion.Agent.Formation = line;
            }

            foreach (var bearer in _bearers)
            {
                if (!bearer.Agent.IsActive()) continue;
                if (bearer.Relic == Relics.Spurs) Spur(bearer);
                if (bearer.Relic == Relics.Standard && _lit)
                    foreach (var agent in PartyOf(bearer.Agent))
                        if (AgentComponentExtensions.GetMorale(agent) < 35f) AgentComponentExtensions.SetMorale(agent, 35f);
                if (bearer.Relic == Relics.Horn && !bearer.Agent.IsMainAgent && _lit && now >= bearer.Ready && MissionAgents.IsLocalAi(bearer.Agent) &&
                    Mission.GetNearbyEnemyAgentCount(bearer.Agent.Team, bearer.Agent.Position.AsVec2, 25f) >= 5) Sound(bearer);
            }
        }

        /// <summary>The game works a horse's speed out again now and then; the spurs come on top each time.</summary>
        private static void Spur(Bearer bearer)
        {
            var mount = bearer.Agent.MountAgent;
            if (mount == null || !mount.IsActive()) return;
            var speed = mount.GetAgentDrivenPropertyValue(DrivenProperty.MountSpeed);
            if (bearer.Mount == mount && Math.Abs(speed - bearer.MountSpeed) < 0.001f) return;
            bearer.Mount = mount;
            bearer.MountSpeed = speed * (1f + (float)Relics.SpursSpeed);
            mount.SetAgentDrivenPropertyValueFromConsole(DrivenProperty.MountSpeed, bearer.MountSpeed);
            mount.UpdateCustomDrivenProperties();
            bearer.MountSpeed = mount.GetAgentDrivenPropertyValue(DrivenProperty.MountSpeed);
        }

        // -------------------------------------------------------------------------------------------- the warlord

        /// <summary>Two players on one field: who runs a champion tells his health, the rest ask for it; the same for horns.</summary>
        private void Share(float now)
        {
            if (!NetworkRole.IsCoopClient || !_lit || !SnsNet.Available) return;
            var battle = MobileParty.MainParty?.MapEvent;
            if (battle == null || Players(battle.AttackerSide) + Players(battle.DefenderSide) < 2) return;
            var asks = false;
            foreach (var champion in _champions)
            {
                if (!champion.Agent.IsActive()) continue;
                if (MissionAgents.IsRemotePuppet(champion.Agent))
                {
                    asks = true;
                    continue;
                }

                var share = champion.Share;
                if (Math.Abs(share - champion.LastSent) < 0.015f || now - champion.SentAt < 2f && AshenFight.Third(share) == AshenFight.Third(champion.LastSent)) continue;
                champion.LastSent = share;
                champion.SentAt = now;
                AshenFightNet.TellHealth(champion.Lord.Id, share);
            }

            foreach (var bearer in _bearers) asks |= bearer.Relic == Relics.Horn && MissionAgents.IsRemotePuppet(bearer.Agent) && bearer.Agent.IsActive();
            if (!asks) return;
            foreach (var each in AshenFightNet.Read())
            {
                if (each.Key.StartsWith(AshenFightNet.HornMark, StringComparison.Ordinal))
                {
                    var hero = each.Key.Substring(AshenFightNet.HornMark.Length);
                    if (_horns.TryGetValue(hero, out var last) && last == each.Value) continue;
                    _horns[hero] = each.Value;
                    var bearer = _bearers.Find(one => one.Relic == Relics.Horn && HeroOf(one.Agent)?.StringId == hero);
                    if (bearer != null && MissionAgents.IsRemotePuppet(bearer.Agent)) Sound(bearer, true);
                    continue;
                }

                var champion = _champions.Find(one => one.Lord.Id == each.Key);
                if (champion != null && float.TryParse(each.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var told)) champion.Told = Math.Max(0f, Math.Min(1f, told));
            }

            if (now - _askedAt < 2f) return;
            _askedAt = now;
            AshenFightNet.Ask();
        }

        private static int Players(TaleWorlds.CampaignSystem.MapEvents.MapEventSide side) => side == null ? 0 : side.Parties.Count(each => PlayerHeroes.IsPlayerParty(each?.Party?.MobileParty));

        private void Turns()
        {
            for (var i = 0; i < _champions.Count; i++)
            {
                var champion = _champions[i];
                if (!champion.Lord.IsWarlord || !champion.Agent.IsActive()) continue;
                if (!champion.Spoke && _lit && Mission.GetNearbyEnemyAgentCount(champion.Agent.Team, champion.Agent.Position.AsVec2, 45f) > 0)
                {
                    champion.Spoke = true;
                    Speak(champion.Lord, 0);
                }

                var third = AshenFight.Third(champion.Share);
                if (!_lit || third <= champion.Third) continue;
                champion.Third = third;
                Note("turn " + third);
                Speak(champion.Lord, third);
                Nova(champion.Agent, 1f);
                champion.Agent.MakeVoice(SkinVoiceManager.VoiceType.Yell, SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
                // His own take heart, the others lose some.
                foreach (var agent in Mission.Agents)
                {
                    if (!agent.IsHuman || !agent.IsActive() || !agent.IsAIControlled || agent.Team == null || agent.Position.DistanceSquared(champion.Agent.Position) > 3600f) continue;
                    AgentComponentExtensions.ChangeMorale(agent, agent.Team == champion.Agent.Team ? 20f : -8f);
                }
            }
        }

        private void Speak(AshenLord lord, int which)
        {
            var words = AshenLore.WarlordOf(_state.Coming).Words;
            if (which < words.Length) Say(lord.Name + ": \"" + words[which] + "\"");
            if (which == 0) FireworkSounds.Play("event:/ui/mission/horns/attack");
        }

        private static void Say(string text) => MBInformationManager.AddQuickInformation(AshenRealm.Text(text), 3500);

        public override void OnAgentRemoved(Agent victim, Agent killer, AgentState state, KillingBlow blow)
        {
            if (Current != this || victim == null) return;
            Guard("a fall", () =>
            {
                _burning.PutOut(victim.Index);
                Quench(victim.Index);
                Drop(victim.Index);
                var champion = ChampionOf(victim);
                if (champion == null || state != AgentState.Killed && state != AgentState.Unconscious) return;
                Note(champion.Lord.IsWarlord ? "warlord down" : "captain down");
                var by = HeroOf(killer);
                if (!champion.Lord.IsWarlord)
                {
                    Say(champion.Lord.Name + " is down" + (by == null ? "." : ": " + LegendTexts.Name(by) + "."));
                    return;
                }

                Speak(champion.Lord, 3);
                Nova(victim, 0f);
                foreach (var agent in Mission.Agents)
                    if (agent.IsHuman && agent.IsActive() && agent.IsAIControlled && agent.Team != null) AgentComponentExtensions.ChangeMorale(agent, agent.Team == victim.Team ? -30f : 30f);
                if (ScreenManager.TopScreen is MissionScreen screen)
                    _card = PassiveLayer.Show(screen, AshenCardVM.MovieName, new AshenCardVM(champion.Lord.Name + " has fallen", by == null ? "The torches of the Host are wavering." : LegendTexts.Name(by) + " struck the last blow. The torches of the Host are wavering.", "", ""), 8f);
                FireworkSounds.Play("event:/ui/mission/horns/retreat");
            });
        }

        // ------------------------------------------------------------------------------------------------ the horn

        private void Horn()
        {
            if (_hornKey == InputKey.Invalid || !_lit || Agent.Main == null || !Agent.Main.IsActive() || !Input.IsKeyPressed(_hornKey)) return;
            var bearer = _bearers.Find(each => each.Agent == Agent.Main && each.Relic == Relics.Horn);
            if (bearer == null) return;
            var wait = bearer.Ready - Mission.CurrentTime;
            if (wait > 0)
            {
                Say("The Horn of Ash needs breath: " + (int)Math.Ceiling(wait) + " seconds.");
                return;
            }

            Sound(bearer);
            Say("The Horn of Ash sounds, and your soldiers take heart.");
        }

        internal void Sound(Agent agent)
        {
            var bearer = _bearers.Find(each => each.Agent == agent && each.Relic == Relics.Horn);
            if (bearer != null) Sound(bearer);
        }

        private void Sound(Bearer bearer, bool told = false)
        {
            var now = Mission.CurrentTime;
            bearer.Ready = now + Relics.HornAgainSeconds;
            FireworkSounds.Play("event:/alerts/horns/reinforcements");
            var team = bearer.Agent.Team;
            if (team == null) return;
            if (!told && NetworkRole.IsCoopClient && SnsNet.Available) AshenFightNet.TellHorn(HeroOf(bearer.Agent)?.StringId ?? "");
            _near.Clear();
            Mission.GetNearbyAgents(bearer.Agent.Position.AsVec2, Relics.HornRadius, _near);
            foreach (var agent in _near)
            {
                if (!agent.IsHuman || !agent.IsActive() || agent.Team == null) continue;
                if (agent.Team == team || agent.Team.IsFriendOf(team))
                {
                    _heart[agent.Index] = now + Relics.HornSeconds;
                    if (agent.IsAIControlled) AgentComponentExtensions.ChangeMorale(agent, Relics.HornMorale);
                }
                else if (agent.IsAIControlled)
                {
                    AgentComponentExtensions.ChangeMorale(agent, -Relics.HornMorale * 0.7f);
                }
            }

            bearer.Agent.MakeVoice(SkinVoiceManager.VoiceType.Yell, SkinVoiceManager.CombatVoiceNetworkPredictionType.NoPrediction);
            Note("the horn");
        }

        // ------------------------------------------------------------------------------------------------- the bar

        private void Bar()
        {
            if (_champions.Count == 0 || !(ScreenManager.TopScreen is MissionScreen screen)) return;
            var eye = Agent.Main != null && Agent.Main.IsActive() && screen.CustomCamera == null ? Agent.Main.Position : screen.CombatCamera?.Position ?? Vec3.Zero;
            Champion shown = null;
            var best = float.MaxValue;
            foreach (var champion in _champions)
            {
                if (!champion.Agent.IsActive() || Legends.BattleCardLogic.IsShown) continue;
                var far = champion.Agent.Position.Distance(eye);
                if (far > (champion.Lord.IsWarlord ? BarRange : CaptainBarRange)) continue;
                if (champion.Lord.IsWarlord) far -= 1000f; // he comes first
                if (far >= best) continue;
                best = far;
                shown = champion;
            }

            if (_bar == null)
            {
                if (shown == null) return;
                _barView = new AshenBarVM();
                _bar = PassiveLayer.Show(screen, AshenBarVM.MovieName, _barView, 100000f);
                if (_bar == null)
                {
                    _champions.Clear();
                    return;
                }

                Note("health bar");
            }

            _bar.Tick();
            _barView.Show(shown?.Lord.Name, shown == null ? "" : shown.Lord.IsWarlord ? "Warlord of the Ashen Host" : "Captain of the Ashen Host", shown == null ? 0f : shown.Share, shown?.Lord.IsWarlord == true);
        }

        // --------------------------------------------------------------------------------------------------- the end

        protected override void OnEndMission()
        {
            base.OnEndMission();
            _flames.Clear();
            _brands.Clear();
            _glows.Clear();
            _ring.Clear();
            if (Current == this)
            {
                if (_host || Seen.Count > 0) Log.Info("[" + AshenFeature.FeatureId + "] battle over: " + string.Join(", ", Seen.Select(each => each.Key + " " + each.Value)) + ".");
                Current = null;
            }

            _bar?.Remove();
            _card?.Remove();
            _bar = _card = null;
        }

        private void Note(string what, int by = 1)
        {
            Seen.TryGetValue(what, out var before);
            Seen[what] = before + by;
        }

        private void Guard(string what, Action act)
        {
            try
            {
                act();
            }
            catch (Exception ex)
            {
                Report(ex, what);
            }
        }

        private void Report(Exception ex, string what)
        {
            if (_errors++ < 5) Log.Error(AshenFeature.FeatureId, ex, what);
        }
    }

    /// <summary>The health bar of the warlord or of the nearest captain.</summary>
    internal sealed class AshenBarVM : ViewModel
    {
        internal const string MovieName = "SnsAshenBar";
        internal const float Width = 760f;

        private string _name = "";
        private string _title = "";
        private float _fill;
        private bool _shown;
        private bool _warlord;

        internal void Show(string name, string title, float health, bool warlord)
        {
            IsShown = name != null;
            if (name == null) return;
            Name = name;
            Title = title;
            IsWarlord = warlord;
            FillWidth = Math.Max(0f, Math.Min(1f, health)) * Width;
        }

        [DataSourceProperty]
        public string Name
        {
            get => _name;
            set
            {
                if (value == _name) return;
                _name = value;
                OnPropertyChangedWithValue(value, nameof(Name));
            }
        }

        [DataSourceProperty]
        public string Title
        {
            get => _title;
            set
            {
                if (value == _title) return;
                _title = value;
                OnPropertyChangedWithValue(value, nameof(Title));
            }
        }

        [DataSourceProperty]
        public float FillWidth
        {
            get => _fill;
            set
            {
                if (value == _fill) return;
                _fill = value;
                OnPropertyChangedWithValue(value, nameof(FillWidth));
            }
        }

        [DataSourceProperty]
        public bool IsShown
        {
            get => _shown;
            set
            {
                if (value == _shown) return;
                _shown = value;
                OnPropertyChangedWithValue(value, nameof(IsShown));
            }
        }

        [DataSourceProperty]
        public bool IsWarlord
        {
            get => _warlord;
            set
            {
                if (value == _warlord) return;
                _warlord = value;
                OnPropertyChangedWithValue(value, nameof(IsWarlord));
            }
        }
    }
}
