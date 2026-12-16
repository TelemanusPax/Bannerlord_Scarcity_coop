using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Armour;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Armour
{
    /// <summary>
    /// Writes curve-adjusted defence values into the loaded armour items (head, body, leg and arm values, each mapped
    /// through the same curve; horse harness only when armour.horse is on). The item's tier is frozen at its vanilla
    /// value so prices, loot and troop equipment choices do not shift; the AI's cached item effectiveness is
    /// recalculated. Vanilla values are remembered per item and written back when the feature is switched off or the
    /// game ends. Deterministic: same settings, same values on every machine.
    /// </summary>
    internal static class ArmourApplier
    {
        private sealed class Original
        {
            public int Head;
            public int Body;
            public int Leg;
            public int Arm;
            public float TierfOverride;
            public float VanillaTierf;

            // What this applier last wrote (or the originals after a revert); a mismatch means someone else
            // (a reload, another mod) changed the item, and its current values become the new originals.
            public int ExpectedHead;
            public int ExpectedBody;
            public int ExpectedLeg;
            public int ExpectedArm;
        }

        private static readonly Dictionary<ItemObject, Original> Originals = new Dictionary<ItemObject, Original>();

        private static bool _reflectionReady;
        private static bool _reflectionBroken;
        private static AccessTools.FieldRef<ArmorComponent, int> _head;
        private static AccessTools.FieldRef<ArmorComponent, int> _body;
        private static AccessTools.FieldRef<ArmorComponent, int> _leg;
        private static AccessTools.FieldRef<ArmorComponent, int> _arm;
        private static AccessTools.FieldRef<ItemObject, float> _tierfOverride;
        private static AccessTools.FieldRef<ItemObject, float> _effectiveness;
        private static Func<ItemObject, float> _calculateEffectiveness;

        private static Game _game;

        public static string Status { get; private set; } = "not applied yet";

        /// <summary>Goes up every time the applier rewrites the items (or forgets them), so callers can drop caches.</summary>
        public static int Generation { get; private set; }

        /// <summary>
        /// The vanilla head, body, leg and arm values of an armour item as this applier captured them, if it still
        /// manages the item (its current values are the ones the applier wrote); false otherwise, and then the item's
        /// current values are its vanilla ones as far as the mod knows.
        /// </summary>
        public static bool TryGetVanilla(ItemObject item, out int head, out int body, out int leg, out int arm)
        {
            head = body = leg = arm = 0;
            var armour = item?.ArmorComponent;
            if (armour == null || !Originals.TryGetValue(item, out var o)) return false;
            if (armour.HeadArmor != o.ExpectedHead || armour.BodyArmor != o.ExpectedBody || armour.LegArmor != o.ExpectedLeg ||
                armour.ArmArmor != o.ExpectedArm)
            {
                return false;
            }

            head = o.Head;
            body = o.Body;
            leg = o.Leg;
            arm = o.Arm;
            return true;
        }

        /// <summary>
        /// The share of a man's body armour that is the world's own: 1 without this mod's armour, 0.6 when a hauberk of 56
        /// counts as 93. The bites of TAOM's wargs and spiders ask for it (<see cref="TaomBitePatch"/>).
        /// </summary>
        public static float VanillaBodyShare(Equipment equipment)
        {
            if (equipment == null) return 1f;
            float now = 0f, extra = 0f;
            for (var slot = EquipmentIndex.ArmorItemBeginSlot; slot < EquipmentIndex.ArmorItemEndSlot; slot++)
            {
                var element = equipment[slot];
                var armour = element.Item?.ArmorComponent;
                if (armour == null) continue;
                now += element.GetModifiedBodyArmor();
                if (TryGetVanilla(element.Item, out _, out var body, out _, out _)) extra += armour.BodyArmor - body;
            }

            return now <= 0f || extra <= 0f ? 1f : Math.Max(0f, now - extra) / now;
        }

        public static void Attach(Game game)
        {
            _game = game;
            Refresh("game start");
        }

        /// <summary>
        /// Game end: write the vanilla values back into every item still carrying ours, so a later game that reuses
        /// the same item objects starts from vanilla. Effectiveness is left alone (recalculated on the next apply).
        /// </summary>
        public static void Detach(Game game)
        {
            try
            {
                if (!_reflectionReady) return;
                foreach (var pair in Originals)
                {
                    var item = pair.Key;
                    var o = pair.Value;
                    var armour = item?.ArmorComponent;
                    if (armour == null || armour.HeadArmor != o.ExpectedHead || armour.BodyArmor != o.ExpectedBody ||
                        armour.LegArmor != o.ExpectedLeg || armour.ArmArmor != o.ExpectedArm)
                    {
                        continue; // no longer ours
                    }

                    _head(armour) = o.Head;
                    _body(armour) = o.Body;
                    _leg(armour) = o.Leg;
                    _arm(armour) = o.Arm;
                    _tierfOverride(item) = o.TierfOverride;
                }
            }
            finally
            {
                Originals.Clear();
                Generation++;
                _game = null;
                Status = "not applied (no game)";
            }
        }

        /// <summary>Re-applies with the settings in force now. Safe to call at any time.</summary>
        public static void Refresh(string reason)
        {
            var game = _game;
            if (game == null || game != Game.Current || game.ObjectManager == null) return;
            if (!EnsureReflection()) return;

            var enabled = Settings.On(K.Armour);
            var strength = Settings.Double(K.ArmourStrength);
            var curve = new ArmourCurve(new[]
            {
                Settings.Double(K.ArmourAnchor14), Settings.Double(K.ArmourAnchor18), Settings.Double(K.ArmourAnchor25),
                Settings.Double(K.ArmourAnchor36), Settings.Double(K.ArmourAnchor57)
            });
            WriteAll(game, enabled, strength, curve, Settings.On(K.ArmourHorse), reason);
        }

        private static void WriteAll(Game game, bool enabled, double strength, ArmourCurve curve, bool horses, string reason)
        {
            var items = game.ObjectManager.GetObjectTypeList<ItemObject>();
            if (items == null) return;
            var armourItems = 0;
            var buffed = 0;
            var failures = 0;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var armour = item?.ArmorComponent;
                if (armour == null) continue;
                armourItems++;
                try
                {
                    var isHarness = item.ItemType == ItemObject.ItemTypeEnum.HorseHarness;
                    var buff = enabled && curve != null && (!isHarness || horses) && !IsHide(item);
                    if (WriteItem(item, armour, buff, strength, curve)) buffed++;
                }
                catch (Exception ex)
                {
                    if (failures++ == 0) Log.Error(ArmourFeature.FeatureId, ex, "item " + item.StringId);
                }
            }

            Generation++;
            Status = enabled
                ? buffed + " of " + armourItems + " armour items buffed (strength " + strength.ToString("0.##") + ")"
                : "off, " + armourItems + " armour items at vanilla values";
            Log.Info("Armour (" + reason + "): " + Status + (failures > 0 ? "; " + failures + " item(s) failed" : "") + ".");
        }

        /// <summary>A troll's skin, which TAOM writes as three pieces of armour of 95: no smith's work (DECISIONS ME11).</summary>
        private static bool IsHide(ItemObject item)
            => GameWorld.MiddleEarth && item.StringId != null && item.StringId.StartsWith("lotr_troll_", StringComparison.Ordinal);

        /// <summary>Returns true if the item now carries buffed values.</summary>
        private static bool WriteItem(ItemObject item, ArmorComponent armour, bool buff, double strength, ArmourCurve curve)
        {
            var o = OriginalOf(item, armour);
            int head = o.Head, body = o.Body, leg = o.Leg, arm = o.Arm;
            if (buff)
            {
                head = Map(curve, o.Head, strength);
                body = Map(curve, o.Body, strength);
                leg = Map(curve, o.Leg, strength);
                arm = Map(curve, o.Arm, strength);
            }

            var changed = head != o.Head || body != o.Body || leg != o.Leg || arm != o.Arm;
            _head(armour) = head;
            _body(armour) = body;
            _leg(armour) = leg;
            _arm(armour) = arm;
            o.ExpectedHead = head;
            o.ExpectedBody = body;
            o.ExpectedLeg = leg;
            o.ExpectedArm = arm;

            // Tier: keep the vanilla tier (Tierf = TierfOverride - 1 when the override is at least 1).
            if (changed && o.TierfOverride < 1f && o.VanillaTierf >= 0f) _tierfOverride(item) = o.VanillaTierf + 1f;
            else _tierfOverride(item) = o.TierfOverride;

            _effectiveness(item) = _calculateEffectiveness(item);
            return changed;
        }

        private static int Map(ArmourCurve curve, int vanilla, double strength)
        {
            return vanilla <= 0 ? vanilla : curve.ApplyRounded(vanilla, strength);
        }

        private static Original OriginalOf(ItemObject item, ArmorComponent armour)
        {
            int head = armour.HeadArmor, body = armour.BodyArmor, leg = armour.LegArmor, arm = armour.ArmArmor;
            if (Originals.TryGetValue(item, out var o) && o.ExpectedHead == head && o.ExpectedBody == body &&
                o.ExpectedLeg == leg && o.ExpectedArm == arm)
            {
                return o;
            }

            if (o != null)
            {
                // Values changed behind our back: restore the remembered tier override before re-capturing.
                _tierfOverride(item) = o.TierfOverride;
            }

            o = new Original
            {
                Head = head,
                Body = body,
                Leg = leg,
                Arm = arm,
                ExpectedHead = head,
                ExpectedBody = body,
                ExpectedLeg = leg,
                ExpectedArm = arm,
                TierfOverride = _tierfOverride(item)
            };
            o.VanillaTierf = item.Tierf; // computed from the vanilla values captured above
            Originals[item] = o;
            return o;
        }

        private static bool EnsureReflection()
        {
            if (_reflectionReady) return true;
            if (_reflectionBroken) return false;
            try
            {
                _head = AccessTools.FieldRefAccess<ArmorComponent, int>("<HeadArmor>k__BackingField");
                _body = AccessTools.FieldRefAccess<ArmorComponent, int>("<BodyArmor>k__BackingField");
                _leg = AccessTools.FieldRefAccess<ArmorComponent, int>("<LegArmor>k__BackingField");
                _arm = AccessTools.FieldRefAccess<ArmorComponent, int>("<ArmArmor>k__BackingField");
                _tierfOverride = AccessTools.FieldRefAccess<ItemObject, float>("<TierfOverride>k__BackingField");
                _effectiveness = AccessTools.FieldRefAccess<ItemObject, float>("<Effectiveness>k__BackingField");
                var method = AccessTools.Method(typeof(ItemObject), "CalculateEffectiveness");
                if (method == null) throw new MissingMethodException(nameof(ItemObject), "CalculateEffectiveness");
                _calculateEffectiveness = AccessTools.MethodDelegate<Func<ItemObject, float>>(method);
                _reflectionReady = true;
                return true;
            }
            catch (Exception ex)
            {
                _reflectionBroken = true;
                Status = "disabled: game API changed";
                Log.Error(ArmourFeature.FeatureId, ex, "reflection setup");
                return false;
            }
        }
    }
}
