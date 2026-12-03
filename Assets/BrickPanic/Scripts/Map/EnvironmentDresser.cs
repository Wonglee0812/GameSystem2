using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Places map pieces made of normal bricks: trees, bushes, rocks and huts.
    /// They are not locked: the player can move them for free or sell them.
    /// After every round the map is checked: when too few pieces still stand, new ones grow back with a drop-in effect
    /// (Wong, 2026-11-25: the map looked empty after round 1, and map pieces are also a money source when sold).</summary>
    public class EnvironmentDresser : MonoBehaviour
    {
        [Header("Bricks")]
        public ShapeDef brick2x2;
        public ShapeDef brick2x4;
        public ShapeDef plate4x4;
        public ShapeDef round1x1;
        public MaterialDef wood, stone, plastic;

        [Header("Colours")]
        [Tooltip("Leaf colours (one is picked per tree or bush). Keep them darker than the grass so trees stand out.")]
        public Color[] leafColors = { new Color(0.1f, 0.42f, 0.2f), new Color(0.2f, 0.5f, 0.12f), new Color(0.08f, 0.36f, 0.26f), new Color(0.85f, 0.55f, 0.15f) };
        [Tooltip("Tree trunk colour (wood bricks, tinted brown so trunks do not look like yellow wood walls).")]
        public Color trunkColor = new Color(0.45f, 0.26f, 0.13f);
        [Tooltip("Roof colour of the huts.")]
        public Color roofColor = new Color(0.85f, 0.27f, 0.2f);
        [Tooltip("Rock colours (one is picked per rock).")]
        public Color[] rockColors = { new Color(0.55f, 0.55f, 0.57f), new Color(0.48f, 0.47f, 0.47f), new Color(0.62f, 0.6f, 0.58f) };

        [Header("Density (chance per cell)")]
        [Tooltip("Chance of a tree on a grass cell. Default 0.0375 (lowered with the bigger island, so the brick count stays in budget).")]
        [Range(0f, 0.2f)] public float treeChance = 0.0375f;
        [Tooltip("Chance of a bush on a grass cell. Default 0.026.")]
        [Range(0f, 0.2f)] public float bushChance = 0.026f;
        [Tooltip("Chance of a rock on a rock cell (a fifth of that on sand). Default 0.0375.")]
        [Range(0f, 0.2f)] public float rockChance = 0.0375f;
        [Tooltip("Chance of a hut on a grass cell. Default 0.0045.")]
        [Range(0f, 0.05f)] public float hutChance = 0.0045f;
        [Tooltip("Cells from the coast with no map pieces. Default 2.")]
        public int coastMargin = 2;

        [Header("Refill after a round")]
        [Tooltip("A piece counts as standing when at least this part of its bricks is still near its place. Default 0.5.")]
        [Range(0f, 1f)] public float standingPart = 0.5f;
        [Tooltip("A brick further than this many metres from its place no longer counts for its piece. Default 0.6.")]
        public float standingMove = 0.6f;
        [Tooltip("Refill when the standing pieces drop below this part of the pieces of the new island. Default 0.85.")]
        [Range(0f, 1f)] public float refillBelow = 0.85f;
        [Tooltip("Most new pieces per round, so the refill never floods the map. Default 25.")]
        public int maxRefillPerRound = 25;
        [Tooltip("Seconds between two new pieces dropping in. Default 0.06.")]
        public float refillStagger = 0.06f;
        [Tooltip("Random cells tried per new piece before giving up. Default 40.")]
        public int refillTries = 40;

        /// <summary>Pieces on the new island (the refill target).</summary>
        public int StartPieces { get; private set; }
        /// <summary>Pieces added by the last refill (0 = none needed).</summary>
        public int LastRefill { get; private set; }

        Transform root;
        Transform piece;   // parent of the bricks of the piece being built
        /// <summary>Parent of all map pieces (trees, rocks, huts) of the current island.</summary>
        public Transform Root => root;
        bool[,] used;
        MapGenerator map;

        public void Dress(MapGenerator m, System.Random rng)
        {
            map = m;
            if (root != null) Destroy(root.gameObject);
            root = new GameObject("MapPieces").transform;
            used = new bool[map.size, map.size];
            piece = null;
            int count = 0;
            for (int i = 0; i < map.size; i++)
                for (int j = 0; j < map.size; j++)
                {
                    if (!Free(i, j, 1)) continue;
                    var z = map.Zones[i, j];
                    double roll = rng.NextDouble();
                    if (z == MapGenerator.ZoneType.Grass)
                    {
                        if (roll < hutChance && Free(i, j, 2)) { Hut(i, j); count++; }
                        else if (roll < hutChance + treeChance && Free(i, j, 1)) { Tree(i, j, rng); count++; }
                        else if (roll < hutChance + treeChance + bushChance) { Bush(i, j, rng); count++; }
                    }
                    else if (z == MapGenerator.ZoneType.Rock && roll < rockChance && Free(i, j, 1)) { Rock(i, j, rng); count++; }
                    else if (z == MapGenerator.ZoneType.Sand && roll < rockChance * 0.2f && Free(i, j, 1)) { Rock(i, j, rng); count++; }
                }
            StartPieces = count;
            LastRefill = 0;
            Debug.Log($"[BrickPanic] map pieces: {count}");
        }

        /// <summary>True when all cells within r are flat (same height), on the island, not near the coast and not used.</summary>
        bool Free(int i, int j, int r)
        {
            if (!map.Inside(i, j)) return false;
            int h = map.Layers[i, j];
            for (int a = i - r - coastMargin; a <= i + r + coastMargin; a++)
                for (int b = j - r - coastMargin; b <= j + r + coastMargin; b++)
                    if (!map.Inside(a, b)) return false;
            for (int a = i - r; a <= i + r; a++)
                for (int b = j - r; b <= j + r; b++)
                {
                    if (used[a, b] || map.Layers[a, b] != h) return false;
                    var z = map.Zones[a, b];
                    if (z == MapGenerator.ZoneType.Volcano || z == MapGenerator.ZoneType.Crater) return false;
                }
            return true;
        }

        void Mark(int i, int j, int r)
        {
            for (int a = i - r; a <= i + r; a++)
                for (int b = j - r; b <= j + r; b++)
                    used[a, b] = true;
        }

        Vector3 Base(int i, int j) => map.transform.TransformPoint(map.CellCentre(i, j)) + Vector3.up * (map.TopY(i, j) - map.transform.position.y);

        Block Put(ShapeDef s, MaterialDef m, Vector3 p, int turns, Color? tint = null)
        {
            var b = BlockFactory.Create(s, m, p, turns, piece != null ? piece : root, tint);
            if (piece != null) piece.GetComponent<DecorPiece>().Add(b);
            return b;
        }

        /// <summary>Starts a new piece: its bricks go under one parent, so it drops in as a whole and can be checked later.</summary>
        void Begin(DecorPiece.Kind kind, Vector3 at)
        {
            var go = new GameObject(kind.ToString());
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.AddComponent<DecorPiece>().kind = kind;
            piece = go.transform;
        }

        /// <summary>Number of pieces that still stand (enough bricks near their place).</summary>
        public int StandingPieces()
        {
            if (root == null) return 0;
            int n = 0;
            foreach (Transform t in root)
            {
                var d = t.GetComponent<DecorPiece>();
                if (d != null && d.Intact(standingMove) >= standingPart) n++;
            }
            return n;
        }

        /// <summary>After a round: when too few pieces stand, new trees, bushes, rocks and huts grow back on free,
        /// flat cells (no bricks or people there), with a drop-in effect. Returns the number of new pieces.</summary>
        public int Refill()
        {
            LastRefill = 0;
            if (map == null || root == null || StartPieces == 0) return 0;
            int standing = StandingPieces();
            if (standing >= StartPieces * refillBelow) return 0;
            int want = Mathf.Min(StartPieces - standing, maxRefillPerRound);
            var rng = new System.Random(System.Environment.TickCount);
            var added = new List<Transform>();
            for (int k = 0; k < want; k++)
            {
                for (int tries = 0; tries < refillTries; tries++)
                {
                    int i = rng.Next(0, map.size), j = rng.Next(0, map.size);
                    var z = map.Inside(i, j) ? map.Zones[i, j] : MapGenerator.ZoneType.Volcano;
                    Transform t = null;
                    if (z == MapGenerator.ZoneType.Grass)
                    {
                        double roll = rng.NextDouble();
                        if (roll < 0.08 && Clear(i, j, 2)) { Hut(i, j); t = piece; }
                        else if (roll < 0.62 && Clear(i, j, 1)) { Tree(i, j, rng); t = piece; }
                        else if (roll >= 0.62 && Clear(i, j, 0)) { Bush(i, j, rng); t = piece; }
                    }
                    else if (z == MapGenerator.ZoneType.Rock && Clear(i, j, 1)) { Rock(i, j, rng); t = piece; }
                    if (t == null) continue;
                    added.Add(t);
                    piece = null;
                    break;
                }
            }
            piece = null;
            LastRefill = added.Count;
            if (added.Count > 0) StartCoroutine(DropIn(added));
            Debug.Log($"[BrickPanic] refill: {standing}/{StartPieces} pieces standing, {added.Count} new");
            return added.Count;
        }

        /// <summary>True when the cells within r are flat and away from the coast and the volcano (like Free),
        /// and no brick or person is there now.</summary>
        bool Clear(int i, int j, int r)
        {
            if (!map.Inside(i, j)) return false;
            int h = map.Layers[i, j];
            for (int a = i - r - coastMargin; a <= i + r + coastMargin; a++)
                for (int b = j - r - coastMargin; b <= j + r + coastMargin; b++)
                    if (!map.Inside(a, b)) return false;
            for (int a = i - r; a <= i + r; a++)
                for (int b = j - r; b <= j + r; b++)
                {
                    if (map.Layers[a, b] != h) return false;
                    var z = map.Zones[a, b];
                    if (z == MapGenerator.ZoneType.Volcano || z == MapGenerator.ZoneType.Crater) return false;
                }
            Vector3 c = Base(i, j);
            float w = (r + 0.5f) * MapGenerator.Cell + 0.4f;
            Vector3 half = new Vector3(w, 2.5f, w);
            if (Physics.CheckBox(c + Vector3.up * 2.6f, half, Quaternion.identity, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore)) return false;
            foreach (var p in Person.All)
                if (p != null && Mathf.Abs(p.transform.position.x - c.x) < w + 0.6f && Mathf.Abs(p.transform.position.z - c.z) < w + 0.6f) return false;
            return true;
        }

        /// <summary>New pieces drop in one after the other: from above, scale up with an overshoot, dust when they land.</summary>
        IEnumerator DropIn(List<Transform> pieces)
        {
            if (!BPJuice.On) yield break;
            var homes = new List<Vector3>();
            foreach (var t in pieces) { homes.Add(t.position); t.localScale = Vector3.zero; }
            for (int k = 0; k < pieces.Count; k++)
            {
                var t = pieces[k];
                if (t == null) continue;
                Vector3 home = homes[k];
                t.position = home + Vector3.up * 3f;
                t.DOMove(home, 0.35f).SetEase(Ease.InQuad).SetLink(t.gameObject)
                    .OnComplete(() => { BrickFx.Land(home + Vector3.up * 0.1f, 2f); BPJuice.AddTrauma(0.03f, home); });
                t.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetLink(t.gameObject);
                yield return new WaitForSeconds(refillStagger);
            }
        }

        void Tree(int i, int j, System.Random rng)
        {
            Mark(i, j, 1);
            Vector3 p = Base(i, j);
            Begin(DecorPiece.Kind.Tree, p);
            int trunk = 2 + rng.Next(0, 3);
            float h = BrickGrid.BrickHeight;
            for (int k = 0; k < trunk; k++) Put(brick2x2, wood, p + Vector3.up * (k * h), 0, trunkColor);
            var leaf = leafColors[rng.Next(leafColors.Length)];
            float y = trunk * h;
            Put(plate4x4, plastic, p + Vector3.up * y, 0, leaf);
            y += BrickGrid.PlateHeight;
            Put(brick2x4, plastic, p + Vector3.up * y, rng.Next(0, 2), leaf);
            y += h;
            Put(brick2x2, plastic, p + Vector3.up * y, 0, leaf);
        }

        void Bush(int i, int j, System.Random rng)
        {
            Mark(i, j, 0);
            Vector3 p = Base(i, j);
            Begin(DecorPiece.Kind.Bush, p);
            var leaf = leafColors[rng.Next(leafColors.Length)];
            Put(brick2x2, plastic, p, 0, leaf);
            Put(round1x1, plastic, p + new Vector3(0.25f, BrickGrid.BrickHeight, 0.25f), 0, leaf);
        }

        void Rock(int i, int j, System.Random rng)
        {
            Mark(i, j, 1);
            Vector3 p = Base(i, j);
            Begin(DecorPiece.Kind.Rock, p);
            var c = rockColors[rng.Next(rockColors.Length)];
            int turns = rng.Next(0, 2);
            Vector3 off = turns == 0 ? new Vector3(0.5f, 0f, 0f) : new Vector3(0f, 0f, 0.5f);
            Put(brick2x4, stone, p + off, turns, c);
            if (rng.NextDouble() < 0.6) Put(brick2x2, stone, p + Vector3.up * BrickGrid.BrickHeight, 0, c);
        }

        void Hut(int i, int j)
        {
            Mark(i, j, 2);
            // 2 x 2 m block house centred on the corner between four cells
            Vector3 p = Base(i, j) + new Vector3(0.5f, 0f, 0.5f);
            Begin(DecorPiece.Kind.Hut, p);
            float h = BrickGrid.BrickHeight;
            for (int row = 0; row < 3; row++)
            {
                bool turned = row % 2 == 1;
                Vector3 a = turned ? new Vector3(-0.5f, 0f, 0f) : new Vector3(0f, 0f, -0.5f);
                Put(brick2x4, wood, p + a + Vector3.up * (row * h), turned ? 1 : 0);
                Put(brick2x4, wood, p - a + Vector3.up * (row * h), turned ? 1 : 0);
            }
            Put(plate4x4, plastic, p + Vector3.up * (3 * h), 0, roofColor);
            Put(brick2x2, plastic, p + Vector3.up * (3 * h + BrickGrid.PlateHeight), 0, roofColor);
        }
    }
}
