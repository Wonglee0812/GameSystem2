using UnityEngine;

namespace BrickPanic
{
    /// <summary>Shared safety map for the people's AI (Wong, 2026-11-25). The island is split into cells of 2 x 2 studs.
    /// During a disaster the cells are refreshed a few at a time: ground and top height, roof and its material,
    /// cover behind a wall or sandbag, tall bricks close by, fire and lava close by, and how many people chose the cell.
    /// People score the cells around them with these values (utility AI, Mark, 2009). One shared map is much cheaper
    /// than every person casting its own rays. Created on demand, no scene setup needed.</summary>
    public class SafetyMap : MonoBehaviour
    {
        public enum Mode { None, Quake, Tsunami, Roof, Tornado }

        [Tooltip("Size of one AI cell in map cells (1 map cell = 1 m). Default 2.")]
        public int cellSize = 2;
        [Tooltip("Cells refreshed with raycasts per frame. The whole 32 x 32 map is new about every 8 frames. Default 128.")]
        public int cellsPerFrame = 128;
        [Tooltip("Time (s) between two passes that mark fire, lava, burning bricks, tall bricks and people's choices. Default 0.5.")]
        public float stampEvery = 0.5f;
        [Tooltip("People that fit in one cell before it counts as crowded. Default 2.")]
        public int capacity = 2;
        [Tooltip("Free height (m) a person needs to stand in a cell. Default 1.7.")]
        public float standHeight = 1.7f;
        [Tooltip("Earthquake: a brick whose top is this high (m) above the ground counts as tall and can fall on people. Default 1.2.")]
        public float tallHeight = 1.2f;
        [Tooltip("Earthquake: distance (m) to keep from tall bricks and trees. Default 2.5.")]
        public float tallRadius = 2.5f;
        [Tooltip("Tsunami: height (m) above the lowest ground that counts as fully safe. Default 2.4 (4 bricks).")]
        public float highGround = 2.4f;
        [Tooltip("Tsunami: distance (m) to a wall or sandbag on the wave side that still gives cover. Default 2.5.")]
        public float coverDistance = 2.5f;
        [Tooltip("Danger range (m) of a fire spot or lava brick. Default 3.")]
        public float hazardRadius = 3f;

        public static SafetyMap Instance { get; private set; }
        public static SafetyMap Get()
        {
            if (Instance == null) Instance = new GameObject("SafetyMap").AddComponent<SafetyMap>();
            return Instance;
        }

        public Mode Current { get; private set; }
        public bool FireDisaster { get; private set; }
        public Vector3 WaveDirection { get; private set; }
        public Vector3 TornadoCentre { get; private set; }
        public Vector3 TornadoTravel { get; private set; }
        public float TornadoRadius { get; private set; }
        public int Size => n;
        public float CellMetres => cellSize * MapGenerator.Cell;

        struct Cell
        {
            public bool valid, blocked, roofed, flatTop;
            public float ground, top, roof, cover, tall, danger;
            public int claims;
        }

        Cell[,] cells;
        int n, scan;
        float nextStamp, lowest;
        MapGenerator map;
        Earthquake quake; Tsunami tsunami; Eruption eruption; Tornado tornado; LightningStorm lightning; MeteorShower meteor;
        Vector3 lastTornado;
        static readonly RaycastHit[] rays = new RaycastHit[12];
        int[,] reach; int reachStamp;

        void Awake() { Instance = this; }

        void FindRefs()
        {
            if (map == null) map = FindFirstObjectByType<MapGenerator>();
            if (quake == null) quake = FindFirstObjectByType<Earthquake>();
            if (tsunami == null) tsunami = FindFirstObjectByType<Tsunami>();
            if (eruption == null) eruption = FindFirstObjectByType<Eruption>();
            if (tornado == null) tornado = FindFirstObjectByType<Tornado>();
            if (lightning == null) lightning = FindFirstObjectByType<LightningStorm>();
            if (meteor == null) meteor = FindFirstObjectByType<MeteorShower>();
        }

