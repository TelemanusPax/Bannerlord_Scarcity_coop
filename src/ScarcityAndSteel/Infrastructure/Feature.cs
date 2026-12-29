using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Base class for one feature. Concrete subclasses (non-abstract, public parameterless constructor) anywhere in
    /// the assembly are discovered automatically; there is no central list to edit.
    ///
    /// Hooks run inside try/catch: an exception is logged and reported once, and the other features carry on.
    /// Toggles are read at run time (<see cref="Enabled"/>), so switching a feature off takes effect immediately and
    /// identically on every machine; register models, behaviours and patches unconditionally and check the toggle
    /// inside them.
    /// </summary>
    public abstract class Feature
    {
        /// <summary>Stable id used in logs, e.g. "recruitment.rights".</summary>
        public abstract string Id { get; }

        /// <summary>The Bool setting that switches this feature on and off (a key from <c>K</c>), or null.</summary>
        public virtual string ToggleKey => null;

        /// <summary>Lower runs first. Matters only when two features decorate the same game model.</summary>
        public virtual int Order => 0;

        public bool Enabled => ToggleKey == null || Settings.On(ToggleKey);

        /// <summary>Module load. Attribute patches ([HarmonyPatch] classes) are already applied; do manual patches here.</summary>
        public virtual void OnLoad(Harmony harmony)
        {
        }

        /// <summary>Main menu is about to appear (once per launch). Add main-menu options here.</summary>
        public virtual void OnBeforeInitialModuleScreenSetAsRoot()
        {
        }

        /// <summary>Any game starts (campaign, custom battle, ...).</summary>
        public virtual void OnGameStart(Game game, IGameStarter starter)
        {
        }

        /// <summary>
        /// A campaign (sandbox or story mode, new or loaded) starts, on every machine. Add models and behaviours here.
        /// Models: subclass the abstract game model, delegate to BaseModel and adjust; behaviours: guard every
        /// state change with <see cref="NetworkRole.IsAuthority"/>.
        /// </summary>
        public virtual void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
        }

        public virtual void OnNewGameCreated(Game game)
        {
        }

        /// <summary>A campaign starts or loads, right after the game has read its own settlements and items: add the mod's objects here, the same on every machine.</summary>
        public virtual void OnRegisterObjects(bool isSavedCampaign)
        {
        }

        public virtual void OnGameLoaded(Game game)
        {
        }

        /// <summary>After the game (and its object manager) is fully initialised, for new and loaded games.</summary>
        public virtual void OnGameInitializationFinished(Game game)
        {
        }

        /// <summary>Every mission (battle, siege, scene) on every machine. Add MissionBehaviors here.</summary>
        public virtual void OnMissionBehaviorInitialize(Mission mission)
        {
        }

        public virtual void OnGameEnd(Game game)
        {
        }

        /// <summary>Every frame. Keep it trivial; prefer campaign events and mission behaviours.</summary>
        public virtual void OnApplicationTick(float dt)
        {
        }

        /// <summary>One-line status for the sns.status console command, or null.</summary>
        public virtual string Describe() => null;
    }
}
