using UnityEngine;

namespace BrickPanic
{
    /// <summary>Base of all gadget scripts. A gadget sits on a normal Block; the Block calls these hooks.</summary>
    public abstract class Gadget : MonoBehaviour
    {
        public GadgetDef Def { get; private set; }
        public Block Block { get; private set; }

        /// <summary>Adds the right gadget script to a freshly placed block.</summary>
        public static Gadget Attach(Block b, GadgetDef def)
        {
            Gadget g = def.kind switch
            {
                GadgetDef.Kind.WaterTank => b.gameObject.AddComponent<WaterTank>(),
                GadgetDef.Kind.Sandbag => b.gameObject.AddComponent<Sandbag>(),
                GadgetDef.Kind.LightningRod => b.gameObject.AddComponent<LightningRod>(),
                GadgetDef.Kind.Market => b.gameObject.AddComponent<Market>(),
                GadgetDef.Kind.Cannon => b.gameObject.AddComponent<Turret>(),
                GadgetDef.Kind.WaterGun => b.gameObject.AddComponent<Turret>(),
                _ => null
            };
            if (g == null) return null;
            g.Def = def;
            g.Block = b;
            b.gadget = g;
            g.Setup();
            return g;
        }

        protected virtual void Setup() { }

        /// <summary>Fire or lava reached the block. Return true when the gadget handled it (the block does not burn).</summary>
        public virtual bool OnHeat() => false;

        /// <summary>The block was hit (speed in m/s, only while the physics is on).</summary>
        public virtual void OnImpact(float speed) { }

        /// <summary>What the player gets back when selling this gadget. Default: the normal refund.</summary>
        public virtual float SellValue(float refund) => Mathf.Round(Def.price * refund * 10f) / 10f;

        /// <summary>Extra lines for the hover tooltip.</summary>
        public virtual string Status() => "";

        /// <summary>Breaks the block with the brick-break effect.</summary>
        protected void Shatter(float strength = 1f)
        {
            if (Block == null) return;
            BrickFx.Break(Block, strength);
            Destroy(Block.gameObject);
        }
    }
}
