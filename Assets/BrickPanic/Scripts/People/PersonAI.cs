using UnityEngine;

namespace BrickPanic
{
    /// <summary>Smart AI (Wong, 2026-11-25): during a disaster each person looks for the best safe spot near them and
    /// runs there. Spots are scored with utility AI (Mark, 2009): safety for this disaster minus distance, crowding and
    /// danger. The safe place depends on the disaster: open ground (quake), high ground or cover behind a wall or
    /// sandbag (tsunami), a strong roof (volcano, lightning, meteor), far from the funnel (tornado), and always away from
    /// fire and lava. Moving there uses the old steering (Reynolds, 1999). Panic adds noise to the scores, so panicked
    /// people sometimes choose badly (Helbing et al., 2000).</summary>
    public partial class Person
    {
        [Header("Smart AI (utility, Wong 2026-11-25)")]
        [Tooltip("On: people look for the best safe spot during a disaster. Off: the old steering only (for playtest A/B). Default on.")]
        public bool smartAI = true;
        [Tooltip("Search radius (m) for safe spots. Set per type: kid 5, elder 6, adult 10, athlete 14. Default 10.")]
        public float searchRadius = 10f;
        [Tooltip("Weight of the spot's safety in the score. Default 1.")]
        public float safetyWeight = 1f;
        [Tooltip("Weight of the distance (0 at my feet, 1 at the search radius). Elders weigh distance 1.6x. Default 0.6.")]
        public float distanceWeight = 0.6f;
        [Tooltip("Score lost per person above the cell's capacity. Default 0.4.")]
        public float crowdWeight = 0.4f;
        [Tooltip("Weight of fire and lava danger in a cell. Default 1.2.")]
        public float dangerWeight = 1.2f;
        [Tooltip("Bonus for the spot already chosen, so people do not switch back and forth. Default 0.15.")]
        public float keepBonus = 0.15f;
        [Tooltip("Random noise added to scores at full panic (0-1). Default 0.35.")]
        public float panicNoise = 0.35f;
        [Tooltip("Seconds between two choices of a spot. Default 1.")]
        public float decideEvery = 1f;
        [Tooltip("Distance (m) at which a person counts as arrived and stays. Default 0.7.")]
        public float arriveDistance = 0.7f;
        [Tooltip("Seconds without getting 0.4 m closer before the spot is dropped as blocked. Default 3.")]
        public float stuckTime = 3f;
        [Tooltip("A spot must be at least this safe (0-1) to run to it. With no such spot (no roofs at all) people run around in panic as before, instead of standing still in the open. Default 0.15.")]
        public float minUsefulSafety = 0.15f;
        [Tooltip("Kids follow an adult or athlete within this distance (m). Default 6.")]
        public float followRadius = 6f;
        [Tooltip("Score of sitting at a turret, before distance (compared with the best shelter, which scores at most about 1.2). Kids never operate. Default 5 = a free turret in reach always comes first (Wong, 2026-11-25).")]
        public float operateWeight = 5f;
        [Tooltip("Elders only go to a turret closer than this (m). Default 6 (= the elder's search radius).")]
        public float elderOperateDistance = 6f;

        /// <summary>The turret this person runs to or sits at (null = none).</summary>
        public Turret OperatingTurret { get; private set; }

        /// <summary>True while this person has a chosen safe spot (cell of the SafetyMap).</summary>
        public bool HasSafeTarget { get; private set; }
        public Vector2Int SafeTarget { get; private set; }
        /// <summary>True when standing on the chosen spot.</summary>
        public bool AtSafeSpot { get; private set; }

        float nextDecide, stuckCheckAt, stuckDist;
        Vector2Int blocked; float blockedUntil;

        bool SmartActive(float intensity)
        {
            if (!smartAI || Calm || intensity <= 0f) return false;
            var map = SafetyMap.Get();
            return map.Current != SafetyMap.Mode.None && map.Size > 0;
        }

        void DropSafeTarget()
        {
            HasSafeTarget = false; AtSafeSpot = false;
            if (OperatingTurret != null) { OperatingTurret.Leave(this); OperatingTurret = null; }
        }

