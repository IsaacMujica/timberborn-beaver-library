using System;
namespace BeaverLibrary
{
    public sealed class BeaverStats
    {
        public int Intelligence, Strength, Stamina, RolledPoints;
        public bool Starting, SchoolPoint;
        public int Total => Intelligence + Strength + Stamina;
        public bool Keystone => Total >= 6;
        public void AwardSchoolPoint(int days, bool child)
        {
            if (!child || days < 6 || SchoolPoint) return;
            SchoolPoint = true;
            if (Total >= 6) return;
            if (Intelligence < 3) ++Intelligence;
            else if (Strength <= Stamina && Strength < 3) ++Strength;
            else if (Stamina < 3) ++Stamina;
        }
    }
    public static class StatRoll
    {
        // FNV-1a over UTF-8 id + world seed, then SplitMix64. Neither runtime hash codes nor game RNG.
        public static BeaverStats Roll(string beaverId, string worldSeed, bool starting)
        {
            ulong state = 14695981039346656037UL;
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(worldSeed + "\0" + beaverId))
                state = unchecked((state ^ b) * 1099511628211UL);
            var rng = new RollRandom(state);
            double p = rng.Next();
            int total = starting ? (p < .20 ? 1 : p < .55 ? 2 : p < .80 ? 3 : p < .92 ? 4 : p < .98 ? 5 : 6)
                                 : (p < .10 ? 0 : p < .40 ? 1 : p < .75 ? 2 : p < .90 ? 3 : 4);
            double chance = total < 3 ? 0 : starting ? (total == 3 ? .08 : .10) : (total == 3 ? 4.0 / 15 : .10);
            bool int3 = rng.Next() < chance;
            var result = new BeaverStats { Starting = starting, RolledPoints = total, Intelligence = int3 ? 3 : 0 };
            int remaining = total - (int3 ? 3 : 0);
            for (int i = 0; i < remaining; ++i) Allocate(result, rng, !int3);
            if (int3 && (!starting || result.Total < 6)) Allocate(result, rng, false);
            return result;
        }
        private static void Allocate(BeaverStats stats, RollRandom rng, bool intelligence)
        {
            int[] available = new int[3]; int count = 0;
            if (intelligence && stats.Intelligence < 2) available[count++] = 0;
            if (stats.Strength < 3) available[count++] = 1;
            if (stats.Stamina < 3) available[count++] = 2;
            if (count == 0) return;
            switch (available[(int)(rng.Next() * count)])
            {
                case 0: ++stats.Intelligence; break;
                case 1: ++stats.Strength; break;
                case 2: ++stats.Stamina; break;
            }
        }
        private sealed class RollRandom
        {
            private ulong _state;
            public RollRandom(ulong state) => _state = state;
            public double Next()
            {
                unchecked
                {
                    ulong z = (_state += 0x9E3779B97F4A7C15UL);
                    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                    z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                    return ((z ^ (z >> 31)) >> 11) * (1.0 / 9007199254740992.0);
                }
            }
        }
    }
}
