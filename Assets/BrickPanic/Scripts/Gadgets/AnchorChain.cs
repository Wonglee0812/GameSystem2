using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Anchor chain (against tornado, tsunami and quake). One end sits on a brick; the other end is pinned to the
    /// ground or to another brick (Wong, 2026-11-25). It is a real physics rope (shared rule): a ConfigurableJoint with a
    /// distance limit, so it hangs loose and only pulls when it is tight; a soft spring at the limit takes the hard jerks.
    /// The ground end is fixed to the island's own body, so it moves with the ground in a quake (bug 2026-11-25: it was
    /// pinned to a point in the air and snapped in a level-1 quake). It holds a house down but does not make it stiff.
    /// It snaps above breakForce. Drawn as a row of small dark bricks.</summary>
    public class AnchorChain : MonoBehaviour
    {
        [Tooltip("Force in newtons that snaps the chain. Default 60000.")]
        public float breakForce = 60000f;
        [Tooltip("Spring of the chain when it is pulled tight (soft, so a jerk does not snap it at once). Default 6000.")]
        public float spring = 6000f;
        [Tooltip("Damping of that spring. Default 300.")]
        public float damper = 300f;
        [Tooltip("Number of links drawn. Default 12.")]
        public int links = 12;

        public static readonly List<AnchorChain> All = new List<AnchorChain>();

        Block block, other;
        Rigidbody ground;
        Vector3 localAttach, localEnd;   // end: in other's / ground's space, or world when neither
        float length;
        ConfigurableJoint joint;
        bool snapped, wasJoined, hadOther;
        readonly List<Transform> linkVis = new List<Transform>();
        Transform pin;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>World position of the far end.</summary>
        Vector3 EndWorld => other != null ? other.transform.TransformPoint(localEnd) : ground != null ? ground.transform.TransformPoint(localEnd) : localEnd;

        /// <summary>Adds a chain from a point on the block to a point on the ground or on another brick (both world).
        /// end = the brick at the far end (null for the ground); groundBody = the island's body (null when none).</summary>
        public static AnchorChain Create(Block b, Vector3 attachWorld, Block end, Rigidbody groundBody, Vector3 endWorld, Material look)
        {
            var c = b.gameObject.AddComponent<AnchorChain>();
            c.block = b;
            c.other = end;
            c.hadOther = end != null;
            c.ground = end == null ? groundBody : null;
            c.localAttach = b.transform.InverseTransformPoint(attachWorld);
            c.localEnd = end != null ? end.transform.InverseTransformPoint(endWorld) : c.ground != null ? c.ground.transform.InverseTransformPoint(endWorld) : endWorld;
            c.length = Vector3.Distance(attachWorld, endWorld) * 1.03f;
            var mesh = MapGenerator.BoxMesh();
            for (int i = 0; i < c.links; i++)
            {
                var go = new GameObject("ChainLink", typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = look;
                c.linkVis.Add(go.transform);
            }
            var p = new GameObject("ChainPin", typeof(MeshFilter), typeof(MeshRenderer));
            p.GetComponent<MeshFilter>().sharedMesh = mesh;
            p.GetComponent<MeshRenderer>().sharedMaterial = look;
            p.transform.SetParent(end != null ? end.transform : c.ground != null ? c.ground.transform : null, true);
            p.transform.position = endWorld + Vector3.up * 0.06f;
            p.transform.rotation = Quaternion.identity;
            p.transform.localScale = Vector3.one;
            p.transform.localScale = Vector3.Scale(new Vector3(0.3f, 0.12f, 0.3f), Inverse(p.transform.lossyScale));
            c.pin = p.transform;
            c.Draw();
            return c;
        }

        static Vector3 Inverse(Vector3 s) => new Vector3(1f / Mathf.Max(1e-4f, s.x), 1f / Mathf.Max(1e-4f, s.y), 1f / Mathf.Max(1e-4f, s.z));

        /// <summary>Called by PhysicsActivator when the disaster starts (the bricks now have a Rigidbody).</summary>
        public static void ActivateAll()
        {
            foreach (var c in All) if (c != null) c.Activate();
        }

        void Activate()
        {
            if (snapped || joint != null || block == null || block.Body == null) return;
            Rigidbody target = other != null ? other.Body : ground;
            if (other != null && target == null) return;   // the far brick has no body yet
            joint = gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = target;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = localAttach;
            joint.connectedAnchor = localEnd;   // in target space (world when target is null)
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.linearLimit = new SoftJointLimit { limit = length };
            joint.linearLimitSpring = new SoftJointLimitSpring { spring = spring, damper = damper };
            joint.breakForce = breakForce;
            joint.breakTorque = Mathf.Infinity;
            joint.enablePreprocessing = false;
            joint.enableCollision = true;
        }

        void LateUpdate()
        {
            if (!snapped)
            {
                bool farGone = hadOther && other == null;   // the brick at the far end was destroyed
                if (farGone || (joint == null && wasJoined && block != null && block.Body != null && !block.Body.isKinematic)) Snap();
            }
            wasJoined = joint != null;
            if (!snapped) Draw();
        }

        void Snap()
        {
            snapped = true;
            if (joint != null) Destroy(joint);
            Vector3 a = transform.TransformPoint(localAttach);
            BrickFx.Snap(a, new Color(0.25f, 0.25f, 0.28f), 1.2f);
            for (int i = 0; i < linkVis.Count; i++)
            {
                if (linkVis[i] == null) continue;
                BrickFx.Break(linkVis[i].position, Vector3.one * 0.15f, new Color(0.25f, 0.25f, 0.28f), 0.4f);
                Destroy(linkVis[i].gameObject);
            }
            linkVis.Clear();
        }

        /// <summary>Links along a hanging curve: the slack becomes sag.</summary>
        void Draw()
        {
            Vector3 a = transform.TransformPoint(localAttach), b = EndWorld;
            float straight = Vector3.Distance(a, b);
            float sag = Mathf.Sqrt(Mathf.Max(0f, length * length - straight * straight)) * 0.5f;
            int n = linkVis.Count;
            Vector3 prev = a;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n, t2 = (i + 1f) / n;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                Vector3 next = Vector3.Lerp(a, b, t2) + Vector3.down * (sag * 4f * t2 * (1f - t2));
                var tr = linkVis[i];
                if (tr == null) continue;
                tr.position = p;
                Vector3 dir = next - prev;
                if (dir.sqrMagnitude > 1e-6f) tr.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, i % 2 == 0 ? 0f : 90f);
                tr.localScale = new Vector3(0.09f, 0.09f, Mathf.Max(0.12f, length / n * 1.1f));
                prev = p;
            }
        }

        void OnDestroy()
        {
            foreach (var t in linkVis) if (t != null) Destroy(t.gameObject);
            if (pin != null) Destroy(pin.gameObject);
        }
    }
}