        /// <summary>Picks a new spot or turret when it is time. Returns true when the person has a goal
        /// (a safe spot, a turret, or sits in one). False = no useful safe place: the old panic steering is used.</summary>
        bool SmartHasGoal(Vector3 pos)
        {
            if (Time.time >= nextDecide)
            {
                nextDecide = Time.time + decideEvery * Random.Range(0.85f, 1.15f);
                Decide(pos, SafetyMap.Instance);
            }
            if (OperatingTurret != null && OperatingTurret.Block == null) DropSafeTarget();
            return HasSafeTarget || OperatingTurret != null || SeatedIn != null;
        }

        /// <summary>Direction to the chosen safe spot or turret (zero when arrived).</summary>
        Vector3 SmartSteer(Vector3 pos, Vector3 flee)
        {
            var map = SafetyMap.Instance;
            if (!HasSafeTarget && OperatingTurret == null && SeatedIn == null) return flee * fleeWeight;

            if (SeatedIn != null) { AtSafeSpot = true; return Vector3.zero; }   // inside the turret
            Vector3 goal = OperatingTurret != null ? OperatingTurret.BasePoint : map.StandPoint(SafeTarget.x, SafeTarget.y);
            Vector3 to = Flat(goal - pos);
            float dist = to.magnitude;
            // a turret only has to be reached, not a seat: next to it (any side, a step up or down is fine) the person climbs in
            if (OperatingTurret != null && OperatingTurret.CanBoardFrom(pos))
            {
                if (!OperatingTurret.Sit(this)) { DropSafeTarget(); nextDecide = 0f; }   // taken: choose again
                AtSafeSpot = true;
                return Vector3.zero;
            }
            if (OperatingTurret == null && dist < arriveDistance)
            {
                AtSafeSpot = true;
                stuckCheckAt = Time.time + stuckTime; stuckDist = dist;
                return flee * fleeWeight * 0.3f;          // stay, only dodge things that fall on me
            }
            AtSafeSpot = false;
            if (Time.time >= stuckCheckAt)
            {
                if (stuckDist - dist < 0.4f && stuckCheckAt > 0f)
                {
                    blocked = SafeTarget; blockedUntil = Time.time + 6f;   // cannot get there: try another spot
                    DropSafeTarget();
                    nextDecide = 0f;
                }
                stuckCheckAt = Time.time + stuckTime; stuckDist = dist;
            }
            return to / dist + flee * fleeWeight * 0.4f;
        }

