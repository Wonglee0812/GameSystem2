using UnityEngine;

namespace BrickPanic
{
    /// <summary>All turret shots (Wong, 2026-11-25). Shots are not GameObjects: they are moved here and drawn with
    /// GPU instancing (one draw call per kind, same shader as BrickFx). A shot checks the flying dangers along its path
    /// and the ground. Cannon: stud bullets. Water Gun: see-through Lego water drops with a slight arc.</summary>
    public class TurretShots : MonoBehaviour
    {
        const int Max = 400;
        struct Shot { public Vector3 pos, vel; public float life; public bool water, alive; public Turret from; }

        static TurretShots inst;
        /// <summary>Playtest numbers: shots fired, shots that hit a flying danger.</summary>
        public static int Fired, Hits;
        readonly Shot[] shots = new Shot[Max];
        int used;
        readonly Matrix4x4[][] matrices = { new Matrix4x4[Max], new Matrix4x4[Max] };
        readonly Vector4[][] colors = { new Vector4[Max], new Vector4[Max] };
        readonly Vector4[][] glows = { new Vector4[Max], new Vector4[Max] };
        readonly int[] counts = new int[2];
        MaterialPropertyBlock[] blocks;
        Material mat;
        Mesh mesh;
        static readonly RaycastHit[] rays = new RaycastHit[8];
        static readonly int ColorId = Shader.PropertyToID("_Color"), EmissionId = Shader.PropertyToID("_Emission");
        static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 2000f);
        static readonly Color CannonColor = new Color(1f, 0.85f, 0.35f), WaterColor = new Color(0.45f, 0.75f, 1f);

        public static void Fire(Turret from, Vector3 pos, Vector3 vel, bool water)
        {
            if (inst == null) inst = new GameObject("TurretShots").AddComponent<TurretShots>();
            if (inst.mesh == null && from.Def.effectMeshes != null && from.Def.effectMeshes.Length > 0) inst.mesh = from.Def.effectMeshes[0];
            int i = -1;
            for (int k = 0; k < inst.used; k++) if (!inst.shots[k].alive) { i = k; break; }
            if (i < 0) { if (inst.used >= Max) return; i = inst.used++; }
            Fired++;
            inst.shots[i] = new Shot { pos = pos, vel = vel, life = water ? 0.9f : 0.6f, water = water, alive = true, from = from };
        }

        void Awake()
        {
            blocks = new[] { new MaterialPropertyBlock(), new MaterialPropertyBlock() };   // not in a field initializer (Unity rule)
            mat = Resources.Load<Material>("M_BP_FxInstanced");
            if (mat != null) mat.enableInstancing = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            counts[0] = counts[1] = 0;
            for (int i = 0; i < used; i++)
            {
                ref Shot s = ref shots[i];
                if (!s.alive) continue;
                s.life -= dt;
                if (s.life <= 0f) { s.alive = false; continue; }
                Vector3 a = s.pos;
                if (s.water) s.vel += Physics.gravity * (0.35f * dt);
                Vector3 b = a + s.vel * dt;
                if (HitThreat(ref s, a, b)) { Hits++; s.alive = false; continue; }
                if (HitGround(ref s, a, b)) { s.alive = false; continue; }
                s.pos = b;
                int k = s.water ? 1 : 0;
                int n = counts[k]++;
                Quaternion rot = Quaternion.LookRotation(s.vel) * Quaternion.Euler(90f, 0f, 0f);
                // big Lego bricks so the shots are easy to follow (Wong, 2026-11-25)
                matrices[k][n] = Matrix4x4.TRS(s.pos, rot, s.water ? new Vector3(0.75f, 0.75f, 0.75f) : new Vector3(0.8f, 0.9f, 0.8f));
                if (BPJuice.On && Random.value < (s.water ? 0.15f : 0.6f))   // trail
                    BrickFx.Emit(s.pos, -s.vel * 0.03f + Random.insideUnitSphere * 0.3f, s.water ? 0.35f : 0.22f, s.water ? 0.2f : 0.22f,
                                 s.water ? new Color(0.7f, 0.88f, 1f) : new Color(1f, 0.75f, 0.3f), s.water ? Color.white : new Color(1f, 0.35f, 0.1f), s.water ? 0f : 2.5f, s.water ? 0.5f : 0f, 1f);
                colors[k][n] = s.water ? WaterColor : CannonColor;
                glows[k][n] = s.water ? Vector4.zero : (Vector4)(CannonColor * 2.5f);
            }
            if (mat == null || mesh == null) return;
            for (int k = 0; k < 2; k++)
            {
                if (counts[k] == 0) continue;
                blocks[k].SetVectorArray(ColorId, colors[k]);
                blocks[k].SetVectorArray(EmissionId, glows[k]);
                var rp = new RenderParams(mat) { matProps = blocks[k], shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false, worldBounds = Everywhere };
                Graphics.RenderMeshInstanced(rp, mesh, 0, matrices[k], counts[k]);
            }
        }

        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }

        bool HitThreat(ref Shot s, Vector3 a, Vector3 b)
        {
            float pad = s.water ? 0.55f : 0.45f;   // bigger shots
            for (int i = Meteor.All.Count - 1; i >= 0; i--)
            {
                var m = Meteor.All[i];
                if (m == null || SegmentDistance(a, b, m.transform.position) > m.Radius + pad) continue;
                if (s.water) m.Cool(); else m.HitByCannon(s.vel);
                Splash(m.transform.position, s.water);
                return true;
            }
            for (int i = LavaBomb.All.Count - 1; i >= 0; i--)
            {
                var bomb = LavaBomb.All[i];
                if (bomb == null || !bomb.InFlight || SegmentDistance(a, b, bomb.transform.position) > bomb.Radius + pad) continue;
                if (s.water) bomb.Cool(); else bomb.BlowUpInAir();
                Splash(bomb.transform.position, s.water);
                return true;
            }
            return false;
        }

        bool HitGround(ref Shot s, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            int n = Physics.RaycastNonAlloc(a, d.normalized, rays, d.magnitude, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = rays[i].collider;
                if (s.from != null && c.transform.IsChildOf(s.from.transform)) continue;
                if (Person.Of(c) != null) continue;
                if (s.water) WaterTank.Soak(rays[i].point, 1.3f);   // fire out, lava to stone
                Splash(rays[i].point, s.water);
                return true;
            }
            return false;
        }

        static void Splash(Vector3 at, bool water)
        {
            if (!BPJuice.On) return;
            if (water)
            {
                for (int i = 0; i < 6; i++)
                    BrickFx.Emit(at, (Random.onUnitSphere + Vector3.up) * 2.5f, 0.45f, 0.28f, new Color(0.6f, 0.85f, 1f), Color.white, 0f, 1f, 0.5f);
                BrickFx.Emit(at, Vector3.up, 0.8f, 0.7f, new Color(0.92f, 0.96f, 1f), new Color(0.75f, 0.8f, 0.85f), 0f, -0.15f, 1f);   // steam
            }
            else
            {
                BrickFx.Emit(at, Vector3.zero, 0.1f, 0.9f, Color.white, new Color(1f, 0.8f, 0.3f), 4f, 0f, 0f);
                for (int i = 0; i < 8; i++)
                    BrickFx.Emit(at, Random.onUnitSphere * Random.Range(4f, 8f), Random.Range(0.25f, 0.45f), Random.Range(0.2f, 0.3f), new Color(1f, 0.8f, 0.3f), new Color(1f, 0.3f, 0.1f), 3f, 0.8f, 0.3f);
            }
        }
    }
}
