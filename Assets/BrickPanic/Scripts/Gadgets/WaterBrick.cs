using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>A see-through Lego plate of water from a burst water tank (Lego look like every other effect) (Wong, 2026-11-25: the tank just vanished, the water
    /// must stay and keep the area wet). It is thrown out, lands and slides downhill like the lava and the tsunami
    /// (one rigidbody per brick, gravity on). While it lies there it puts out fire near it, stops new fire there, and lava
    /// that touches it turns to stone. It dries up at the end of the round (or after maxLife).</summary>
    public class WaterBrick : MonoBehaviour
    {
        /// <summary>Radius in metres around one water brick that is wet (no fire, lava turns to stone). Default 1.6.</summary>
        public static float WetRadius = 1.6f;
        /// <summary>Seconds a water brick lasts when the round does not end first. Default 40.</summary>
        public static float MaxLife = 40f;

        public static readonly List<WaterBrick> All = new List<WaterBrick>();

        Rigidbody body;
        float age, nextSoak;
        bool landed, drying;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Throws one water brick from c with this velocity.</summary>
        public static WaterBrick Throw(Vector3 c, Vector3 velocity, Material look, Mesh mesh = null, float scale = 1f)
        {
            var go = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : MapGenerator.BoxMesh();
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = c;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0, 4) * 90f + Random.Range(-15f, 15f), 0f);
            go.transform.localScale = mesh != null ? Vector3.one * scale : new Vector3(0.9f, 0.14f, 0.9f);
            var box = go.AddComponent<BoxCollider>();   // fits the mesh
            box.sharedMaterial = Slippery;
            var w = go.AddComponent<WaterBrick>();
            w.body = go.AddComponent<Rigidbody>();
            w.body.mass = 0.6f;
            w.body.linearDamping = 0.8f;
            w.body.angularDamping = 5f;
            w.body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;   // stays flat like a puddle
            w.body.linearVelocity = velocity;
            return w;
        }

        static PhysicsMaterial slippery;
        static PhysicsMaterial Slippery => slippery != null ? slippery : slippery = new PhysicsMaterial("PM_Water")
        {
            dynamicFriction = 0.05f, staticFriction = 0.05f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum
        };

        void FixedUpdate()
        {
            age += Time.fixedDeltaTime;
            if (transform.position.y < -25f) { Destroy(gameObject); return; }
            if (!drying && age > MaxLife) { drying = true; }
            if (drying)
            {
                transform.localScale = Vector3.MoveTowards(transform.localScale, new Vector3(transform.localScale.x, 0f, transform.localScale.z), Time.fixedDeltaTime * 0.1f);
                if (transform.localScale.y <= 0.01f) { Destroy(gameObject); return; }
            }
            if (age < nextSoak) return;
            nextSoak = age + 0.4f;
            WaterTank.Soak(transform.position, WetRadius);
        }

        void OnCollisionEnter(Collision c)
        {
            if (!landed && BPJuice.On && c.relativeVelocity.magnitude > 2f)
            {
                landed = true;
                Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
                Color w = new Color(0.55f, 0.8f, 1f, 0.9f), end = new Color(0.8f, 0.92f, 1f, 0f);
                for (int i = 0; i < 4; i++)
                    BrickFx.Emit(p, (Random.onUnitSphere + Vector3.up * 1.5f) * 1.5f, 0.45f, 0.18f, w, end, 0f, 1f, 0.5f);
            }
        }

        /// <summary>True when a water brick lies within WetRadius of this point (no fire can start there).</summary>
        public static bool Wet(Vector3 at)
        {
            float r2 = WetRadius * WetRadius;
            foreach (var w in All) if (w != null && (w.transform.position - at).sqrMagnitude < r2) return true;
            return false;
        }

        /// <summary>End of the round: the water dries up (shrinks away).</summary>
        public static void DryAll()
        {
            foreach (var w in All) if (w != null) { w.drying = true; }
        }
    }
}
