using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>The volcano throws lava bombs from the crater to random places on the island. From flowFromLevel on, lava
    /// also flows out of the crater (LavaFlowBrick, built like the tsunami) and sets the land on fire (Wong, 2026-11-25).
    /// A crater closed with bricks holds the lava back: pressure builds up, the plug is heated, worn and lifted harder and
    /// harder, and when it gives way the volcano blows it off and throws the held-back bombs at once (Wong, 2026-11-25:
    /// before, bombs flew straight through a closed crater).</summary>
    public class Eruption : Disaster
    {
        [Header("References")]
        public MapGenerator map;
        public PhysicsActivator activator;
        [Tooltip("Meshes used for lava bombs (one is picked per bomb).")]
        public Mesh[] bombMeshes;
        [Tooltip("Glowing lava material (M_BP_Lava).")]
        public Material lavaMaterial;

        [Header("Eruption")]
        [Tooltip("Length of the eruption in seconds. Default 20.")]
        public float duration = 20f;
        [Tooltip("Lava bombs per second at full strength. Default 4.5 (was 2; Wong 2026-11-25: too easy).")]
        public float bombsPerSecond = 4.5f;
        [Tooltip("Flight time of a bomb in seconds (random between x and y). Longer = higher arcs. Default 3.5 - 5.5.")]
        public Vector2 flightTime = new Vector2(3.5f, 5.5f);
        [Tooltip("Gravity on bombs as a part of normal gravity. Lower = bombs fly higher and fall slowly. Default 0.5.")]
        [Range(0.1f, 1f)] public float bombGravity = 0.5f;
        [Tooltip("Seconds to grow to full strength at the start. Default 2.")]
        public float rampUp = 2f;

        [Header("Lava bomb")]
        [Tooltip("Mass of a small lava bomb in kg (big ones weigh more by their size). Default 40.")]
        public float bombMass = 40f;
        [Tooltip("Size of a small bomb (x the brick mesh). Default 1.8.")]
        public float smallSize = 1.8f;
        [Tooltip("Size of a big bomb. Big bombs explode when they land. Default 3.2.")]
        public float bigSize = 3.2f;
        [Tooltip("Part of bombs that are big. Default 0.5.")]
        [Range(0f, 1f)] public float bigChance = 0.5f;
        [Tooltip("Explosion radius of a big bomb in metres. Default 3.6.")]
        public float explosionRadius = 3.6f;
        [Tooltip("People closer than this to an explosion die, in metres. Default 1.3.")]
        public float killRadius = 1.3f;
        [Tooltip("Push of an explosion on bricks and people (speed change in m/s at the centre). Default 9.")]
        public float explosionPush = 9f;
        [Tooltip("Not used any more: fire spots burn until the end of the round (Wong, 2026-11-25).")]
        public float fireTime = 6f;

        [Header("Shelter rule")]
        [Tooltip("Part of the bombs aimed at a person with no roof above (the rest land at random). Default 0.5.")]
        [Range(0f, 1f)] public float aimAtExposed = 0.5f;
        [Tooltip("Random miss in metres around an aimed person. Default 0.8.")]
        public float aimSpread = 0.8f;
        [Tooltip("Damage of an explosion to a person outside the kill radius, at the centre (less further out). Default 70.")]
        public float explosionDamage = 70f;
        [Tooltip("Blast radius of a small bomb as a part of the big one (small bombs make no fire and never kill at once). Default 0.55.")]
        [Range(0f, 1f)] public float smallBlastScale = 0.55f;

        [Header("Smoke and sparks (brick particles)")]
        [Tooltip("Smoke bricks per second from the crater at full strength. Default 14.")]
        public float smokePerSecond = 14f;
        [Tooltip("Lava sparks per second from the crater at full strength. Default 10.")]
        public float sparksPerSecond = 10f;
        [Tooltip("Joint damage of a bomb hit, in seconds of wear (plastic lasts 10, steel 60). Default 15.")]
        public float hitDamage = 15f;
        [Tooltip("Seconds a bomb glows on the ground before it is removed. Default 4.")]
        public float coolTime = 4f;

        [Header("Lava flow (Wong, 2026-11-25)")]
        [Tooltip("Lava flows out of the crater from this level on. Default 3.")]
        public int flowFromLevel = 3;
        [Tooltip("Lava bricks per second at the first flow level. Default 2.5.")]
        public float flowPerSecond = 2.5f;
        [Tooltip("Extra lava bricks per second for every level above flowFromLevel. Default 1.")]
        public float flowPerLevel = 1f;
        [Tooltip("Seconds a lava brick flows before it cools down. Default 9.")]
        public float flowLife = 9f;
        [Tooltip("Top speed of the flow away from the crater in m/s. Default 2.8.")]
        public float flowSpeed = 2.8f;
        [Tooltip("Push of the flow away from the crater (m/s per second). Default 7.")]
        public float flowPush = 7f;
        [Tooltip("Mass of one lava brick in kg (a plastic 2x4 is about 1). Default 25.")]
        public float flowMass = 25f;
        [Tooltip("Joint wear when lava hits a brick, in seconds. Default 4.")]
        public float flowHitDamage = 4f;
        [Tooltip("Damage when lava touches a person. Default 45.")]
        public float flowPersonDamage = 45f;
        [Tooltip("Most lava bricks at once. Default 140.")]
        public int maxFlowBricks = 140;
        [Tooltip("Shape and material of the stone a water tank makes from lava (brick 2x2, stone).")]
        public ShapeDef lavaRockShape;
        public MaterialDef lavaRockMaterial;

        [Header("Plugged crater (Wong, 2026-11-25)")]
        [Tooltip("The crater counts as closed when bricks cover this part of its opening. Default 0.6.")]
        [Range(0f, 1f)] public float plugCoverage = 0.6f;
        [Tooltip("Joint wear per second on every plug brick at the start, in seconds (plastic lasts 10, steel 60). Default 3.")]
        public float plugWear = 3f;
        [Tooltip("Upward push on every plug brick at the start, in m/s2 (gravity is 9.81). Default 4.")]
        public float plugLift = 4f;
        [Tooltip("Wear and push grow by this part for every second the crater stays closed. Default 0.3.")]
        public float pressureGrowth = 0.3f;
        [Tooltip("Upward speed (m/s) the plug bricks get when the volcano blows them off. Default 14.")]
        public float blowOffSpeed = 14f;
        [Tooltip("Most held-back bombs thrown at once when the plug gives way. Default 12.")]
        public int maxBurstBombs = 12;

        /// <summary>True while bricks close the crater.</summary>
        public bool Plugged { get; private set; }
        /// <summary>Seconds the crater has been closed in this eruption.</summary>
        public float Pressure { get; private set; }

        [Header("Per level (level 1 = the values above)")]
        [Tooltip("Extra bombs per second per level above 1, as a part of the base (0.25 = +25% per level). Default 0.25.")]
        public float bombsPerLevel = 0.25f;
        [Tooltip("Extra chance of a big (exploding) bomb per level above 1. Default 0.05.")]
        public float bigChancePerLevel = 0.05f;

        float baseBombs = -1f, baseBig;
        int level = 1;
        float flowDebt, heldBombs, plugCheck;
        readonly List<Block> plug = new List<Block>();
        readonly HashSet<Block> plugSet = new HashSet<Block>();

        void OnEnable() { WaterTank.Burst += Cool; }

        /// <summary>A water tank burst: lava in the radius turns to stone.</summary>
        void Cool(Vector3 c, float r) => LavaFlowBrick.ToStone(c, r, lavaRockShape, lavaRockMaterial);

        public override void SetLevel(int level)
        {
            this.level = level;
            if (baseBombs < 0f) { baseBombs = bombsPerSecond; baseBig = bigChance; }
            int k = Mathf.Max(0, level - 1);
            bombsPerSecond = baseBombs * (1f + bombsPerLevel * k);
            bigChance = Mathf.Min(0.9f, baseBig + bigChancePerLevel * k);
        }

        public override bool Running => time >= 0f;

        float time = -1f, spawnDebt, smokeDebt, sparkDebt;

        void OnDisable() { WaterTank.Burst -= Cool; if (time >= 0f) { DisasterState.Intensity = 0f; DisasterState.WearScale = 1f; } }
        Transform root;

        void Reset() { displayName = "Volcano"; }

        public override void Begin()
        {
            // only bombs, explosions and fire hurt bricks: no island-wide wear like the earthquake (bug found 2026-11-25:
            // the volcano wore every joint on the island, even far from any bomb)
            DisasterState.WearScale = 0f;
            time = 0f;
            spawnDebt = 0f;
            Pressure = 0f; heldBombs = 0f; Plugged = false; plugCheck = 0f;
            root = new GameObject("Eruption").transform;
        }

        void FixedUpdate()
        {
            if (time < 0f) return;
            time += Time.fixedDeltaTime;
            if (time > duration) { time = -1f; DisasterState.Intensity = 0f; DisasterState.WearScale = 1f; return; }
            float k = Mathf.Clamp01(time / rampUp);
            DisasterState.Intensity = k;
            plugCheck -= Time.fixedDeltaTime;
            if (plugCheck <= 0f) { plugCheck = 0.25f; CheckPlug(); }
            if (Plugged)
            {
                HoldBack(k);
                return;
            }
            spawnDebt += bombsPerSecond * k * Time.fixedDeltaTime;
            while (spawnDebt >= 1f) { spawnDebt -= 1f; Throw(); }
            if (level >= flowFromLevel)
            {
                flowDebt += (flowPerSecond + flowPerLevel * (level - flowFromLevel)) * k * Time.fixedDeltaTime;
                while (flowDebt >= 1f) { flowDebt -= 1f; if (LavaFlowBrick.All.Count < maxFlowBricks) Flow(); }
            }

            // black smoke and lava sparks from the crater, all made of bricks
            Vector3 c = map.CraterCentre + Vector3.up;
            smokeDebt += smokePerSecond * k * Time.fixedDeltaTime;
            while (smokeDebt >= 1f) { smokeDebt -= 1f; BrickFx.Smoke(c + Vector3.up * 1.5f, Random.Range(1.6f, 3.2f), Random.Range(3f, 5f)); }
            sparkDebt += sparksPerSecond * k * Time.fixedDeltaTime;
            while (sparkDebt >= 1f)
            {
                sparkDebt -= 1f;
                BrickFx.Spark(c, new Vector3(Random.Range(-3f, 3f), Random.Range(7f, 12f), Random.Range(-3f, 3f)), Random.Range(0.6f, 1.1f));
            }
        }

        /// <summary>Looks down into the crater on a grid of points: the part of the opening covered by bricks (above half the
        /// crater depth) decides if it is plugged. When a plug gives way after pressure built up, the volcano blows.</summary>
        void CheckPlug()
        {
            plug.Clear();
            plugSet.Clear();
            float r = map.craterRadius * MapGenerator.Cell * 0.9f;
            Vector3 c = map.CraterCentre;
            float floorY = c.y, rimY = c.y + craterDepthMetres;
            int total = 0, covered = 0;
            for (float x = -r; x <= r; x += 0.5f)
                for (float z = -r; z <= r; z += 0.5f)
                {
                    if (x * x + z * z > r * r) continue;
                    total++;
                    Vector3 from = new Vector3(c.x + x, rimY + 15f, c.z + z);
                    if (!Physics.Raycast(from, Vector3.down, out var hit, 15f + craterDepthMetres + 1f, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore)) continue;
                    var b = hit.collider.GetComponent<Block>();
                    if (b == null || hit.point.y < floorY + craterDepthMetres * 0.5f) continue;
                    covered++;
                    if (plugSet.Add(b)) plug.Add(b);
                }
            bool closed = total > 0 && covered >= total * plugCoverage;
            if (Plugged && !closed && Pressure > 0.5f) BlowOff();
            if (!closed) Pressure = 0f;
            Plugged = closed;
        }

        /// <summary>Crater closed: no bombs or lava come out; they are held back. The plug is heated, worn and pushed up,
        /// more for every second it holds. Smoke leaks out at the edges and the ground rumbles.</summary>
        void HoldBack(float k)
        {
            float dt = Time.fixedDeltaTime;
            Pressure += dt;
            heldBombs += bombsPerSecond * k * dt;
            float grow = 1f + pressureGrowth * Pressure;
            foreach (var b in plug)
            {
                if (b == null) continue;
                if (activator != null) activator.DamageBlock(b, plugWear * grow * dt);
                if (b.Body != null && !b.Body.isKinematic) b.Body.AddForce(Vector3.up * plugLift * grow, ForceMode.Acceleration);
                if (Random.value < dt * 0.5f) b.Ignite();   // heat from below: wood and plastic catch fire
            }
            float rim = map.craterRadius * MapGenerator.Cell;
            if (Random.value < dt * 6f)
            {
                Vector2 e = Random.insideUnitCircle.normalized * rim;
                BrickFx.Smoke(map.CraterCentre + new Vector3(e.x, craterDepthMetres + 0.4f, e.y), Random.Range(0.8f, 1.6f), 3f);
            }
            BPJuice.AddTrauma(0.012f * grow, map.CraterCentre);
            DisasterState.Intensity = Mathf.Min(1f, 0.3f + 0.05f * Pressure);
        }

        /// <summary>The plug gave way: whatever is left in the crater opening flies up, and the held-back bombs come out at once.</summary>
        void BlowOff()
        {
            Vector3 c = map.CraterCentre;
            float r = map.craterRadius * MapGenerator.Cell + 1.5f;
            foreach (var b in Block.All)
            {
                if (b == null || b.Body == null || b.Body.isKinematic) continue;
                Vector3 d = b.Centre - c; d.y = 0f;
                if (d.magnitude > r || b.Centre.y < c.y - 0.5f) continue;
                b.Body.AddForce(Vector3.up * blowOffSpeed + d.normalized * blowOffSpeed * 0.3f + Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
                b.Ignite();
            }
            BrickFx.Explosion(c + Vector3.up * craterDepthMetres, r);
            BPJuice.AddTrauma(0.5f, c);
            BPJuice.Flash(0.6f);
            int n = Mathf.Min(maxBurstBombs, Mathf.RoundToInt(heldBombs));
            for (int i = 0; i < n; i++) Throw();
            heldBombs = 0f;
            Debug.Log($"[BrickPanic] volcano blew its plug after {Pressure:0.0} s, {n} bombs at once");
        }

        /// <summary>One lava brick pours over the crater rim in a random direction.</summary>
        void Flow()
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            float rim = map.craterRadius * MapGenerator.Cell;
            Vector3 start = map.CraterCentre + new Vector3(d.x * rim * 0.6f, craterDepthMetres + 0.8f, d.y * rim * 0.6f);
            var go = new GameObject("LavaFlow");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.transform.localScale = new Vector3(0.95f, 0.5f, 0.95f);
            go.AddComponent<MeshFilter>().sharedMesh = MapGenerator.BoxMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = lavaMaterial;
            go.AddComponent<BoxCollider>();
            var lava = go.AddComponent<LavaFlowBrick>();
            lava.Init(this, new Vector3(d.x, 0.6f, d.y) * Random.Range(2.5f, 4f), flowLife * Random.Range(0.8f, 1.2f), flowMass);
        }

        readonly List<Collider> flying = new List<Collider>();
        float craterDepthMetres => map != null ? map.craterDepth * BrickGrid.BrickHeight : 1.2f;

        void Throw()
        {
            Vector3 target = Vector3.zero;
            float t = Random.Range(flightTime.x, flightTime.y);
            bool aimed = false;
            // shelter rule: some bombs are aimed at people with no roof (where they will be when the bomb lands, half lead)
            if (Random.value < aimAtExposed)
            {
                var open = new List<Person>();
                foreach (var p in Person.All) if (p != null && p.Alive && !p.Roofed) open.Add(p);
                if (open.Count > 0)
                {
                    var who = open[Random.Range(0, open.Count)];
                    Vector2 miss = Random.insideUnitCircle * aimSpread;
                    Vector3 lead = who.Velocity * t;   // where the person will be if they keep running
                    target = who.transform.position + new Vector3(lead.x + miss.x, 0f, lead.z + miss.y);
                    aimed = true;
                }
            }
            // random target cell on the island
            for (int tries = 0; tries < 30 && !aimed; tries++)
            {
                int i = Random.Range(0, map.size), j = Random.Range(0, map.size);
                if (!map.Inside(i, j)) continue;
                target = map.transform.TransformPoint(map.CellCentre(i, j));
                target.y = map.TopY(i, j);
                break;
            }
            bool big = Random.value < bigChance;
            float size = big ? bigSize : smallSize;
            // start above the crater rim, so a big bomb (wider than the crater) does not touch the walls and blow up there
            Vector3 start = map.CraterCentre + Vector3.up * (1.2f + size * 0.8f + craterDepthMetres) + Random.insideUnitSphere * 0.6f;
            Vector3 g = Physics.gravity * bombGravity;
            Vector3 v = (target - start) / t - 0.5f * g * t;   // ballistic launch speed with the lower bomb gravity

            var go = new GameObject("LavaBomb");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(start, Random.rotation);
            go.transform.localScale = Vector3.one * size;
            var mesh = bombMeshes[Random.Range(0, bombMeshes.Length)];
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = lavaMaterial;
            var box = go.AddComponent<BoxCollider>();   // box, because the brick meshes are not readable for a MeshCollider in a build
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
            // bombs start close together in the crater: they must not hit each other there (they would blow up at the crater)
            flying.RemoveAll(c => c == null);
            foreach (var other in flying) Physics.IgnoreCollision(box, other);
            flying.Add(box);
            var bomb = go.AddComponent<LavaBomb>();
            bomb.Init(this, v, big, bombMass * size * size);
        }
    }
}