        void Update()
        {
            FindRefs();
            Mode m = Mode.None;
            FireDisaster = false;
            if (tsunami != null && tsunami.Running) { m = Mode.Tsunami; WaveDirection = tsunami.Direction; }
            else if (tornado != null && tornado.Running) m = Mode.Tornado;
            else if (quake != null && quake.Running) m = Mode.Quake;
            else if ((eruption != null && eruption.Running) || (lightning != null && lightning.Running) || (meteor != null && meteor.Running))
            {
                m = Mode.Roof;
                FireDisaster = (eruption != null && eruption.Running) || (lightning != null && lightning.Running);
            }
            if (m != Current) { Current = m; scan = 0; nextStamp = 0f; }
            if (m == Mode.None || map == null || map.Layers == null) return;

            if (m == Mode.Tornado)
            {
                Vector3 c = tornado.Centre;
                Vector3 v = c - lastTornado; v.y = 0f;
                if (v.sqrMagnitude > 0.0004f) TornadoTravel = v.normalized;
                lastTornado = c;
                TornadoCentre = c;
                TornadoRadius = tornado.radius;
            }

            int want = Mathf.Max(1, map.size / Mathf.Max(1, cellSize));
            if (cells == null || n != want) { n = want; cells = new Cell[n, n]; reach = new int[n, n]; scan = 0; }
            for (int k = 0; k < cellsPerFrame; k++)
            {
                int i = scan % n, j = (scan / n) % n;
                Refresh(i, j);
                scan = (scan + 1) % (n * n);
            }
            if (Time.time >= nextStamp) { nextStamp = Time.time + stampEvery; Stamp(); }
        }

        // ---------------- cell data ----------------

        public Vector3 CellCentre(int i, int j)
        {
            float half = map.size * 0.5f;
            return map.transform.position + new Vector3((i * cellSize + cellSize * 0.5f - half) * MapGenerator.Cell, 0f, (j * cellSize + cellSize * 0.5f - half) * MapGenerator.Cell);
        }

        public bool CellOf(Vector3 world, out int i, out int j)
        {
            i = j = -1;
            if (map == null || n == 0) return false;
            float half = map.size * 0.5f;
            Vector3 l = world - map.transform.position;
            i = Mathf.FloorToInt((l.x / MapGenerator.Cell + half) / cellSize);
            j = Mathf.FloorToInt((l.z / MapGenerator.Cell + half) / cellSize);
            return i >= 0 && j >= 0 && i < n && j < n;
        }

        void Refresh(int i, int j)
        {
            ref Cell c = ref cells[i, j];
            float g = float.MinValue;
            for (int a = 0; a < cellSize; a++)
                for (int b = 0; b < cellSize; b++)
                {
                    int mi = i * cellSize + a, mj = j * cellSize + b;
                    if (map.Inside(mi, mj)) g = Mathf.Max(g, map.TopY(mi, mj));
                }
            c.valid = g > float.MinValue;
            if (!c.valid) return;
            c.ground = g;
            Vector3 p = CellCentre(i, j);

            // roof or a brick in the way (ray up from knee height)
            c.blocked = false; c.roofed = false; c.roof = 0f;
            if (Nearest(new Vector3(p.x, g + 0.3f, p.z), Vector3.up, 30f, out var up))
            {
                if (up.distance < standHeight - 0.3f) c.blocked = true;
                else { c.roofed = true; c.roof = RoofStrength(up.collider.GetComponentInParent<Block>()); }
            }
            // top surface (for high ground)
            c.top = g; c.flatTop = true;
            if (Nearest(new Vector3(p.x, g + 40f, p.z), Vector3.down, 45f, out var down))
            {
                c.top = Mathf.Max(g, down.point.y);
                c.flatTop = down.normal.y > 0.7f;
            }
            // cover on the wave side
            c.cover = 0f;
            if (Current == Mode.Tsunami && Nearest(new Vector3(p.x, c.top + 0.35f, p.z), -WaveDirection, coverDistance, out var wall))
            {
                var blk = wall.collider.GetComponentInParent<Block>();
                if (blk != null) c.cover = blk.gadget is Sandbag ? 1f : 0.7f;
            }
        }

