using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Hybrid ragdoll (Wong, 2026-11-25): a person walks with animation and the capsule,
    /// and only becomes a loose physics body when knocked over, fainted or dead. After a while
    /// the person gets up and blends back into the animation. Only fallen people cost physics time,
    /// which keeps about 20 people cheap enough for a WebGL build.</summary>
    public partial class Person
    {
        [Header("Ragdoll (hybrid)")]
        [Tooltip("On: a fallen person becomes a floppy 9-part ragdoll. Off: the old stiff toy tumble (for playtest A/B). Default on.")]
        public bool useRagdoll = true;
        [Tooltip("Time (s) to blend from the lying pose back to the animation when getting up. Default 0.35.")]
        public float getUpBlend = 0.35f;
        [Tooltip("Extra time (s) after the tumble time when a person gets up even if still sliding a little. Default 4.")]
        public float maxExtraDownTime = 4f;
        [Tooltip("Speed (m/s) of the hips under which a fallen person may get up. Default 0.7.")]
        public float getUpSpeed = 0.7f;
        [Tooltip("Angular damping of the ragdoll parts. Higher = less spinning, less floppy. Default 0.4.")]
        public float ragdollAngularDamping = 0.4f;
        [Tooltip("Minimum time (s) between two fall-damage hits while lying in ragdoll. Default 0.3.")]
        public float ragdollHitCooldown = 0.3f;

        /// <summary>True while the person is hidden inside a turret (Wong, 2026-11-25).</summary>
        public bool Hidden { get; private set; }

        /// <summary>The turret this person sits inside (null = none).</summary>
        public Turret SeatedIn { get; private set; }

        /// <summary>Climbs into a turret: hidden, no collider, carried along with the turret (Wong, 2026-11-25).
        /// Blasts near the turret still hurt the operator (they work by distance).</summary>
        public void EnterTurret(Turret t)
        {
            if (Ragdolled || !Alive) return;
            SeatedIn = t;
            SetHidden(true);
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            if (capsule != null) capsule.enabled = false;
            body.position = transform.position = t.InsidePoint;
        }

        /// <summary>Climbs out next to the turret (or is thrown out by a fall, death or a broken turret).</summary>
        public void ExitTurret()
        {
            if (SeatedIn == null) return;
            var t = SeatedIn;
            SeatedIn = null;
            SetHidden(false);
            if (Ragdolled) return;
            Vector3 p = t != null ? t.ExitPoint : transform.position;
            transform.position = p;
            body.position = p;
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            if (capsule != null) capsule.enabled = true;
        }

        /// <summary>Keeps a seated person inside the turret when the turret is pushed.</summary>
        void FollowTurret()
        {
            if (SeatedIn == null) return;
            if (SeatedIn.Block == null) { ExitTurret(); return; }
            body.MovePosition(SeatedIn.InsidePoint);
        }

        /// <summary>Hides or shows the person's model (the operator sits inside the turret).</summary>
        public void SetHidden(bool hide)
        {
            if (Hidden == hide) return;
            Hidden = hide;
            if (renderers != null) foreach (var r in renderers) if (r != null) r.enabled = !hide;
        }

        /// <summary>True while the person is a loose ragdoll.</summary>
        public bool Ragdolled { get; private set; }

        class PartSpec { public string bone, parent, tip; public float share, radius; public bool head, core, box; public Vector3 boxSize; public float twist, swing1, swing2; }

        // 9 parts: enough for a floppy TABS-like fall, about half of a full 18-bone ragdoll
        static readonly PartSpec[] Specs =
        {
            new PartSpec { bone = "Hips",         parent = null,          share = 0.20f, core = true, box = true, boxSize = new Vector3(0.34f, 0.32f, 0.22f) },
            new PartSpec { bone = "Chest",        parent = "Hips",        share = 0.22f, core = true, box = true, boxSize = new Vector3(0.36f, 0.34f, 0.24f), twist = 20f, swing1 = 30f, swing2 = 20f },
            new PartSpec { bone = "Head",         parent = "Chest",       share = 0.10f, core = true, head = true, radius = 0.22f, twist = 30f, swing1 = 35f, swing2 = 25f },
            new PartSpec { bone = "LeftArm",      parent = "Chest",       tip = "LeftHand",  share = 0.05f, radius = 0.07f, twist = 30f, swing1 = 75f, swing2 = 60f },
            new PartSpec { bone = "RightArm",     parent = "Chest",       tip = "RightHand", share = 0.05f, radius = 0.07f, twist = 30f, swing1 = 75f, swing2 = 60f },
            new PartSpec { bone = "LeftUpLeg",    parent = "Hips",        tip = "LeftLeg",   share = 0.12f, radius = 0.09f, twist = 15f, swing1 = 60f, swing2 = 30f },
            new PartSpec { bone = "RightUpLeg",   parent = "Hips",        tip = "RightLeg",  share = 0.12f, radius = 0.09f, twist = 15f, swing1 = 60f, swing2 = 30f },
            new PartSpec { bone = "LeftLeg",      parent = "LeftUpLeg",   tip = "LeftFoot",  share = 0.07f, radius = 0.08f, twist = 5f,  swing1 = 70f, swing2 = 10f },
            new PartSpec { bone = "RightLeg",     parent = "RightUpLeg",  tip = "RightFoot", share = 0.07f, radius = 0.08f, twist = 5f,  swing1 = 70f, swing2 = 10f },
        };

        RagdollPart[] parts;
        Transform model, hips;
        Vector3 modelLocalPos, modelLocalScale, hipsHeight;
        Quaternion modelLocalRot;
        CapsuleCollider capsule;
        bool jointsMade;
        float lastPartHit, blendUntil;
        Quaternion[] blendRot;
        Vector3 blendHips;
        static readonly RaycastHit[] rayHits = new RaycastHit[16];

        static readonly HashSet<Person> seenThisCheck = new HashSet<Person>();
        /// <summary>Call before an overlap loop that may find people.</summary>
        public static void ClearHits() { seenThisCheck.Clear(); }
        /// <summary>For overlap loops: true the first time a person shows up since ClearHits (a fallen person has 9 colliders).</summary>
        public static bool FirstHit(Person p) { return seenThisCheck.Add(p); }

        /// <summary>Finds the person a collider belongs to, also when it is a ragdoll part of a fallen person.</summary>
        public static Person Of(Component c)
        {
            if (c == null) return null;
            var p = c.GetComponentInParent<Person>();
            if (p != null) return p;
            var part = c.GetComponentInParent<RagdollPart>();
            return part != null ? part.Owner : null;
        }

        /// <summary>Builds the (disabled) colliders in the bind pose. Rigidbodies and joints come at the first fall.</summary>
        void BuildRagdoll()
        {
            capsule = GetComponent<CapsuleCollider>();
            if (anim == null) return;
            model = anim.transform.parent;               // Model (Animator sits on Model/Root)
            if (model == null || model == transform) return;
            modelLocalPos = model.localPosition; modelLocalRot = model.localRotation; modelLocalScale = model.localScale;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            if (!bones.TryGetValue("Hips", out hips)) return;
            hipsHeight = transform.InverseTransformPoint(hips.position);

            var list = new List<RagdollPart>();
            foreach (var s in Specs)
            {
                if (!bones.TryGetValue(s.bone, out var bone)) continue;
                Collider col;
                float lossy = Mathf.Max(1e-5f, bone.lossyScale.x);
                if (s.box)
                {
                    var bc = bone.gameObject.AddComponent<BoxCollider>();
                    // box from this bone up by its height (root-space size mapped into bone space)
                    Vector3 centreWorld = bone.position + transform.up * (s.boxSize.y * 0.5f - 0.05f);
                    bc.center = bone.InverseTransformPoint(centreWorld);
                    Vector3 x = bone.InverseTransformVector(transform.right * s.boxSize.x);
                    Vector3 y = bone.InverseTransformVector(transform.up * s.boxSize.y);
                    Vector3 z = bone.InverseTransformVector(transform.forward * s.boxSize.z);
                    bc.size = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                                          Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                                          Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
                    col = bc;
                }
                else if (s.head)
                {
                    var sc = bone.gameObject.AddComponent<SphereCollider>();
                    sc.center = bone.InverseTransformPoint(bone.position + transform.up * s.radius);
                    sc.radius = s.radius / lossy;
                    col = sc;
                }
                else
                {
                    Vector3 end = bones.TryGetValue(s.tip, out var tip) ? tip.position : bone.position - transform.up * 0.3f;
                    if (s.tip != null && s.tip.EndsWith("Foot")) end += (end - bone.position).normalized * 0.08f;   // to the sole
                    Vector3 a = bone.InverseTransformPoint(bone.position), b = bone.InverseTransformPoint(end);
                    Vector3 d = b - a;
                    int axis = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (Mathf.Abs(d.x) > Mathf.Abs(d.z) ? 0 : 2) : (Mathf.Abs(d.y) > Mathf.Abs(d.z) ? 1 : 2);
                    var cc = bone.gameObject.AddComponent<CapsuleCollider>();
                    cc.direction = axis;
                    cc.radius = s.radius / lossy;
                    cc.height = d.magnitude + cc.radius * 2f;
                    cc.center = (a + b) * 0.5f;
                    col = cc;
                }
                col.enabled = false;
                var part = bone.gameObject.AddComponent<RagdollPart>();
                part.Init(this, col, s.share, s.head, s.core, s.parent == null);
                list.Add(part);
            }
            parts = list.ToArray();
        }

        /// <summary>Adds rigidbodies and joints, in the pose of the moment (first fall only).</summary>
        void MakeJoints()
        {
            jointsMade = true;
            var byName = new Dictionary<string, RagdollPart>();
            foreach (var p in parts) byName[p.name] = p;
            foreach (var p in parts)
            {
                var rb = p.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.mass = Mathf.Max(0.5f, body.mass * p.Share);
                rb.linearDamping = 0.05f;
                rb.angularDamping = ragdollAngularDamping;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                p.SetBody(rb);
            }
            foreach (var s in Specs)
            {
                if (s.parent == null || !byName.TryGetValue(s.bone, out var p) || !byName.TryGetValue(s.parent, out var parent)) continue;
                var j = p.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent.Body;
                Vector3 along = s.tip != null && FindChild(p.transform, s.tip, out var tip) ? (tip.position - p.transform.position) : transform.up;
                j.axis = p.transform.InverseTransformDirection(along.normalized);
                Vector3 side = Vector3.Cross(along, transform.forward);
                if (side.sqrMagnitude < 0.01f) side = transform.right;
                j.swingAxis = p.transform.InverseTransformDirection(side.normalized);
                j.lowTwistLimit = new SoftJointLimit { limit = -s.twist };
                j.highTwistLimit = new SoftJointLimit { limit = s.twist };
                j.swing1Limit = new SoftJointLimit { limit = s.swing1 };
                j.swing2Limit = new SoftJointLimit { limit = s.swing2 };
                j.enableProjection = true;
                j.projectionDistance = 0.05f;
                j.projectionAngle = 30f;
                j.enableCollision = false;
            }
        }

        static bool FindChild(Transform t, string name, out Transform found)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) { found = c; return true; }
            found = null; return false;
        }

        /// <summary>Turns the person into a loose ragdoll that keeps the current speed.</summary>
        void GoRagdoll()
        {
            if (Ragdolled || parts == null || parts.Length == 0) return;
            SeatedIn = null;    // thrown out of the turret
            SetHidden(false);
            if (anim != null) anim.enabled = false;
            if (!jointsMade) MakeJoints();
            Vector3 v = body.isKinematic ? Vector3.zero : body.linearVelocity;
            Ragdolled = true;
            blendUntil = 0f;

            model.SetParent(null, true);                 // the root (capsule, bars, AI) follows the hips from now on
            capsule.enabled = false;
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            body.isKinematic = true;

            foreach (var p in parts) p.Col.enabled = true;
            for (int i = 0; i < parts.Length; i++)       // own parts never hit each other (reset each time colliders are enabled)
                for (int k = i + 1; k < parts.Length; k++) Physics.IgnoreCollision(parts[i].Col, parts[k].Col, true);
            foreach (var p in parts)
            {
                p.Body.isKinematic = false;
                p.Body.interpolation = RigidbodyInterpolation.Interpolate;
                p.Body.linearVelocity = v;
                p.Body.angularVelocity = Vector3.zero;
                p.Body.WakeUp();
            }
        }

        /// <summary>Pushes all parts by the same speed change (waves, blasts).</summary>
        void PushParts(Vector3 velocityChange)
        {
            foreach (var p in parts) p.Body.AddForce(velocityChange, ForceMode.VelocityChange);
        }

        void SpinParts(float strength)
        {
            foreach (var p in parts) if (p.IsCore && !p.IsHead) p.Body.AddTorque(Random.onUnitSphere * 2f * strength, ForceMode.VelocityChange);
        }

        Vector3 HipsVelocity => parts != null && parts.Length > 0 && parts[0].Body != null ? parts[0].Body.linearVelocity : Vector3.zero;

        /// <summary>Keeps the (kinematic) root under the hips, so health bars, AI checks and disasters see the right place.</summary>
        void FollowHips()
        {
            Vector3 target = hips.position - Vector3.up * (hipsHeight.y * transform.localScale.y);
            body.MovePosition(target);
        }

        /// <summary>Stands up when the body lies still on ground. Returns false if there is no ground under the hips.</summary>
        bool TryGetUp()
        {
            int n = Physics.RaycastNonAlloc(hips.position + Vector3.up * 0.3f, Vector3.down, rayHits, 3f, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 ground = Vector3.zero; bool found = false;
            for (int i = 0; i < n; i++)
            {
                var part = rayHits[i].collider.GetComponent<RagdollPart>();
                if (part != null && part.Owner == this) continue;
                if (rayHits[i].collider == capsule) continue;
                if (rayHits[i].distance < best) { best = rayHits[i].distance; ground = rayHits[i].point; found = true; }
            }
            if (!found) return false;

            // remember the lying pose to blend from
            if (blendRot == null || blendRot.Length != parts.Length) blendRot = new Quaternion[parts.Length];
            for (int i = 0; i < parts.Length; i++) blendRot[i] = parts[i].transform.rotation;
            blendHips = hips.position;

            Vector3 face = Vector3.zero;
            foreach (var p in parts) if (p.IsHead) face = p.transform.position - hips.position;
            face.y = 0f;
            Quaternion yaw = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face.normalized) : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            foreach (var p in parts)
            {
                p.Body.linearVelocity = Vector3.zero;
                p.Body.angularVelocity = Vector3.zero;
                p.Body.isKinematic = true;
                p.Body.interpolation = RigidbodyInterpolation.None;
                p.Col.enabled = false;
            }

            transform.SetPositionAndRotation(ground + Vector3.up * 0.05f, yaw);
            body.position = transform.position;
            body.rotation = yaw;
            model.SetParent(transform, false);
            model.localPosition = modelLocalPos; model.localRotation = modelLocalRot; model.localScale = modelLocalScale;

            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            capsule.enabled = true;
            Ragdolled = false;
            if (anim != null) anim.enabled = true;
            blendUntil = Time.time + getUpBlend;
            return true;
        }

        /// <summary>After getting up: slide from the lying pose into the animated pose (runs after the Animator).</summary>
        void LateUpdate()
        {
            if (Ragdolled || blendUntil <= 0f || parts == null) return;
            float t = 1f - (blendUntil - Time.time) / Mathf.Max(0.01f, getUpBlend);
            if (t >= 1f) { blendUntil = 0f; return; }
            t = t * t * (3f - 2f * t);
            Vector3 animHips = hips.position;
            for (int i = 0; i < parts.Length; i++) parts[i].transform.rotation = Quaternion.Slerp(blendRot[i], parts[i].transform.rotation, t);
            hips.position = Vector3.Lerp(blendHips, animHips, t);
        }

        /// <summary>A ragdoll part was hit: same rules as the capsule (moving bricks hurt, hard landings hurt).</summary>
        public void PartHit(RagdollPart part, Collision c)
        {
            if (Current == State.Dead || !Ragdolled) return;
            if (c.rigidbody != null && c.rigidbody.GetComponent<Hazard>() != null) return;
            var other = c.collider.GetComponentInParent<RagdollPart>();
            if (other != null && other.Owner == this) return;

            float impulse = c.impulse.magnitude;
            var block = c.rigidbody != null ? c.rigidbody.GetComponent<Block>() : null;
            if (block != null && c.relativeVelocity.magnitude >= 1.5f && c.rigidbody.linearVelocity.magnitude >= 1.5f)
            {
                float dmg = Mathf.Max(0f, impulse - hitMinImpulse) * damagePerImpulse * (part.IsHead ? 2f : 1f);
                if (dmg > 0f) Damage(dmg, part.IsHead ? "head hit" : "crushed");
                if (Current != State.Dead && part.IsHead && impulse > headFaintImpulse) Faint();
                return;
            }
            // a hard landing on ground or a still brick (only the trunk and head count)
            if (!part.IsCore || Time.time < lastPartHit + ragdollHitCooldown || c.contactCount == 0) return;
            float dv = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
            if (dv > fallHurtSpeed)
            {
                lastPartHit = Time.time;
                Damage((dv - fallHurtSpeed) * fallDamagePerSpeed, "fall");
            }
        }

        void OnDestroy()
        {
            // the model is not a child while lying: remove it with the person
            if (model != null && model.parent != transform) Destroy(model.gameObject);
        }
    }
}
