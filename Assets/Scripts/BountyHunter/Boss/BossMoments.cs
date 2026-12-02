using System;

namespace BountyHunter.Thieves
{
    // The moments of the boss's moves that can be heard (BossSfx plays them), raised by each move as
    // it happens. One per boss (BossController.Moments).
    public sealed class BossMoments
    {
        // It lighting a smoke bomb it has taken out to throw (not when vanishing from a touch).
        public event Action SmokeLit;
        // Its smoke bomb bursting where it stands (thrown, or vanishing from a touch).
        public event Action SmokeBurst;
        // It puffing up in its smoke somewhere (its entrance, or after its smoke bomb).
        public event Action Appeared;
        // The water gun raised, and the water shot up out of it (the warning circles show).
        public event Action GunRaised;
        public event Action WaterFired;
        // The water coming down on the circles.
        public event Action WaterStruck;

        public void RaiseSmokeLit() => SmokeLit?.Invoke();

        public void RaiseSmokeBurst() => SmokeBurst?.Invoke();

        public void RaiseAppeared() => Appeared?.Invoke();

        public void RaiseGunRaised() => GunRaised?.Invoke();

        public void RaiseWaterFired() => WaterFired?.Invoke();

        public void RaiseWaterStruck() => WaterStruck?.Invoke();
    }
}
