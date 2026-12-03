using UnityEngine;

namespace BrickPanic
{
    /// <summary>Fire on the ground (big lava bomb, lava flow, lightning). Throws flame bricks, sets bricks in the radius on
    /// fire, and a person who stands in it too long dies. It burns until the end of the round (duration &lt;= 0) and spreads
    /// to the grass next to it, up to FireRules.MaxSpots spots (Wong, 2026-11-25). A water tank puts it out.</summary>
    public class FireSpot : MonoBehaviour
    {
        public float radius = 2f;
        public float duration = 6f;
        public float personBurnSeconds = 1.5f;

        /// <summary>All fire spots that burn now (the water tank puts them out).</summary>
        public static readonly System.Collections.Generic.List<FireSpot> All = new System.Collections.Generic.List<FireSpot>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        [Tooltip("Seconds between two tries to spread to the grass next to it. Default 3.")]
        public float spreadEvery = 3f;
        [Tooltip("Chance that a spread try lights a new spot. Default 0.5.")]
        [Range(0f, 1f)] public float spreadChance = 0.5f;

        float age, nextTick, nextFlame, nextSpread;
        static readonly Collider[] hits = new Collider[64];

        public static void Create(Vector3 pos, float radius, float duration)
        {
            // a new fire next to an old one joins it; and never more than FireRules.HardCap spots (it was 65 at volcano level 3)
            if (All.Count >= FireRules.HardCap || FireRules.FireNear(pos, radius * 0.8f) || WaterBrick.Wet(pos)) return;
            var go = new GameObject("FireSpot");
            go.transform.position = pos;
            var f = go.AddComponent<FireSpot>();
            f.radius = radius;
            f.duration = duration;
            f.nextSpread = Time.time + f.spreadEvery;
        }

        /// <summary>Tries to light the grass one step away (only grass burns; no spot when one is already close).</summary>
        void Spread()
        {
            var map = MapGenerator.Current;
            if (map == null || All.Count >= FireRules.MaxSpots || Random.value > spreadChance) return;
            Vector2 d = Random.insideUnitCircle.normalized * radius * 1.6f;
            Vector3 p = transform.position + new Vector3(d.x, 0f, d.y);
            if (!map.CellAt(p, out int i, out int j) || !map.Inside(i, j) || map.Zones[i, j] != MapGenerator.ZoneType.Grass) return;
            p.y = map.TopY(i, j);
            if (FireRules.FireNear(p, radius * 0.9f)) return;
            Create(p, radius, duration);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (duration > 0f && age > duration) { Destroy(gameObject); return; }
            float strength = duration > 0f ? 1f - age / duration : 0.8f + 0.2f * Mathf.Sin(age * 3f);
            if (Time.time >= nextSpread) { nextSpread = Time.time + spreadEvery; Spread(); }
            if (Time.time >= nextFlame)
            {
                nextFlame = Time.time + Mathf.Lerp(0.15f, 0.04f, strength);
                Vector2 r = Random.insideUnitCircle * radius;
                BrickFx.Flame(transform.position + new Vector3(r.x, 0.2f, r.y), 0.5f + 0.5f * strength);
            }
            if (Time.time < nextTick) return;
            nextTick = Time.time + 0.5f;
            int n = Physics.OverlapSphereNonAlloc(transform.position, radius, hits, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            Person.ClearHits();
            for (int i = 0; i < n; i++)
            {
                var b = hits[i].GetComponent<Block>();
                if (b != null) { b.Ignite(); continue; }
                var p = Person.Of(hits[i]);
                if (p != null && Person.FirstHit(p)) p.Burn(0.5f, Mathf.Max(personBurnSeconds, FireRules.PersonBurnLimit * 0.5f));
            }
        }
    }
}
