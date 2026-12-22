using UnityEngine;

namespace SpaceMMO
{
    [CreateAssetMenu(menuName = "SpaceMMO/Defense")]
    public sealed class DefenseConfig : ScriptableObject
    {
        [Min(1)] public int shield = 40;
        [Min(1)] public int armor = 60;
        [Min(0)] public float rechargeDelay = 5f;
        [Min(0)] public float rechargePerSecond = 8f;
    }

    internal sealed class Defense
    {
        private readonly DefenseConfig config;
        private float delay;
        private float accumulated;
        public int MaxShield => config.shield + bonusShield;
        private int bonusShield;

        public void SetShieldBonus(int bonus)
        {
            bonusShield = bonus;
            Shield = Mathf.Min(Shield, MaxShield);
        }

        public int Shield { get; private set; }
        public int Armor { get; private set; }

        public Defense(DefenseConfig config)
        {
            this.config = config;
            Restore();
        }

        public void Restore()
        {
            Shield = MaxShield;
            Armor = config.armor;
            delay = accumulated = 0f;
        }

        internal (int shield, int armor, float wait, float progress) Capture() =>
            (Shield, Armor, delay, accumulated);

        internal void Resume((int shield, int armor, float wait, float progress) state)
        {
            Shield = Mathf.Clamp(state.shield, 0, MaxShield);
            Armor = Mathf.Clamp(state.armor, 0, config.armor);
            delay = state.wait;
            accumulated = state.progress;
        }

        public int MissingArmor => config.armor - Armor;
        public void Repair() => Armor = config.armor;

        public void Hit(int damage)
        {
            if (damage <= 0 || Armor == 0)
                return;
            int absorbed = Mathf.Min(Shield, damage);
            Shield -= absorbed;
            Armor = Mathf.Max(0, Armor - (damage - absorbed));
            delay = config.rechargeDelay;
            accumulated = 0f;
        }

        public void Step(float dt)
        {
            if (Armor == 0 || Shield >= MaxShield)
                return;
            float wait = Mathf.Min(dt, delay);
            delay -= wait;
            accumulated += (dt - wait) * config.rechargePerSecond;
            int points = Mathf.FloorToInt(accumulated);
            Shield = Mathf.Min(MaxShield, Shield + points);
            accumulated -= points;
        }
    }
}