        /// <summary>Closest hit that is not a person, a hazard or a ragdoll part.</summary>
        static bool Nearest(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
        {
            int k = Physics.RaycastNonAlloc(from, dir, rays, dist, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore);
            best = default; float d = float.MaxValue; bool found = false;
            for (int i = 0; i < k; i++)
            {
                var col = rays[i].collider;
                if (rays[i].distance >= d) continue;
                if (col.GetComponentInParent<Person>() != null || col.GetComponent<RagdollPart>() != null) continue;
                if (col.attachedRigidbody != null && col.attachedRigidbody.GetComponent<Hazard>() != null) continue;
                d = rays[i].distance; best = rays[i]; found = true;
            }
            return found;
        }

        /// <summary>How well a roof protects (0-1). Follows the meteor pierce points (plastic 1, wood 1.5, stone 3, steel 4).
        /// Wood counts less in a fire disaster (volcano, lightning) because it burns.</summary>
        float RoofStrength(Block b)
        {
            if (b == null || b.material == null) return 0.5f;
            float s;
            switch (b.material.displayName)
            {
                case "Plastic": s = 0.25f; break;
                case "Wood": s = 0.375f; break;
                case "Stone": s = 0.75f; break;
                case "Steel": s = 1f; break;
                default: s = 0.4f; break;
            }
            if (FireDisaster && b.material.displayName == "Wood") s *= 0.6f;
            return s;
        }

        /// <summary>Marks fire, lava, burning bricks, tall bricks and counts people's choices.</summary>
        void Stamp()
        {
            lowest = float.MaxValue;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    cells[i, j].danger = 0f; cells[i, j].tall = 0f; cells[i, j].claims = 0;
                    if (cells[i, j].valid) lowest = Mathf.Min(lowest, cells[i, j].ground);
                }
            foreach (var f in FireSpot.All) if (f != null) Mark(f.transform.position, hazardRadius, 1f, false);
            foreach (var l in LavaFlowBrick.All) if (l != null) Mark(l.transform.position, hazardRadius * 0.8f, 1.5f, false);
            foreach (var b in Block.All)
            {
                if (b == null) continue;
                if (b.Burning) Mark(b.transform.position, 2f, 0.7f, false);
                if (Current == Mode.Quake && CellOf(b.transform.position, out int bi, out int bj) && cells[bi, bj].valid)
                {
                    var col = b.GetComponent<Collider>();
                    float topY = col != null ? col.bounds.max.y : b.transform.position.y;
                    if (topY - cells[bi, bj].ground > tallHeight) Mark(b.transform.position, tallRadius, 1f, true);
                }
            }
            foreach (var p in Person.All)
                if (p != null && p.Alive && p.HasSafeTarget && In(p.SafeTarget.x, p.SafeTarget.y)) cells[p.SafeTarget.x, p.SafeTarget.y].claims++;
        }

        void Mark(Vector3 at, float radius, float amount, bool tall)
        {
            if (!CellOf(at, out int ci, out int cj)) return;
            float cm = CellMetres;
            int r = Mathf.CeilToInt(radius / cm);
            for (int i = ci - r; i <= ci + r; i++)
                for (int j = cj - r; j <= cj + r; j++)
                {
                    if (!In(i, j)) continue;
                    Vector3 c = CellCentre(i, j);
                    float d = new Vector2(c.x - at.x, c.z - at.z).magnitude;
                    if (d > radius + cm * 0.5f) continue;
                    if (tall) cells[i, j].tall = 1f;
                    else cells[i, j].danger += amount * (1f - Mathf.Clamp01(d / (radius + cm)));
                }
        }

