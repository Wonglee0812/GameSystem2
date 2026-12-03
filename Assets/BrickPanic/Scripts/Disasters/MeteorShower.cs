using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Meteor shower (Wong, 2026-11-25, option B: it tests roofs). A band of falling meteors sweeps across the
    /// island from the side shown in the forecast. Every meteor has a pierce power: each brick it hits costs points by its
    /// material (plastic 1, wood 1.5, stone 3, steel 4) and is broken. When the power is used up, the meteor stops on that
    /// brick. A meteor that reaches the ground or a person explodes and hurts people near it, and can start a fire.
    /// So a thick or strong roof keeps people safe; a thin plastic roof does not. Different from the volcano: it comes
    /// from the sky in a moving band, it does not explode on roofs, and it ignores where people stand outside the band.</summary>
    public class MeteorShower : Disaster
    {
        [Header("References")]
        public MapGenerator map;
        public PhysicsActivator activator;
        [Tooltip("Glowing material of a meteor (M_BP_Lava).")]
        public Material meteorMaterial;
        [Tooltip("Meshes for meteors, one picked per meteor (the same rock bricks as the lava bombs). Empty = a box.")]
        public Mesh[] meteorMeshes;

        [Header("Shower")]
        [Tooltip("Seconds the band needs to cross the island. Default 18.")]
        public float duration = 18f;
        [Tooltip("Meteors per second. Default 3.")]
        public float meteorsPerSecond = 3f;
        [Tooltip("Width of the band in metres (along the direction it moves). Default 10.")]
        public float bandWidth = 10f;
        [Tooltip("Part of the meteors aimed at a person inside the band (roofed or not: the roof must hold). Default 0.4.")]
        [Range(0f, 1f)] public float aimAtPeople = 0.4f;

        [Header("Meteor")]
        [Tooltip("Falling speed in m/s. Default 26.")]
        public float speed = 26f;
        [Tooltip("Size of a small meteor (x the mesh). Default 1.3 (was 0.7; Wong 2026-11-25: too small).")]
        public float size = 1.3f;
        [Tooltip("Size of a big meteor, like a big lava bomb. Default 2.6.")]
        public float bigSize = 2.6f;
        [Tooltip("Part of the meteors that are big. Default 0.25.")]
        [Range(0f, 1f)] public float bigChance = 0.25f;
        [Tooltip("A big meteor has this many times the pierce points, blast radius and damage. Default 2.")]
        public float bigFactor = 2f;
        [Tooltip("Pierce points at level 1 (plastic costs 1, wood 1.5, stone 3, steel 4). Default 3.")]
        public float pierce = 3f;
        [Tooltip("Damage to a person hit directly; people within blastRadius get less. Default 60.")]
        public float personDamage = 60f;
        [Tooltip("Blast radius on the ground in metres. Default 1.6.")]
        public float blastRadius = 1.6f;
        [Tooltip("Joint wear of the brick that stops a meteor, in seconds. Default 12.")]
        public float stopWear = 12f;
        [Tooltip("Chance that a ground hit starts a fire. Default 0.25.")]
        [Range(0f, 1f)] public float fireChance = 0.25f;

        [Header("Per level (level 1 = the values above)")]
        [Tooltip("Extra pierce points per level above 1. Default 1.")]
        public float piercePerLevel = 1f;
        [Tooltip("Extra meteors per second per level above 1, as a part of the base. Default 0.2.")]
        public float meteorsPerLevel = 0.2f;
        [Tooltip("Extra chance of a big meteor per level above 1. Default 0.05.")]
        public float bigChancePerLevel = 0.05f;

        float time = -1f, debt, basePierce = -1f, baseRate, baseBig;
        Vector3 dir, side, from, to;
        Transform root;
        readonly List<Meteor> live = new List<Meteor>();

        public override bool Running => time >= 0f || live.Count > 0;

        void Reset() { displayName = "Meteors"; }

        public override void SetLevel(int level)
        {
            if (basePierce < 0f) { basePierce = pierce; baseRate = meteorsPerSecond; baseBig = bigChance; }
            int k = Mathf.Max(0, level - 1);
            bigChance = Mathf.Min(0.8f, baseBig + bigChancePerLevel * k);
            pierce = basePierce + piercePerLevel * k;
            meteorsPerSecond = baseRate * (1f + meteorsPerLevel * k);
        }

        public int PickSide() => Random.Range(0, 4);

        public override void Begin() => Begin(PickSide());

        public void Begin(int fromSide)
        {
            dir = Tsunami.SideDirection(fromSide);
            side = Vector3.Cross(Vector3.up, dir);
            float half = map.size * 0.5f * MapGenerator.Cell;
            Vector3 c = map.transform.position;
            from = c - dir * half;
            to = c + dir * half;
            time = 0f;
            debt = 0f;
            DisasterState.WearScale = 0f;   // only meteor hits wear joints
            root = new GameObject("MeteorShower").transform;
        }

        void FixedUpdate()
        {
            for (int i = live.Count - 1; i >= 0; i--) if (live[i] == null || !live[i].Step(Time.fixedDeltaTime)) live.RemoveAt(i);
            if (time < 0f) return;
            time += Time.fixedDeltaTime;
            float k = time / duration;
            if (k >= 1f) { time = -1f; DisasterState.Intensity = 0f; DisasterState.WearScale = 1f; return; }
            DisasterState.Intensity = 0.6f;
            Vector3 front = Vector3.Lerp(from, to, k);
            debt += meteorsPerSecond * Time.fixedDeltaTime;
            while (debt >= 1f) { debt -= 1f; Spawn(front); }
        }

        void Spawn(Vector3 front)
        {
            float half = map.size * 0.5f * MapGenerator.Cell;
            Vector3 target = front + side * Random.Range(-half, half) + dir * Random.Range(-bandWidth * 0.5f, bandWidth * 0.5f);
            if (Random.value < aimAtPeople)
            {
                var inBand = new List<Person>();
                foreach (var p in Person.All)
                    if (p != null && p.Alive && Mathf.Abs(Vector3.Dot(p.transform.position - front, dir)) < bandWidth * 0.5f) inBand.Add(p);
                if (inBand.Count > 0) { var who = inBand[Random.Range(0, inBand.Count)]; Vector2 m = Random.insideUnitCircle * 0.6f; target = who.transform.position + new Vector3(m.x, 0f, m.y); }
            }
            Vector3 fall = (Vector3.down * 3f + dir).normalized;   // steep, slanted along the band's way
            Vector3 start = target - fall * 45f;
            bool big = Random.value < bigChance;
            float s = big ? bigSize : size;
            var go = new GameObject(big ? "BigMeteor" : "Meteor", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(start, Random.rotation);
            go.transform.localScale = Vector3.one * s;
            var mesh = meteorMeshes != null && meteorMeshes.Length > 0 ? meteorMeshes[Random.Range(0, meteorMeshes.Length)] : MapGenerator.BoxMesh();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = meteorMaterial;
            var m2 = go.AddComponent<Meteor>();
            float radius = Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.z) * s * 0.8f;
            m2.Init(this, fall * speed * (big ? 0.85f : 1f), big ? pierce * bigFactor : pierce, radius, big ? bigFactor : 1f);
            live.Add(m2);
        }

        /// <summary>Pierce cost of a brick by its material.</summary>
        public static float Cost(Block b)
        {
            if (b == null || b.material == null) return 1f;
            switch (b.material.displayName)
            {
                case "Wood": return 1.5f;
                case "Stone": case "Sand": return 3f;
                case "Steel": return 4f;
                default: return 1f;
            }
        }

        /// <summary>A meteor reached the ground or a person: blast, damage near it, maybe a fire.</summary>
        /// <summary>Takes over a meteor made by a turret hit (a big meteor split in two).</summary>
        public void Adopt(Meteor m) { if (m != null) live.Add(m); }

        public void Blast(Vector3 at, Person direct, float scale = 1f, bool canBurn = true)
        {
            float r = blastRadius * scale, dmg = personDamage * Mathf.Sqrt(scale);
            if (direct != null && direct.Alive) direct.Damage(dmg, "meteor");
            foreach (var p in Person.All)
            {
                if (p == null || !p.Alive || p == direct) continue;
                float d = Vector3.Distance(p.transform.position, at);
                if (d < r) { p.Damage(dmg * 0.6f * (1f - d / r), "meteor"); p.Swept((p.transform.position - at).normalized * 3f * scale + Vector3.up * 2f); }
            }
            // a big meteor also pushes loose bricks near the impact
            if (scale > 1f)
                foreach (var b in Block.All)
                {
                    if (b == null || b.Body == null || b.Body.isKinematic) continue;
                    Vector3 d = b.Centre - at;
                    if (d.sqrMagnitude > r * r) continue;
                    b.Body.AddForce(d.normalized * 6f + Vector3.up * 3f, ForceMode.VelocityChange);
                }
            BrickFx.Explosion(at, r);
            BPJuice.AddTrauma(0.12f * scale, at);
            if (canBurn && Random.value < fireChance * scale) FireSpot.Create(at, 0.9f * scale, 0f);   // a cooled meteor sets nothing on fire
        }
    }
}
