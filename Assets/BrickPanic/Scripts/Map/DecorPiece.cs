using System.Collections.Generic;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>One map piece (tree, bush, rock or hut) made of several bricks. It remembers where its bricks were
    /// placed, so the dresser can tell after a round if the piece still stands (and refill the map when too few do).</summary>
    public class DecorPiece : MonoBehaviour
    {
        public enum Kind { Tree, Bush, Rock, Hut }

        [Tooltip("What this piece is (set by EnvironmentDresser).")]
        public Kind kind;

        readonly List<Block> bricks = new List<Block>();
        readonly List<Vector3> homes = new List<Vector3>();

        /// <summary>Adds a brick of this piece and remembers its place.</summary>
        public void Add(Block b) { bricks.Add(b); homes.Add(b.transform.position); }

        /// <summary>Part of the bricks (0-1) that still exist and are near their place (within maxMove metres).</summary>
        public float Intact(float maxMove)
        {
            if (bricks.Count == 0) return 0f;
            int ok = 0;
            float m2 = maxMove * maxMove;
            for (int i = 0; i < bricks.Count; i++)
                if (bricks[i] != null && (bricks[i].transform.position - homes[i]).sqrMagnitude <= m2) ok++;
            return ok / (float)bricks.Count;
        }
    }
}
