using System;
namespace BeaverLibrary
{
    public static class StatEffects
    {
        public static float Percent(int points)
        {
            if (points < 0 || points > 3) throw new ArgumentOutOfRangeException(nameof(points));
            return points * points / 100f;
        }
        public static float CarryDelta(int points, int baseCapacity)
        {
            Percent(points);
            if (baseCapacity <= 0) throw new ArgumentOutOfRangeException(nameof(baseCapacity));
            float delta = (float)points / baseCapacity;
            int Capacity(float d) => (int)(baseCapacity * Math.Round(1f + d, 2));
            if (Capacity(delta) >= baseCapacity + points) return delta;
            // First two-decimal multiplier that survives truncation. Start at its rounding boundary.
            delta = (float)(Math.Ceiling((1d + (double)points / baseCapacity) * 100) / 100 - .005 - 1);
            while (Capacity(delta) < baseCapacity + points)
                delta = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(delta) + 1);
            return delta;
        }
        public static float InjuryFactor(int level, int strength)
        {
            if (level < 0 || level > 10) throw new ArgumentOutOfRangeException(nameof(level));
            return (1 - .5f * level / 10) * (1 - Percent(strength));
        }
    }
    // One existing delta ledger per source, even when two sources use WorkingSpeed.
    public sealed class AppliedStatBonuses
    {
        private readonly AppliedWorkSpeed _intelligence = new AppliedWorkSpeed();
        private readonly AppliedWorkSpeed _carry = new AppliedWorkSpeed();
        private readonly AppliedWorkSpeed _movement = new AppliedWorkSpeed();
        private readonly AppliedWorkSpeed _life = new AppliedWorkSpeed();
        private readonly AppliedWorkSpeed _growth = new AppliedWorkSpeed();
        public void Set(BeaverStats stats, bool enabled, int baseCapacity, Action<string, float> add, Action<string, float> remove)
        {
            float intelligence = enabled && stats != null ? StatEffects.Percent(stats.Intelligence) : 0;
            float stamina = enabled && stats != null ? StatEffects.Percent(stats.Stamina) : 0;
            float carry = enabled && stats != null && stats.Strength > 0 && baseCapacity > 0 ? StatEffects.CarryDelta(stats.Strength, baseCapacity) : 0;
            void Set(AppliedWorkSpeed ledger, string id, float value) => ledger.Set(value, d => add(id, d), d => remove(id, d));
            Set(_intelligence, "WorkingSpeed", intelligence);
            Set(_carry, "CarryingCapacity", carry);
            Set(_movement, "MovementSpeed", stamina);
            Set(_life, "LifeExpectancy", stamina);
            Set(_growth, "GrowthSpeed", stamina);
        }
    }
}