        void Decide(Vector3 pos, SafetyMap map)
        {
            if (!map.CellOf(pos, out int ci, out int cj)) { DropSafeTarget(); return; }

            // kids follow a grown-up who knows where to go
            if (Type == Kind.Kid)
            {
                Person lead = null; float best = followRadius * followRadius;
                foreach (var p in All)
                {
                    if (p == this || p == null || !p.Alive || !p.HasSafeTarget || (p.Type != Kind.Adult && p.Type != Kind.Athlete)) continue;
                    float d = (p.transform.position - pos).sqrMagnitude;
                    if (d < best) { best = d; lead = p; }
                }
                if (lead != null) { SetTarget(lead.SafeTarget); return; }
            }

            float cm = map.CellMetres;
            int r = Mathf.CeilToInt(searchRadius / cm);
            bool tsunami = map.Current == SafetyMap.Mode.Tsunami;
            if (tsunami)
            {
                float jumpHeight = jumpSpeed * jumpSpeed / (2f * Mathf.Abs(Physics.gravity.y));
                map.ComputeReach(ci, cj, r, jumpHeight * 0.85f);   // only spots I can climb to (athletes climb two bricks)
            }
            float distW = distanceWeight * (Type == Kind.Elder ? 1.6f : 1f);
            float noise = panicNoise * PanicLevel;
            float bestScore = float.MinValue, bestSafety = 0f; Vector2Int bestCell = new Vector2Int(-1, -1);
            for (int i = ci - r; i <= ci + r; i++)
                for (int j = cj - r; j <= cj + r; j++)
                {
                    if (!map.Valid(i, j)) continue;
                    if (tsunami && !map.Reachable(i, j)) continue;
                    var cell = new Vector2Int(i, j);
                    if (cell == blocked && Time.time < blockedUntil) continue;
                    Vector3 c = map.CellCentre(i, j);
                    float d = new Vector2(c.x - pos.x, c.z - pos.z).magnitude;
                    if (d > searchRadius) continue;
                    bool mine = HasSafeTarget && cell == SafeTarget;
                    int others = map.Claims(i, j) - (mine ? 1 : 0);
                    float safety = map.Safety(i, j);
                    float score = safetyWeight * safety
                                - distW * (d / searchRadius)
                                - crowdWeight * Mathf.Max(0, others - map.capacity + 1)
                                - dangerWeight * map.Danger(i, j)
                                + (mine ? keepBonus : 0f)
                                + (noise > 0f ? Random.Range(-noise, noise) : 0f);
                    if (score > bestScore) { bestScore = score; bestCell = cell; bestSafety = safety; }
                }
            // a turret to operate (not kids): better than the best shelter?
            Turret turret = Type == Kind.Kid ? null : BestTurret(pos, distW, ref bestScore);
            if (turret != null)
            {
                if (OperatingTurret != turret)
                {
                    DropSafeTarget();
                    var old = turret.Claimant;
                    if (old != null && old != this) old.LoseTurret(turret);   // I am closer: the other one chooses again
                    OperatingTurret = turret;
                    turret.Claimant = this;
                    stuckCheckAt = Time.time + stuckTime; stuckDist = float.MaxValue;
                }
                HasSafeTarget = false;
                return;
            }
            if (OperatingTurret != null) { OperatingTurret.Leave(this); OperatingTurret = null; }
            // no spot that is really safe (for example no roofs at all): do not stand still in the open
            if (bestCell.x < 0 || bestSafety < minUsefulSafety) { DropSafeTarget(); return; }
            SetTarget(bestCell);
        }

        /// <summary>The best free, working turret within reach whose score beats the given score (or null).
        /// A turret is only worth it while something flies (volcano, meteors) or, for the water gun, while fire burns.</summary>
        Turret BestTurret(Vector3 pos, float distW, ref float scoreToBeat)
        {
            var map = SafetyMap.Instance;
            bool flying = map.Current == SafetyMap.Mode.Roof;
            Turret best = null;
            foreach (var t in Turret.All)
            {
                if (t == null || t.Block == null || t.RoofBlocked) continue;
                if (t.Operator != null && t.Operator != this && t.Manned) continue;
                if (!flying && !(t.IsWater && FireSpot.All.Count > 0)) continue;
                float d = Flat(t.BasePoint - pos).magnitude;
                // someone else is on the way: only take over when I am clearly closer
                var c = t.Claimant;
                if (c != null && c != this && c.Alive && !c.Ragdolled && Flat(t.BasePoint - c.transform.position).magnitude <= d + 1f) continue;
                if (d > searchRadius || (Type == Kind.Elder && d > elderOperateDistance)) continue;
                float score = operateWeight - distW * (d / searchRadius) + (t == OperatingTurret ? keepBonus : 0f);
                if (score > scoreToBeat) { scoreToBeat = score; best = t; }
            }
            return best;
        }

        void SetTarget(Vector2Int cell)
        {
            if (!HasSafeTarget || cell != SafeTarget) { stuckCheckAt = Time.time + stuckTime; stuckDist = float.MaxValue; AtSafeSpot = false; }
            SafeTarget = cell;
            HasSafeTarget = true;
        }

        /// <summary>Someone closer took over my turret: choose again at once.</summary>
        void LoseTurret(Turret t)
        {
            if (OperatingTurret != t) return;
            OperatingTurret = null;
            AtSafeSpot = false;
            nextDecide = 0f;
        }

        /// <summary>Search radius per type (plan section 6).</summary>
        void SetSearchRadius(Kind kind)
        {
            switch (kind)
            {
                case Kind.Kid: searchRadius = 5f; break;
                case Kind.Elder: searchRadius = 6f; break;
                case Kind.Athlete: searchRadius = 14f; break;
                default: searchRadius = 10f; break;
            }
        }
    }
}
