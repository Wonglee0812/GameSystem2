using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>One meteor: moves by itself (no rigidbody), checks what it passes with a sphere cast each step.</summary>
    public class Meteor : MonoBehaviour
    {
        MeteorShower owner;
        Vector3 velocity;
        float power, radius, scale = 1f;
        float age;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Meteors in the air (turrets aim at these).</summary>
        public static readonly List<Meteor> All = new List<Meteor>();
        public Vector3 Velocity => velocity;
        public float Radius => radius;
        public bool IsBig => scale > 1.01f;
        /// <summary>Hit by the Water Gun: still falls and hits, but sets nothing on fire (Wong, 2026-11-25).</summary>
        public bool Cooled { get; private set; }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Water Gun hit: no more fire, a grey rock with steam.</summary>
        public void Cool()
        {
            if (Cooled) return;
            Cooled = true;
            var mr = GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.32f));
                mpb.SetColor("_EmissionColor", Color.black);
                mr.SetPropertyBlock(mpb);
            }
            if (BPJuice.On) for (int i = 0; i < 6; i++) BrickFx.Emit(transform.position, Random.onUnitSphere * 2f + Vector3.up, 1f, 0.5f, new Color(0.9f, 0.95f, 1f), new Color(0.7f, 0.75f, 0.8f), 0f, -0.1f, 0.6f);
        }

        /// <summary>Cannon hit: a small meteor breaks into harmless chips; a big one splits into two small ones.</summary>
        public void HitByCannon(Vector3 shotVelocity)
        {
            Color rock = new Color(0.3f, 0.2f, 0.15f);
            if (!IsBig)
            {
                if (BPJuice.On) BrickFx.Break(transform.position, Vector3.one * radius * 1.6f, rock, 0.7f);
                Destroy(gameObject);
                return;
            }
            if (BPJuice.On) BrickFx.Break(transform.position, Vector3.one * radius, rock, 0.9f);
            Vector3 side = Vector3.Cross(velocity.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            float k = 0.5f;
            var clone = Instantiate(gameObject, transform.parent).GetComponent<Meteor>();
            clone.transform.localScale = transform.localScale * 0.6f;
            clone.Init(owner, velocity + side * 4f, power * k, radius * 0.6f, 1f);
            clone.Cooled = Cooled;
            owner.Adopt(clone);
            transform.localScale *= 0.6f;
            Init(owner, velocity - side * 4f, power * k, radius * 0.6f, 1f);
        }

        public void Init(MeteorShower o, Vector3 v, float pierce, float hitRadius, float blastScale)
        {
            owner = o; velocity = v; power = pierce; radius = hitRadius; scale = blastScale;
        }

        /// <summary>One step. Returns false when the meteor is gone.</summary>
        public bool Step(float dt)
        {
            age += dt;
            Vector3 p = transform.position;
            Vector3 move = velocity * dt;
            if (BPJuice.On && Cooled && Random.value < 0.4f)
                BrickFx.Emit(p, Random.insideUnitSphere, 0.8f, 0.4f, new Color(0.85f, 0.9f, 0.95f), new Color(0.6f, 0.65f, 0.7f), 0f, -0.1f, 0.5f);
            else if (BPJuice.On && Random.value < 0.8f)
            {
                BrickFx.Flame(p + Random.insideUnitSphere * radius * 0.5f, 0.5f * scale + radius * 0.4f);
                if (Random.value < 0.35f) BrickFx.Smoke(p, 0.6f * scale + radius * 0.5f, 0.5f);
            }
            int n = Physics.SphereCastNonAlloc(p, radius, velocity.normalized, hits, move.magnitude, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, 0, n, Comparer.I);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                var b = h.collider.GetComponent<Block>();
                if (b != null)
                {
                    if (b.Box != null && !b.Box.enabled) continue;
                    float cost = MeteorShower.Cost(b);
                    if (b.gadget != null) b.gadget.OnImpact(99f);   // a tank bursts, a market breaks
                    if (b == null) continue;
                    if (power >= cost)
                    {
                        power -= cost;
                        if (b.Box != null) b.Box.enabled = false;
                        BrickFx.Break(b, 1f);
                        Destroy(b.gameObject);
                        continue;
                    }
                    // stopped by this brick: it is worn and pushed, the meteor breaks apart on it
                    if (owner.activator != null) owner.activator.DamageBlock(b, owner.stopWear);
                    if (b.Body != null && !b.Body.isKinematic) b.Body.AddForce(velocity.normalized * 3f, ForceMode.VelocityChange);
                    BrickFx.Break(h.point, Vector3.one * radius * 1.5f, new Color(0.3f, 0.2f, 0.15f), 0.6f * scale);
                    BPJuice.AddTrauma(0.05f * scale, h.point);
                    Destroy(gameObject);
                    return false;
                }
                var person = Person.Of(h.collider);
                owner.Blast(h.point, person, scale, !Cooled);
                Destroy(gameObject);
                return false;
            }
            transform.position = p + move;
            transform.Rotate(Vector3.one * 200f * dt);
            if (age > 6f || transform.position.y < -25f) { Destroy(gameObject); return false; }
            return true;
        }

        class Comparer : IComparer<RaycastHit>
        {
            public static readonly Comparer I = new Comparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
