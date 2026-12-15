using ScarcityAndSteel.Rts;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace MissionLibrary.Controller.MissionBehaviors
{
    [DefaultView]
    class AddMissionBehaviourView : MissionView
    {
        public override void OnCreated()
        {
            base.OnCreated();

            // Scarcity & Steel: nothing to add while no RTS part runs (both switched off, or the standalone RTS Camera is loaded).
            if (RtsHost.Hosted && !RtsHost.Started)
                return;
            Global.GetInstance<AMissionStartingManager>().OnCreated(this);
        }

        public override void OnPreMissionTick(float dt)
        {
            base.OnPreMissionTick(dt);

            if (!RtsHost.Hosted || RtsHost.Started)
                Global.GetInstance<AMissionStartingManager>().OnPreMissionTick(this, dt);

            var self = Mission.GetMissionBehavior<AddMissionBehaviourView>();
            if (self == this)
            {
                Mission.RemoveMissionBehavior(self);
            }
        }
    }
}
