using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Turret gadget (Wong, 2026-11-25): a Cannon or a Water Gun that shoots flying dangers (meteors, lava bombs).
    /// It only works with a person in the seat (the AI sends the closest free adult, elder or athlete; kids never).
    /// Cannon: breaks small meteors, splits big ones, blows lava bombs up in the air. Water Gun: cools meteors (no fire)
    /// and turns lava bombs into stone; with nothing in the air it puts out fire in range.
    /// Limits against a dominant strategy (Adams, 2014): range, turn speed, overheat, an operator in the open,
    /// and a roof right above the turret blocks the shot. The player can click any turret during a disaster and steer it, with or without a person inside (TurretControl).</summary>
    public class Turret : Gadget
    {
        [Tooltip("Range in metres from the turret head. Default 12.")]
        public float range = 12f;
        [Tooltip("Turn speed of the head and barrel in degrees per second (Wong, 2026-11-25). Default 180.")]
        public float turnSpeed = 180f;
        [Tooltip("Seconds between two shots. Copied from the GadgetDef asset when placed.")]
        public float fireInterval = 0.25f;
        [Tooltip("Shot speed in m/s. Set per gun: cannon 45, water 28.")]
        public float shotSpeed = 45f;
        [Tooltip("Heat added per shot (1 = overheated). Set per gun: cannon 0.07, water 0.025.")]
        public float heatPerShot = 0.07f;
        [Tooltip("Heat lost per second. Default 0.3.")]
        public float coolPerSecond = 0.3f;
        [Tooltip("After overheating, the gun shoots again below this heat. Default 0.35.")]
        public float resumeHeat = 0.35f;
        [Tooltip("The gun only shoots when it points within this angle (degrees) of the aim point. Default 5.")]
        public float aimTolerance = 5f;
        [Tooltip("Distance (m) between the turret and its seat, where the operator stands. Default 1.0.")]
        public float seatDistance = 1f;

        public static readonly List<Turret> All = new List<Turret>();

        public bool IsWater { get; private set; }
        /// <summary>The person sitting at the turret (null when empty).</summary>
        public Person Operator { get; private set; }
        /// <summary>The person on the way to the seat (AI claim), so two people do not run to the same turret.</summary>
        public Person Claimant { get; set; }
        public float Heat { get; private set; }
        public bool Overheated { get; private set; }
        public bool RoofBlocked { get; private set; }
        /// <summary>True while the player steers this turret.</summary>
        public bool PlayerControlled { get; set; }
        /// <summary>Aim angles set by the player (degrees).</summary>
        public float ManualYaw { get; set; }
        public float ManualPitch { get; set; }

        Transform head, barrel, muzzle;
        Vector3 barrelBase;
        float recoil;
        float yaw, pitch, nextShot, nextRoofCheck, nextTarget;
        Vector3 aimPoint; bool hasAim;
        Vector3 seatDir;

        public bool Manned => Operator != null && Operator.Alive && !Operator.Ragdolled && Operator.SeatedIn == this;

        [Tooltip("A person climbs in when closer than this (m, on the ground plane) to the turret's centre. Default 1.8.")]
        public float boardDistance = 1.8f;
        [Tooltip("Largest height difference (m) between the person and the turret's base for climbing in. Default 2.5.")]
        public float boardHeight = 2.5f;

        /// <summary>Centre of the turret's base (where people run to).</summary>
        public Vector3 BasePoint
        {
            get
            {
                if (Block == null || Block.Box == null) return transform.position;
                var b = Block.Box.bounds;
                return new Vector3(b.center.x, b.min.y, b.center.z);
            }
        }

        /// <summary>Where a seated (hidden) operator is kept: on top of the base, inside the head.</summary>
        public Vector3 InsidePoint
        {
            get
            {
                if (Block == null || Block.Box == null) return transform.position;
                var b = Block.Box.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }
        }

        /// <summary>Where the operator climbs out: on the ground behind the turret, or on top of it if there is no ground.</summary>
        public Vector3 ExitPoint
        {
            get
            {
                Vector3 s = SeatPoint;
                foreach (var h in Physics.RaycastAll(s + Vector3.up * 2.5f, Vector3.down, 6f, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(transform) && Person.Of(h.collider) == null) return h.point + Vector3.up * 0.05f;
                return InsidePoint + Vector3.up * 0.1f;
            }
        }

        /// <summary>True when a person standing here is close enough to climb in.</summary>
        public bool CanBoardFrom(Vector3 pos)
        {
            Vector3 b = BasePoint;
            return Flat(pos - b).magnitude < boardDistance && Mathf.Abs(pos.y - b.y) < boardHeight;
        }
        /// <summary>Can shoot: an operator inside, or the player steering it (Wong, 2026-11-25: no person needed then).</summary>
        public bool Working => Block != null && (Manned || PlayerControlled) && !RoofBlocked;
        public Vector3 HeadPosition => head != null ? head.position : transform.position;
        public Vector3 Muzzle => muzzle != null ? muzzle.position : HeadPosition;
        public Vector3 AimForward => head != null ? Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward : transform.forward;
        public float Yaw => yaw;
        public float Pitch => pitch;

        /// <summary>Where the operator stands: behind the turret, on its ground.</summary>
        public Vector3 SeatPoint
        {
            get
            {
                Vector3 c = Block != null && Block.Box != null ? Block.Box.bounds.center : transform.position;
                float y = Block != null && Block.Box != null ? Block.Box.bounds.min.y : transform.position.y;
                Vector3 p = c + seatDir * seatDistance;
                p.y = y;
                return p;
            }
        }

        void OnEnable() { All.Add(this); }
        void OnDisable()
        {
            All.Remove(this);
            if (Operator != null) { var p = Operator; Operator = null; p.ExitTurret(); }   // the turret broke: the operator falls out
            if (TurretControl.Active == this) TurretControl.Release();
        }

        protected override void Setup()
        {
            IsWater = Def.kind == GadgetDef.Kind.WaterGun;
            // all gun numbers come from the gadget asset (GAD_Cannon, GAD_WaterGun), so they can be tuned in the Inspector
            fireInterval = Mathf.Max(0.01f, Def.fireInterval); shotSpeed = Def.shotSpeed; heatPerShot = Def.heatPerShot;
            coolPerSecond = Def.coolPerSecond; range = Def.range; turnSpeed = Def.turnSpeed;
            seatDir = -Flat(transform.forward).normalized;
            if (seatDir.sqrMagnitude < 0.01f) seatDir = Vector3.back;
            yaw = Quaternion.LookRotation(-seatDir).eulerAngles.y;
            pitch = 10f;
            ManualYaw = yaw; ManualPitch = pitch;
            BuildModel();
            TurretControl.Ensure();
        }

        // ---------------- Lego model: a turning head and a barrel of round 1x1 bricks ----------------

        void BuildModel()
        {
            Mesh round = Def.effectMeshes != null && Def.effectMeshes.Length > 0 ? Def.effectMeshes[0] : null;
            Mesh body = Def.effectMeshes != null && Def.effectMeshes.Length > 1 ? Def.effectMeshes[1] : GetComponent<MeshFilter>().sharedMesh;
            if (round == null) round = body;
            Color headCol = IsWater ? new Color(0.95f, 0.95f, 0.97f) : new Color(0.45f, 0.46f, 0.5f);
            Color barrelCol = IsWater ? new Color(0.25f, 0.55f, 1f) : new Color(0.85f, 0.15f, 0.1f);
            Material headMat = Def.material.Tinted(headCol), barrelMat = Def.material.Tinted(barrelCol);

            float top = Block.shape != null ? Block.shape.Height * Def.heightScale : 0.6f;
            head = new GameObject("TurretHead").transform;
            head.SetParent(transform, false);
            head.localPosition = new Vector3(0f, top / Mathf.Max(0.01f, transform.localScale.y), 0f);
            head.localScale = new Vector3(1f / transform.localScale.x, 1f / transform.localScale.y, 1f / transform.localScale.z);

            var h = Part(head, body, headMat, new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(0.8f, 0.9f, 0.8f));
            barrel = new GameObject("Barrel").transform;
            barrel.SetParent(head, false);
            barrel.localPosition = new Vector3(0f, 0.32f, 0f);
            barrelBase = barrel.localPosition;
            // three round 1x1 bricks lying along the barrel (local +Z)
            for (int i = 0; i < 3; i++)
                Part(barrel, round, barrelMat, new Vector3(0f, 0f, 0.15f + i * 0.5f), Quaternion.Euler(90f, 0f, 0f), IsWater ? new Vector3(0.7f, 0.8f, 0.7f) : Vector3.one * 0.8f);
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(barrel, false);
            muzzle.localPosition = new Vector3(0f, 0f, 1.75f);
            ApplyAim();
        }

        static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject("Brick", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go.transform;
        }

        void ApplyAim()
        {
            if (head == null) return;
            head.rotation = Quaternion.Euler(0f, yaw, 0f);
            barrel.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
            barrel.localPosition = barrelBase + barrel.localRotation * new Vector3(0f, 0f, -recoil);   // kick back after a shot
        }

        // ---------------- seat ----------------

        /// <summary>Called by the operator when they reach the seat.</summary>
        /// <summary>Returns false when someone else already sits there.</summary>
        public bool Sit(Person p)
        {
            if (Operator != null && Operator != p && Operator.Alive && !Operator.Ragdolled) return false;
            if (Operator != p && BPJuice.On) BrickFx.Land(SeatPoint, 1f);   // a small puff: the person climbs in
            Operator = p;
            p.EnterTurret(this);   // the operator sits inside the turret, hidden (Wong, 2026-11-25)
            if (Claimant == p) Claimant = null;
            return true;
        }
        public void Leave(Person p)
        {
            if (Operator == p) { Operator = null; p.ExitTurret(); }
            if (Claimant == p) Claimant = null;
        }

        // ---------------- aiming and shooting ----------------

        void Update()
        {
            if (Block == null) return;
            float dt = Time.deltaTime;
            Heat = Mathf.Max(0f, Heat - coolPerSecond * dt);
            if (Overheated && Heat <= resumeHeat) Overheated = false;
            if (Operator != null && (!Operator.Alive || Operator.Ragdolled || Operator.SeatedIn != this)) Operator = null;
            if (recoil > 0f) { recoil = Mathf.MoveTowards(recoil, 0f, dt * (IsWater ? 1f : 2.2f)); ApplyAim(); }
            if (Claimant != null && (!Claimant.Alive)) Claimant = null;

            if (Time.time >= nextRoofCheck)
            {
                nextRoofCheck = Time.time + 0.5f;
                RoofBlocked = RoofAbove();
            }
            if (PlayerControlled)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, ManualYaw, turnSpeed * dt);
                pitch = Mathf.MoveTowards(pitch, ManualPitch, turnSpeed * dt);
                ApplyAim();
                return;   // TurretControl calls TryShoot
            }
            if (!Manned) { hasAim = false; return; }   // auto aim needs a person inside

            if (Time.time >= nextTarget) { nextTarget = Time.time + 0.15f; hasAim = PickTarget(out aimPoint); }
            if (!hasAim) return;
            Vector3 d = aimPoint - HeadPosition;
            float wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float wantPitch = Mathf.Clamp(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -20f, 85f);
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, turnSpeed * dt);
            pitch = Mathf.MoveTowards(pitch, wantPitch, turnSpeed * dt);
            ApplyAim();
            if (Vector3.Angle(AimForward, d) < aimTolerance) TryShoot();
        }

        /// <summary>Shoots one shot if the gun is ready. Returns true when it fired.</summary>
        public bool TryShoot()
        {
            if (!Working || Overheated || Time.time < nextShot) return false;
            nextShot = Time.time + fireInterval;
            Heat += heatPerShot;
            if (Heat >= 1f) { Heat = 1f; Overheated = true; }
            Vector3 dir = AimForward;
            if (IsWater) dir = (dir + Random.insideUnitSphere * 0.03f).normalized;
            TurretShots.Fire(this, Muzzle, dir * shotSpeed, IsWater);
            recoil = IsWater ? 0.06f : 0.3f;
            MuzzleFx(dir);
            return true;
        }

        /// <summary>Shot effect: cannon = flash, sparks in a cone and a smoke puff; water gun = a spray and mist.</summary>
        void MuzzleFx(Vector3 dir)
        {
            if (!BPJuice.On) return;
            Vector3 m = Muzzle;
            if (IsWater)
            {
                Color w = new Color(0.55f, 0.82f, 1f), end = new Color(0.9f, 0.97f, 1f);
                for (int i = 0; i < 3; i++)
                    BrickFx.Emit(m, (dir + Random.insideUnitSphere * 0.25f) * Random.Range(4f, 8f), Random.Range(0.25f, 0.4f), Random.Range(0.2f, 0.32f), w, end, 0f, 1f, 0.8f);
                if (Random.value < 0.3f) BrickFx.Emit(m, dir + Vector3.up * 0.5f, 0.7f, 0.5f, new Color(0.85f, 0.93f, 1f), end, 0f, -0.1f, 1.5f);
                return;
            }
            Color hot = new Color(1f, 0.85f, 0.35f), orange = new Color(1f, 0.45f, 0.1f);
            BrickFx.Emit(m, dir * 1.5f, 0.09f, 0.9f, Color.white, hot, 5f, 0f, 0f);                    // flash
            for (int i = 0; i < 7; i++)                                                                  // sparks in a cone
                BrickFx.Emit(m, (dir + Random.insideUnitSphere * 0.45f).normalized * Random.Range(6f, 11f), Random.Range(0.15f, 0.3f), Random.Range(0.15f, 0.25f), hot, orange, 3f, 0.6f, 0.5f);
            for (int i = 0; i < 3; i++)                                                                  // small smoke puff, pushed forward so it does not cover the player's view
                BrickFx.Emit(m + dir * 0.6f, dir * Random.Range(2f, 3.5f) + Random.insideUnitSphere * 0.5f + Vector3.up * 0.4f, Random.Range(0.4f, 0.7f), Random.Range(0.18f, 0.28f), new Color(0.62f, 0.62f, 0.65f), new Color(0.85f, 0.85f, 0.87f), 0f, -0.05f, 1.2f);
            BPJuice.AddTrauma(0.03f, m);
        }

        /// <summary>A brick right above the head blocks the shot (the barrel needs open sky, Wong, 2026-11-25).</summary>
        bool RoofAbove()
        {
            Vector3 from = HeadPosition + Vector3.up * 0.9f;
            var hits = Physics.RaycastAll(from, Vector3.up, 25f, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<Block>() != null) return true;
            }
            return false;
        }

        /// <summary>Picks the flying danger to shoot and where to aim (leads the shot). Threats that will land close to
        /// people come first. The water gun shoots fire on the ground when nothing flies.</summary>
        bool PickTarget(out Vector3 aim)
        {
            aim = Vector3.zero;
            Vector3 hp = HeadPosition;
            float best = float.MaxValue;
            bool found = false;
            foreach (var m in Meteor.All)
            {
                if (m == null || (IsWater && m.Cooled)) continue;
                if (Consider(m.transform.position, m.Velocity, 0f, hp, ref best, ref aim)) found = true;
            }
            foreach (var b in LavaBomb.All)
            {
                if (b == null || !b.InFlight || (IsWater && b.Cooled)) continue;
                if (Consider(b.transform.position, b.Velocity, b.GravityScale, hp, ref best, ref aim)) found = true;
            }
            if (found || !IsWater) return found;
            // water gun with nothing in the air: the closest fire in range
            float bestFire = range * range;
            foreach (var f in FireSpot.All)
            {
                if (f == null) continue;
                float d2 = (f.transform.position - hp).sqrMagnitude;
                if (d2 < bestFire) { bestFire = d2; aim = f.transform.position; found = true; }
            }
            foreach (var bl in Block.All)
            {
                if (bl == null || !bl.Burning) continue;
                float d2 = (bl.Centre - hp).sqrMagnitude;
                if (d2 < bestFire) { bestFire = d2; aim = bl.Centre; found = true; }
            }
            return found;
        }

        bool Consider(Vector3 pos, Vector3 vel, float gravityScale, Vector3 hp, ref float best, ref Vector3 aim)
        {
            // lead: where will it be when the shot gets there (two passes are enough)
            float t = Vector3.Distance(pos, hp) / shotSpeed;
            Vector3 g = Physics.gravity * gravityScale;
            Vector3 p = pos + vel * t + 0.5f * g * t * t;
            t = Vector3.Distance(p, hp) / shotSpeed;
            p = pos + vel * t + 0.5f * g * t * t;
            if ((p - hp).sqrMagnitude > range * range) return false;
            if (p.y < hp.y - 1f) return false;          // too low: already landing
            // priority: soonest to land, then close to people
            float land = vel.y < -0.1f ? (pos.y - hp.y) / -vel.y : 10f;
            float people = 10f;
            foreach (var q in Person.All)
                if (q != null && q.Alive) people = Mathf.Min(people, Flat(q.transform.position - pos).magnitude);
            float score = land + people * 0.1f;
            if (score >= best) return false;
            best = score; aim = p;
            return true;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public override string Status()
        {
            string who = Manned ? "Manned" : Claimant != null ? "Someone is on the way" : "Needs a person (not a kid)";
            string heat = Overheated ? "OVERHEATED" : $"heat {Heat * 100f:0}%";
            return $"{(IsWater ? "Cools lava bombs to stone, cools meteors, puts out fire." : "Breaks meteors, blows up lava bombs.")} Range {range:0} m. {who}, {heat}.{(RoofBlocked ? " A roof blocks the shot!" : "")} Click it during a disaster to steer.";
        }
    }
}
