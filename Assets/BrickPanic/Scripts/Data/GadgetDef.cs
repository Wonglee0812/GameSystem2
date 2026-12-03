using UnityEngine;

namespace BrickPanic
{
    /// <summary>One gadget in the shop (category C): a special block with its own rule against one danger.
    /// It is placed with the normal build tool, using its shape and material, and gets its gadget script on top.</summary>
    [CreateAssetMenu(menuName = "Brick Panic/Gadget", fileName = "GAD_")]
    public class GadgetDef : ScriptableObject
    {
        public enum Kind { WaterTank, Sandbag, AnchorChain, LightningRod, Market, Cannon, WaterGun }

        [Tooltip("Which gadget script this block gets.")]
        public Kind kind;
        [Tooltip("Name on the shop card.")]
        public string displayName = "Gadget";
        [Tooltip("Short name on the shop card (one word, so it fits). Empty = displayName.")]
        public string cardName;
        [Tooltip("One or two lines for the shop tooltip: what it does.")]
        [TextArea] public string description;
        [Tooltip("Brick shape used for placing and for the collider.")]
        public ShapeDef shape;
        [Tooltip("Material (mass, joint strength, wear, burning).")]
        public MaterialDef material;
        [Tooltip("Colour of the block.")]
        public Color tint = Color.white;
        [Tooltip("Price in coins (Wong, 2026-11-25: tank $6, chain $2, rod $10).")]
        public float price = 5f;
        [Tooltip("The block is stretched up by this factor (rod = 3 bricks high, tank = 2). Default 1.")]
        public float heightScale = 1f;
        [Tooltip("Extra material for the gadget's effect (water tank: the see-through water M_BP_Water).")]
        public Material effectMaterial;
        [Tooltip("Lego meshes for the gadget's effect (water tank: plates and a round brick for the water). Empty = a box.")]
        public Mesh[] effectMeshes;
        [Tooltip("Shop card picture (rendered by the menu Brick Panic/Add Gadgets).")]
        public Sprite icon;

        [Header("Turret only (Cannon, Water Gun) - tune here, Wong 2026-11-25")]
        [Tooltip("Seconds between two shots. Lower = faster fire. Cannon 0.12, Water Gun 0.04.")]
        public float fireInterval = 0.12f;
        [Tooltip("Shot speed in m/s. Cannon 45, Water Gun 28.")]
        public float shotSpeed = 45f;
        [Tooltip("Heat added per shot (1 = overheated). Heat per second while firing = heatPerShot / fireInterval. Cannon 0.07, Water Gun 0.025.")]
        public float heatPerShot = 0.07f;
        [Tooltip("Heat lost per second. Default 0.3.")]
        public float coolPerSecond = 0.3f;
        [Tooltip("Range in metres from the turret head. Default 12.")]
        public float range = 12f;
        [Tooltip("Turn speed of the head and barrel in degrees per second. Default 180.")]
        public float turnSpeed = 180f;

        /// <summary>Name on the shop card.</summary>
        public string CardName => string.IsNullOrEmpty(cardName) ? displayName : cardName;
    }
}
