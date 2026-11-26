using Core;

namespace Combat
{
    public sealed class WeaponReadyState : IState<WeaponController>
    {
        public string StateName => "Ready";
        public void Enter(WeaponController context) { }
        public void Tick(WeaponController context, float dt) { }
        public void Exit(WeaponController context) { }
    }

    public sealed class WeaponAdsState : IState<WeaponController>
    {
        public string StateName => "ADS";
        public void Enter(WeaponController context) { }
        public void Tick(WeaponController context, float dt) { }
        public void Exit(WeaponController context) { }
    }

    public sealed class WeaponFiringState : IState<WeaponController>
    {
        public string StateName => "Firing";
        public void Enter(WeaponController context) { }
        public void Tick(WeaponController context, float dt) { }
        public void Exit(WeaponController context) { }
    }

    public sealed class WeaponReloadingState : IState<WeaponController>
    {
        public string StateName => "Reloading";
        public void Enter(WeaponController context) { }
        public void Tick(WeaponController context, float dt) { }
        public void Exit(WeaponController context) { }
    }
}
