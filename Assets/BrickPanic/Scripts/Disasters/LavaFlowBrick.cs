using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>One brick of a lava flow (volcano from level 3, Wong 2026-11-25). Built like the tsunami: a rigidbody per
    /// brick, gravity on, plus a small push away from the crater, so the lava runs down the cone and spreads over the land
    /// by itself. Hot lava sets wood and plastic on fire, pushes light bricks and burns people. Stone and steel stop it.
    /// After its life it cools down and breaks apart. Water from a tank turns it into a stone brick that stays on the map.</summary>
    public class LavaFlowBrick : MonoBehaviour
    {
        public static readonly List<LavaFlowBrick> All = new List<LavaFlowBrick>();

        Eruption owner;
        Rigidbody body;
        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        Vector3 centre;
        float age, life, fireTimer = 1f;
        bool cooled;
        readonly HashSet<Object> touched = new HashSet<Object>();

        public bool Hot => !cooled;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Init(Eruption e, Vector3 velocity, float lifeSeconds, float mass)
        {
            owner = e;
            centre = e.map.CraterCentre;
            life = lifeSeconds;
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.linearDamping = 0.4f;
            body.angularDamping = 2f;
            body.linearVelocity = velocity;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            mr = GetComponent<MeshRenderer>();
            mpb = new MaterialPropertyBlock();
        }

        void FixedUpdate()
        {
            age += Time.fixedDeltaTime;
            if (transform.position.y < -25f) { Destroy(gameObject); return; }
            if (cooled) return;
            if (age > life) { Cool(); return; }
            // drive: away from the crater, up to flowSpeed (sideways and up-down are left to physics)
            Vector3 out_ = transform.position - centre; out_.y = 0f;
            if (out_.sqrMagnitude < 0.01f) out_ = Random.insideUnitSphere;
            out_.y = 0f;
            out_.Normalize();
            Vector3 v = body.linearVelocity;
            if (Vector3.Dot(v, out_) < owner.flowSpeed) body.AddForce(out_ * owner.flowPush, ForceMode.Acceleration);
            if (Random.value < 0.03f) BrickFx.Flame(transform.position + Vector3.up * 0.3f, 0.35f);
            // the land it runs over catches fire (merged with fires close by)
            fireTimer -= Time.fixedDeltaTime;
            if (fireTimer <= 0f) { fireTimer = 1.5f; FireSpot.Create(transform.position - Vector3.up * 0.2f, 1.1f, 0f); }
        }

        void OnCollisionEnter(Collision c)
        {
            if (cooled) return;
            var block = c.collider.GetComponent<Block>();
            if (block != null)
            {
                if (!touched.Add(block)) return;
                block.Ignite();
                if (owner.activator != null) owner.activator.DamageBlock(block, owner.flowHitDamage);
                return;
            }
            var person = Person.Of(c.collider);
            if (person != null && touched.Add(person)) person.Damage(owner.flowPersonDamage, "lava");
        }

        /// <summary>End of its life: dark, still, then it breaks apart a moment later.</summary>
        void Cool()
        {
            cooled = true;
            mpb.SetColor("_BaseColor", new Color(0.16f, 0.13f, 0.12f));
            mpb.SetColor("_EmissionColor", Color.black);
            mr.SetPropertyBlock(mpb);
            Invoke(nameof(Crumble), owner.coolTime);
        }

        void Crumble()
        {
            BrickFx.Break(transform.position, transform.lossyScale, new Color(0.16f, 0.13f, 0.12f), 0.5f);
            Destroy(gameObject);
        }

        /// <summary>Water burst: every lava brick in the radius turns into a stone brick that stays on the map
        /// (a lava rock the player can sell). Returns how many turned.</summary>
        public static int ToStone(Vector3 c, float radius, ShapeDef shape, MaterialDef stone)
        {
            int n = 0;
            float r2 = radius * radius;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var l = All[i];
                if (l == null || (l.transform.position - c).sqrMagnitude > r2) continue;
                if (shape != null && stone != null)
                {
                    Vector3 p = l.transform.position - Vector3.up * BrickGrid.BrickHeight * 0.5f;
                    p.y = Mathf.Round(p.y / BrickGrid.PlateHeight) * BrickGrid.PlateHeight;
                    var b = BlockFactory.Create(shape, stone, p, Random.Range(0, 4), null, new Color(0.3f, 0.28f, 0.3f));
                    b.name = "Lava Rock";
                }
                BrickFx.Smoke(l.transform.position + Vector3.up * 0.4f, 1.2f, 2f);
                Destroy(l.gameObject);
                n++;
            }
            return n;
        }
    }
}
