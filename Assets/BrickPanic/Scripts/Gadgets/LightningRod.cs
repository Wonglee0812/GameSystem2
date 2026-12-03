using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Lightning rod (against lightning). Takes every strike that would land within its radius and sends it into
    /// the ground safely. The higher its tip stands above the island, the wider the radius (Wong, 2026-11-25: a rod on a
    /// tall tower drew too few strikes); like a real rod, height is what makes it work. It melts after maxStrikes strikes. Steel bricks no longer draw lightning (Wong, 2026-11-25).</summary>
    public class LightningRod : Gadget
    {
        [Tooltip("Radius in metres (on the ground plane) of a rod standing on the ground. Default 6.")]
        public float protectRadius = 6f;
        [Tooltip("Extra radius in metres for every metre the tip stands above the island base. Default 1.5 (a tip 10 m up covers 21 m).")]
        public float radiusPerMetre = 1.5f;
        [Tooltip("Largest radius in metres. Default 30.")]
        public float maxRadius = 30f;
        [Tooltip("Strikes the rod takes before it melts. Default 3.")]
        public int maxStrikes = 3;

        public static readonly List<LightningRod> All = new List<LightningRod>();
        public int Strikes { get; private set; }
        public bool Working => Strikes < maxStrikes && Block != null;

        /// <summary>Radius now: grows with the height of the tip above the island.</summary>
        public float Radius
        {
            get
            {
                float baseY = MapGenerator.Current != null ? MapGenerator.Current.transform.position.y : 0f;
                return Mathf.Min(maxRadius, protectRadius + radiusPerMetre * Mathf.Max(0f, Tip.y - baseY));
            }
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Top of the rod (where the bolt lands).</summary>
        public Vector3 Tip
        {
            get
            {
                if (Block == null || Block.Box == null) return transform.position;
                var b = Block.Box.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }
        }

        /// <summary>The nearest working rod that covers this spot, or null.</summary>
        public static LightningRod Covering(Vector3 spot)
        {
            LightningRod best = null;
            float bestD = float.MaxValue;
            foreach (var r in All)
            {
                if (r == null || !r.Working) continue;
                Vector3 d = r.transform.position - spot; d.y = 0f;
                float d2 = d.sqrMagnitude;
                float rr = r.Radius;
                if (d2 <= rr * rr && d2 < bestD) { best = r; bestD = d2; }
            }
            return best;
        }

        /// <summary>A strike hit the rod. It melts after maxStrikes.</summary>
        public void TakeStrike()
        {
            Strikes++;
            if (BPJuice.On) for (int i = 0; i < 8; i++) BrickFx.Spark(Tip, (Random.onUnitSphere + Vector3.up) * 3f, 0.3f);
            if (Strikes >= maxStrikes)
            {
                if (BPJuice.On) for (int i = 0; i < 10; i++) BrickFx.Flame(Tip - Vector3.up * Random.Range(0f, 1.5f), 0.5f);
                Shatter(1f);
            }
        }

        public override string Status() => $"Protects {Radius:0} m around it (higher = wider). Strikes left: {Mathf.Max(0, maxStrikes - Strikes)} / {maxStrikes}.";
    }
}
