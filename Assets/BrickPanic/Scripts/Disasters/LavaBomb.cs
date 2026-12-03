using UnityEngine;

namespace BrickPanic
{
    /// <summary>A glowing lava brick thrown by the volcano. Falls slowly (lower gravity) with a smoke trail.
    /// Kills people it hits, damages bricks and sets plastic and wood on fire. A big bomb explodes where it lands
    /// (brick explosion + push + fire spot); a small one cools down and disappears.</summary>
    public class LavaBomb : Hazard
    {
        Eruption owner;
        bool big, exploded;
        float landedAt = -1f, nextTrail;
        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        Color baseColor, emission;
        static readonly Collider[] hits = new Collider[96];

        public bool Hot => !Cooled && (landedAt < 0f || Time.time - landedAt < owner.coolTime * 0.5f);

        /// <summary>Bombs in the world (turrets aim at the ones still flying).</summary>
        public static readonly System.Collections.Generic.List<LavaBomb> All = new System.Collections.Generic.List<LavaBomb>();
        public bool InFlight => landedAt < 0f && !exploded;
        public Vector3 Velocity => Body != null ? Body.linearVelocity : Vector3.zero;
        /// <summary>Gravity of a flying bomb as a part of normal gravity (for the turret's lead).</summary>
        public float GravityScale => owner != null ? owner.bombGravity : 1f;
        public float Radius => mr != null ? Mathf.Max(mr.bounds.extents.x, mr.bounds.extents.y) : 0.5f;
        /// <summary>Hit by the Water Gun: a stone now. Falls as a rock: no fire, no explosion (Wong, 2026-11-25).</summary>
        public bool Cooled { get; private set; }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Water Gun hit: turns into a grey stone with steam.</summary>
        public void Cool()
        {
            if (Cooled || exploded) return;
            Cooled = true;
            mpb.SetColor("_BaseColor", new Color(0.32f, 0.31f, 0.3f));
            mpb.SetColor("_EmissionColor", Color.black);
            mr.SetPropertyBlock(mpb);
            if (BPJuice.On) for (int i = 0; i < 8; i++) BrickFx.Emit(transform.position, Random.onUnitSphere * 2f + Vector3.up * 1.5f, 1.1f, 0.5f, new Color(0.9f, 0.95f, 1f), new Color(0.7f, 0.75f, 0.8f), 0f, -0.1f, 0.6f);
        }

        /// <summary>Cannon hit: the bomb blows up in the air (no fire spot is left in the air; sparks still fly).</summary>
        public void BlowUpInAir()
        {
            if (!InFlight) return;
            landedAt = Time.time;
            Explode(transform.position, true);
        }

        public void Init(Eruption e, Vector3 velocity, bool isBig, float mass)
        {
            owner = e;
            big = isBig;
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = mass;
            Body.useGravity = false;   // own, lower gravity in FixedUpdate
            Body.linearVelocity = velocity;
            Body.angularVelocity = Random.insideUnitSphere * 4f;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            mr = GetComponent<MeshRenderer>();
            mpb = new MaterialPropertyBlock();
            baseColor = mr.sharedMaterial.GetColor("_BaseColor");
            emission = mr.sharedMaterial.GetColor("_EmissionColor");
        }

        void FixedUpdate()
        {
            float g = landedAt < 0f ? owner.bombGravity : 1f;   // normal gravity once it landed
            Body.AddForce(Physics.gravity * g, ForceMode.Acceleration);
        }

        void OnCollisionEnter(Collision c)
        {
            var person = Person.Of(c.collider);
            if (Cooled)
            {
                // a cooled bomb is a falling stone: it hurts, but does not burn or explode
                if (landedAt < 0f)
                {
                    landedAt = Time.time;
                    if (person != null && c.relativeVelocity.magnitude > 4f) person.Damage(30f, "rock");
                    if (BPJuice.On) BrickFx.Break(transform.position, Vector3.one * 0.6f, new Color(0.32f, 0.31f, 0.3f), 0.5f);
                }
                return;
            }
            if (person != null && Hot) person.Die("lava");
            var block = c.collider.GetComponent<Block>();
            if (block != null && Hot)
            {
                owner.activator.DamageBlock(block, owner.hitDamage);
                block.Ignite();
            }
            if (landedAt < 0f)
            {
                landedAt = Time.time;
                Explode(c.contactCount > 0 ? c.GetContact(0).point : transform.position);   // small bombs blast too (smaller, no fire)
            }
        }

        /// <summary>Big bomb: brick explosion, push, kill very close people, set bricks on fire, leave a fire spot.</summary>
        void Explode(Vector3 at, bool inAir = false)
        {
            if (exploded) return;
            exploded = true;
            float r = big ? owner.explosionRadius : owner.explosionRadius * owner.smallBlastScale;
            BrickFx.Explosion(at, r);
            BPJuice.AddTrauma(big ? 0.4f : 0.15f, at);
            int n = Physics.OverlapSphereNonAlloc(at, r, hits, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            Person.ClearHits();
            for (int i = 0; i < n; i++)
            {
                var col = hits[i];
                if (col.attachedRigidbody == Body) continue;
                Vector3 d = col.ClosestPoint(at) - at;
                float near = 1f - Mathf.Clamp01(d.magnitude / r);
                Vector3 push = (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.up) + Vector3.up * 0.6f;
                var p = Person.Of(col);
                if (p != null)
                {
                    if (!Person.FirstHit(p)) continue;   // a fallen person has 9 colliders: count once
                    if (big && d.magnitude < owner.killRadius) p.Die("explosion");
                    else
                    {
                        p.Damage(owner.explosionDamage * near, "explosion");
                        if (p.Alive) p.Swept(push.normalized * owner.explosionPush * near);
                    }
                    continue;
                }
                var b = col.GetComponent<Block>();
                if (b != null)
                {
                    owner.activator.DamageBlock(b, owner.hitDamage * near);
                    b.Ignite();
                    if (b.Body != null) b.Body.AddForce(push.normalized * owner.explosionPush * near, ForceMode.VelocityChange);
                }
            }
            if (big && !inAir) FireSpot.Create(at, r * 0.7f, 0f);   // burns until the end of the round (Wong, 2026-11-25)
            Destroy(gameObject);
        }

        void Update()
        {
            if (landedAt < 0f)
            {
                if (Time.time >= nextTrail)   // smoke trail while flying
                {
                    nextTrail = Time.time + (big ? 0.05f : 0.09f);
                    BrickFx.Smoke(transform.position, big ? 1f : 0.6f, 0.5f);
                }
                if (transform.position.y < -25f) Destroy(gameObject);
                return;
            }
            float k = Mathf.Clamp01((Time.time - landedAt) / owner.coolTime);
            if (Cooled) { if (k >= 1f || transform.position.y < -25f) Destroy(gameObject); return; }
            mpb.SetColor("_BaseColor", Color.Lerp(baseColor, new Color(0.15f, 0.12f, 0.11f), k));
            mpb.SetColor("_EmissionColor", Color.Lerp(emission, Color.black, k));
            mr.SetPropertyBlock(mpb);
            if (k >= 1f || transform.position.y < -25f) Destroy(gameObject);
        }
    }
}
