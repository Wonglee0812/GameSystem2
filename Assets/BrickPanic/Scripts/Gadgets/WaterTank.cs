using UnityEngine;

namespace BrickPanic
{
    /// <summary>Water tank (against fire and lava). When it breaks - by heat, a hard hit or a fall - it bursts:
    /// all fire within burstRadius goes out, and lava there turns into stone.
    /// Chain example: lightning sets a wooden house on fire, the fire reaches the tank, the burst saves the house.
    /// The water stays (Wong, 2026-11-25): waterBricks small water bricks fly out, land and slide downhill, and keep the
    /// ground around them wet until the round ends (no new fire, lava turns to stone).</summary>
    public class WaterTank : Gadget
    {
        [Tooltip("Radius of the water burst in metres. Default 5.")]
        public float burstRadius = 5f;
        [Tooltip("A hit faster than this (m/s) breaks the tank. Default 6.")]
        public float breakSpeed = 6f;
        [Tooltip("The tank bursts when it has fallen this many metres below its place. Default 1.5.")]
        public float fallDistance = 1.5f;
        [Tooltip("Water bricks that fly out and stay as puddles. Default 22.")]
        public int waterBricks = 22;

        /// <summary>Called for every burst (centre, radius): lava, fire and other systems listen to it.</summary>
        public static event System.Action<Vector3, float> Burst;

        Vector3 home;
        bool done;

        protected override void Setup() { home = transform.position; }

        public override bool OnHeat() { Pop(); return true; }

        public override void OnImpact(float speed) { if (speed > breakSpeed) Pop(); }

        void Update()
        {
            if (done || Block == null || Block.Body == null || Block.Body.isKinematic) { if (Block != null && Block.Body != null && Block.Body.isKinematic) home = transform.position; return; }
            if (home.y - transform.position.y > fallDistance || Vector3.Angle(transform.up, Vector3.up) > 70f) Pop();
        }

        /// <summary>The burst: water spray, fire out in the radius, lava to stone, then the tank breaks.</summary>
        public void Pop()
        {
            if (done || Block == null) return;
            done = true;
            Vector3 c = Block.Centre;
            int put = Soak(c, burstRadius);
            Splash(c, burstRadius);
            var look = Def != null && Def.effectMaterial != null ? Def.effectMaterial : null;
            if (look != null)
            {
                // an even ring of water bricks at different distances; they do not hit each other, so they spread out
                // into a flat puddle instead of a pile
                var cols = new System.Collections.Generic.List<Collider>();
                for (int i = 0; i < waterBricks; i++)
                {
                    float a = (i + Random.Range(-0.3f, 0.3f)) / waterBricks * Mathf.PI * 2f;
                    float reach = Random.Range(0.25f, 1f);
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    // Lego pieces of water: mostly plates (flat puddles), some round 1x1 drops
                    var meshes = Def.effectMeshes;
                    int mi = meshes != null && meshes.Length > 0 ? Random.Range(0, meshes.Length) : -1;
                    Mesh mesh = mi >= 0 ? meshes[mi] : null;
                    float sc = mi == 0 ? 0.6f : mi == 1 ? 0.45f : 0.9f;   // plate 2x4, plate 4x4, round 1x1
                    var w = WaterBrick.Throw(c + Vector3.up * 0.5f + d * 0.5f, d * burstRadius * 1.3f * reach + Vector3.up * Random.Range(2f, 4f), look, mesh, sc);
                    var col = w.GetComponent<Collider>();
                    foreach (var o in cols) Physics.IgnoreCollision(col, o);
                    if (Block != null && Block.Box != null) Physics.IgnoreCollision(col, Block.Box);
                    cols.Add(col);
                }
            }
            BPJuice.AddTrauma(0.15f, c);
            Debug.Log($"[BrickPanic] water tank burst: {put} fires out");
            Shatter(0.8f);
        }

        /// <summary>Water on a spot: fire out (bricks, fire spots, people), and lava there turns to stone (the volcano listens
        /// to Burst). Used by the burst and by every water brick that lies on the ground. Returns how many fires went out.</summary>
        public static int Soak(Vector3 c, float radius)
        {
            int put = FireRules.Extinguish(c, radius);
            Burst?.Invoke(c, radius);
            return put;
        }

        /// <summary>Blue water drops out in a ring and up, plus a low mist.</summary>
        public static void Splash(Vector3 c, float radius)
        {
            if (!BPJuice.On) return;
            Color w = new Color(0.45f, 0.75f, 1f, 0.95f), end = new Color(0.8f, 0.92f, 1f, 0f);
            for (int i = 0; i < 46; i++)
            {
                Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.3f;
                BrickFx.Emit(c, d * Random.Range(radius * 0.8f, radius * 1.6f), Random.Range(0.6f, 1.1f), Random.Range(0.25f, 0.45f), w, end, 0f, 1f, 0.5f);
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                BrickFx.Emit(c, new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * radius * 0.9f, 0.9f, 0.9f, new Color(0.85f, 0.95f, 1f, 0.6f), end, 0f, -0.05f, 3f);
            }
        }

        public override string Status() => $"Bursts when hit, heated or knocked over: puts out fire within {burstRadius:0} m, and the water stays wet until the round ends.";
    }
}
