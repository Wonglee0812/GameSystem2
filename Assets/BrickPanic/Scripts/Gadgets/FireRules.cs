using UnityEngine;

namespace BrickPanic
{
    /// <summary>Shared fire rules (Wong, 2026-11-25: fire was too weak, so the water tank had no reason to exist).
    /// Fire now lasts until the end of the round, burning bricks set touching wood and plastic bricks (and trees) on fire,
    /// fire on grass spreads to the grass next to it, and people near a fire lose health. Water from a tank puts it out.
    /// Stone, steel and sand never burn.</summary>
    public static class FireRules
    {
        /// <summary>Seconds between two spread checks of one burning brick. Default 1.2.</summary>
        public static float SpreadEvery = 1.2f;
        /// <summary>A person closer than this (m) to a burning brick gets burned. Default 1.3.</summary>
        public static float PersonReach = 1.3f;
        /// <summary>Seconds of fire contact that kill a person. Default 4.</summary>
        public static float PersonBurnLimit = 4f;
        /// <summary>Grass fire stops spreading when this many fire spots burn. Default 25.</summary>
        public static int MaxSpots = 25;
        /// <summary>Most fire spots at once from any source (bombs, lava, lightning, meteors). Default 45.</summary>
        public static int HardCap = 45;

        static readonly Collider[] hits = new Collider[32];

        /// <summary>One spread step of a burning brick: touching bricks catch fire, close people get burned.</summary>
        public static void SpreadFrom(Block b)
        {
            if (b == null || b.Box == null) return;
            var t = b.transform;
            Vector3 half = Vector3.Scale(b.Box.size * 0.5f, t.lossyScale) + Vector3.one * 0.15f;
            int n = Physics.OverlapBoxNonAlloc(b.Box.bounds.center, half, hits, t.rotation, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var o = hits[i].GetComponent<Block>();
                if (o != null && o != b && !o.Burning) o.Ignite();
            }
            float r2 = PersonReach * PersonReach;
            Vector3 c = b.Centre;
            foreach (var p in Person.All)
                if (p != null && p.Alive && (p.transform.position + Vector3.up * 0.8f - c).sqrMagnitude < r2) p.Burn(SpreadEvery * 0.5f, PersonBurnLimit);
        }

        /// <summary>End of a round: all fire goes out (Wong: fire burns until the end of the round).</summary>
        public static void EndRound()
        {
            for (int i = FireSpot.All.Count - 1; i >= 0; i--) if (FireSpot.All[i] != null) Object.Destroy(FireSpot.All[i].gameObject);
            foreach (var b in Block.All) if (b != null && b.Burning) b.Extinguish();
            foreach (var p in Person.All) if (p != null) p.Extinguish();
            WaterBrick.DryAll();
        }

        /// <summary>True when a fire spot burns within radius of this point.</summary>
        public static bool FireNear(Vector3 at, float radius)
        {
            float r2 = radius * radius;
            foreach (var f in FireSpot.All) if (f != null && (f.transform.position - at).sqrMagnitude < r2) return true;
            return false;
        }

        /// <summary>Puts out every fire spot and burning brick within radius of c. Returns how many went out.</summary>
        public static int Extinguish(Vector3 c, float radius)
        {
            int n = 0;
            float r2 = radius * radius;
            for (int i = FireSpot.All.Count - 1; i >= 0; i--)
            {
                var f = FireSpot.All[i];
                if (f == null || (f.transform.position - c).sqrMagnitude > r2) continue;
                Object.Destroy(f.gameObject);
                n++;
            }
            foreach (var b in Block.All)
            {
                if (b == null || !b.Burning || (b.Centre - c).sqrMagnitude > r2) continue;
                b.Extinguish();
                n++;
            }
            foreach (var p in Person.All)
                if (p != null && (p.transform.position - c).sqrMagnitude <= r2) p.Extinguish();
            return n;
        }
    }
}