        public bool In(int i, int j) => cells != null && i >= 0 && j >= 0 && i < n && j < n;
        public bool Valid(int i, int j) => In(i, j) && cells[i, j].valid && !(Current != Mode.Tsunami && cells[i, j].blocked);
        public int Claims(int i, int j) => In(i, j) ? cells[i, j].claims : 0;
        public float Danger(int i, int j) => In(i, j) ? cells[i, j].danger : 0f;
        public bool Roofed(int i, int j) => In(i, j) && cells[i, j].roofed;

        /// <summary>Where a person should stand in this cell: on top for the tsunami, on the ground otherwise.</summary>
        public Vector3 StandPoint(int i, int j)
        {
            Vector3 c = CellCentre(i, j);
            c.y = Current == Mode.Tsunami ? cells[i, j].top : cells[i, j].ground;
            return c;
        }

        /// <summary>How safe a cell is for the current disaster (0-1), before distance, crowding and danger.</summary>
        public float Safety(int i, int j)
        {
            if (!Valid(i, j)) return 0f;
            ref Cell c = ref cells[i, j];
            switch (Current)
            {
                case Mode.Quake:
                    return (1f - c.tall) * (c.roofed ? 0.3f : 1f);       // open ground, nothing tall that can fall
                case Mode.Tsunami:
                    if (!c.flatTop) return 0f;
                    float high = Mathf.Clamp01((c.top - lowest) / Mathf.Max(0.1f, highGround));
                    return Mathf.Max(high, c.cover);                      // 1. high ground  2. behind a wall or sandbag
                case Mode.Roof:
                    return c.roofed ? c.roof : 0f;
                case Mode.Tornado:
                {
                    Vector3 p = CellCentre(i, j);
                    Vector3 d = p - TornadoCentre; d.y = 0f;
                    float far = Mathf.Clamp01((d.magnitude - TornadoRadius) / (TornadoRadius * 2f));
                    float behind = Vector3.Dot(d, TornadoTravel) < 0f ? 0.25f : 0f;   // where it has already been
                    return Mathf.Clamp01(far + behind);
                }
            }
            return 0f;
        }

        /// <summary>Tsunami: marks the cells a person can walk and climb to from (ci, cj) within r cells.
        /// A step up of at most maxStep metres is allowed; stepping down is always allowed.</summary>
        public void ComputeReach(int ci, int cj, int r, float maxStep)
        {
            reachStamp++;
            if (!In(ci, cj)) return;
            var queue = new System.Collections.Generic.Queue<Vector2Int>();
            reach[ci, cj] = reachStamp;
            queue.Enqueue(new Vector2Int(ci, cj));
            while (queue.Count > 0)
            {
                var q = queue.Dequeue();
                float h = cells[q.x, q.y].top;
                for (int k = 0; k < 4; k++)
                {
                    int i = q.x + (k == 0 ? 1 : k == 1 ? -1 : 0), j = q.y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!In(i, j) || reach[i, j] == reachStamp || !cells[i, j].valid || !cells[i, j].flatTop) continue;
                    if (Mathf.Abs(i - ci) > r || Mathf.Abs(j - cj) > r) continue;
                    if (cells[i, j].top - h > maxStep) continue;
                    reach[i, j] = reachStamp;
                    queue.Enqueue(new Vector2Int(i, j));
                }
            }
        }

        public bool Reachable(int i, int j) => In(i, j) && reach[i, j] == reachStamp;

        void OnDrawGizmosSelected()
        {
            if (cells == null || map == null || Current == Mode.None) return;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (!cells[i, j].valid) continue;
                    float s = Safety(i, j) - cells[i, j].danger * 0.5f;
                    Gizmos.color = Color.Lerp(Color.red, Color.green, Mathf.Clamp01(s));
                    Gizmos.DrawCube(StandPoint(i, j) + Vector3.up * 0.1f, new Vector3(CellMetres * 0.8f, 0.1f, CellMetres * 0.8f));
                }
        }
    }
}
