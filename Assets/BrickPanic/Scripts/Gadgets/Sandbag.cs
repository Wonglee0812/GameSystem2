using UnityEngine;

namespace BrickPanic
{
    /// <summary>Sandbag (against the tsunami). Very heavy and without joints, so waves do not push it.
    /// It absorbs wave bricks that hit it; after absorbLimit wave bricks it tears.
    /// Unlike a stone wall, which is pushed and wears, a sandbag "eats" the wave but runs out.</summary>
    public class Sandbag : Gadget
    {
        [Tooltip("Wave bricks one sandbag absorbs before it tears. Default 6.")]
        public int absorbLimit = 6;
        [Tooltip("Mass of a sandbag in kg (a plastic 2x4 is about 1). Default 60.")]
        public float mass = 60f;

        public int Absorbed { get; private set; }

        protected override void Setup() { Block.noJoints = true; }

        void FixedUpdate()
        {
            if (Block != null && Block.Body != null && Block.Body.mass < mass) Block.Body.mass = mass;
        }

        /// <summary>A wave brick hit this sandbag: it is soaked up. Returns true when it was absorbed.</summary>
        public bool Absorb(Vector3 at)
        {
            if (Absorbed >= absorbLimit) return false;
            Absorbed++;
            WaterTank.Splash(at, 1.2f);
            if (Absorbed >= absorbLimit) Tear();
            return true;
        }

        void Tear()
        {
            if (Block == null) return;
            Color sand = new Color(0.86f, 0.74f, 0.5f);
            if (BPJuice.On)
                for (int i = 0; i < 18; i++)
                    BrickFx.Emit(Block.Centre, (Random.onUnitSphere + Vector3.up) * Random.Range(1.5f, 3.5f), Random.Range(0.5f, 0.9f), Random.Range(0.2f, 0.35f), sand, new Color(sand.r, sand.g, sand.b, 0f), 0f, 1f, 1f);
            Shatter(0.7f);
        }

        public override string Status() => $"Absorbed {Absorbed} / {absorbLimit} wave bricks.";
    }
}
