using System;
using UnityEngine;

namespace PokerTD
{
    /// <summary>
    /// Every tuning number of the Poker TD prototype, in one asset. The starting values
    /// come from Desktop/GameSystem/02_Progression/2_Design/PokerTD_Design.xlsx (sheet Parameters). Change them there
    /// first, then copy them here.
    /// </summary>
    [CreateAssetMenu(menuName = "Poker TD/Config", fileName = "TDConfig")]
    public class TDConfig : ScriptableObject
    {
        [Serializable]
        public class HandStats
        {
            public HandType hand;
            [Tooltip("Base chips at level 1 (Balatro chips x5).")]
            public float chips;
            [Tooltip("Base mult (Balatro).")]
            public float mult;
            [Tooltip("Each level adds this part of the base chips (0.5 = +50%).")]
            public float chipsPerLevel;
            [Tooltip("Must be unlocked in the shop before it counts.")]
            public bool startsLocked;
        }

        [Serializable]
        public class EnemyType
        {
            public string name;
            public float healthMultiplier = 1f;
            public float speed = 2f;
            public int gold = 1;
            [Tooltip("Lives lost when it reaches the base.")]
            public int damage = 1;
            public Color color = Color.white;
            public float size = 0.8f;
            [Tooltip("Boom enemies stun towers in this radius when they die (0 = none).")]
            public float stunRadius;
            public float stunSeconds;
            [Tooltip("First ante this enemy can appear.")]
            public int fromAnte = 1;
            [Tooltip("Share of a wave once it can appear.")]
            [Range(0f, 1f)] public float share = 0.25f;
        }

        public enum TowerKind { Cannon, Gatling, Trap }

        /// <summary>Machine kinds (PokerTD_Design.xlsx, sheet Machines). New kinds are added at the end so the
        /// numbers saved in TDConfig.asset stay the same.</summary>
        public enum BuffKind
        {
            AddChips, PercentChips, AddMult, XMult,
            SuitMult, PairMult, Vault, Snowball, HandFurnace, Overclock, Echo, RingAmp, Mirror, RoyalEngine,
            LastStand, ShredderEngine, Madness, Scavenger, LevelPress, Alchemist, Garrison, Stencil, OpenHand,
            SuitField, Reaper
        }

        /// <summary>Shop rarity, like Balatro's Jokers (Common 70%, Uncommon 25%, Rare 5%).</summary>
        /// <summary>Legendary (Wong 2026-11-26): never rolled in the shop; only items can give it. Added at the end so saved data keeps its numbers.</summary>
        public enum Rarity { Common, Uncommon, Rare, Legendary }

        [Serializable]
        public class BuffType
        {
            [Tooltip("ID in the tracker Desktop/GameSystem/02_Progression/2_Design/PokerTD_Design.xlsx (M01-M28).")]
            public string id;
            public BuffKind kind;
            public string name;
            [Tooltip("Shop rarity. Each machine slot rolls Common / Uncommon / Rare first (70/25/5), then a machine of that rarity.")]
            public Rarity rarity;
            [Tooltip("Main number of the machine (see the tooltip text): +Chips, +Mult, xMult, x per stack or a chance (Level Press: 0.25 = 1 in 4).")]
            public float value;
            [Tooltip("Second number. Stencil: +Mult per empty tower slot. Overclock: breaks 1 in this many waves (6). Scavenger: works below this many lives (5). 0 = not used.")]
            public float value2;
            [Tooltip("Suit lenses: suit (0 Spades, 1 Hearts, 2 Diamonds, 3 Clubs). Hand Furnace and Suit Field keep -1: their hand / suit is rolled when they appear in the shop.")]
            public int param = -1;
            public int cost = 6;
            public Color color = Color.white;

            /// <summary>The config entry this bought copy was made from (null for the config entry itself).</summary>
            [NonSerialized] public BuffType template;
            /// <summary>Stacks a scaling machine has gained this run (Snowball, Shredder Engine, Madness, Alchemist, Reaper).</summary>
            [NonSerialized] public float stacks;

            public BuffType Base => template ?? this;

            /// <summary>A copy for one machine in the shop or in the player's hands, with its own stacks and rolled hand/suit.</summary>
            public BuffType Copy()
            {
                var c = (BuffType)MemberwiseClone();
                c.template = Base;
                c.stacks = 0f;
                return c;
            }

            /// <summary>Machines that change a tower's burst. Suit Field and Scavenger work on enemies or the player only.</summary>
            public bool BuffsTowers => kind != BuffKind.SuitField && kind != BuffKind.Scavenger;

            public bool IsChips => kind == BuffKind.AddChips || kind == BuffKind.PercentChips || kind == BuffKind.Vault || kind == BuffKind.Stencil || kind == BuffKind.OpenHand;

            /// <summary>Name with the rolled hand or suit: "Hand Furnace (Flush)".</summary>
            public string DisplayName =>
                kind == BuffKind.HandFurnace && param >= 0 ? $"{name} ({HandEvaluator.Name((HandType)param)})" :
                kind == BuffKind.SuitField && param >= 0 ? $"{name} ({SuitName(param)})" : name;

            /// <summary>Short text, kept for old UI code: the display name.</summary>
            public string Short => DisplayName;

            public static string SuitName(int suit) =>
                suit >= 0 && suit <= 3 ? UI.Loc.T("suit.name." + suit, suit == 0 ? "Spades" : suit == 1 ? "Hearts" : suit == 2 ? "Diamonds" : "Clubs")
                                       : UI.Loc.T("suit.rolled", "a suit (rolled in the shop)");
            public static string SuitOne(int suit) =>
                suit >= 0 && suit <= 3 ? UI.Loc.T("suit.one." + suit, suit == 0 ? "Spade" : suit == 1 ? "Heart" : suit == 2 ? "Diamond" : "Club") : "?";

            public static string RarityHex(Rarity r) => r == Rarity.Common ? "#6FA8FF" : r == Rarity.Uncommon ? "#5FD07A" : r == Rarity.Rare ? "#FF5A5A" : "#F5B942";
            public string RarityTag => $"<color={RarityHex(rarity)}>{UI.Loc.T("rarity." + rarity, rarity.ToString())}</color>";

            static string Ch(string t) => $"<color=#4FA8FF>{t}</color>";
            static string Mu(string t) => $"<color=#FF5A4E>{t}</color>";

            /// <summary>Tooltip text of the machine (PokerTD_Design.xlsx, sheet Tooltips, key machine.&lt;id&gt;; English is the
            /// fallback). {0}, {1} are the coloured numbers. Chips blue, mult red.</summary>
            public string Effect
            {
                get
                {
                    string k = "machine." + id;
                    switch (kind)
                    {
                        case BuffKind.AddChips: return UI.Loc.T(k, "{0}", Ch($"+{value:0.#} Chips"));
                        case BuffKind.PercentChips: return UI.Loc.T(k, "{0}", Ch($"+{value * 100f:0}% Chips"));
                        case BuffKind.AddMult: return UI.Loc.T(k, "{0}", Mu($"+{value:0.#} Mult"));
                        case BuffKind.XMult: return UI.Loc.T(k, "{0}", Mu($"x{value:0.##} Mult"));
                        case BuffKind.SuitMult: return UI.Loc.T(k, "{0} for each {1} card in the burst", Mu($"+{value:0.#} Mult"), SuitOne(param));
                        case BuffKind.PairMult: return UI.Loc.T(k, "{0} if the hand contains a Pair", Mu($"+{value:0.#} Mult"));
                        case BuffKind.Vault: return UI.Loc.T(k, "{0} for each $1 you hold", Ch($"+{value:0.#} Chips"));
                        case BuffKind.Snowball: return UI.Loc.T(k, "{0} for each wave cleared without losing a life. Back to 0 when you lose a life.", Mu($"+{value:0.#} Mult"));
                        case BuffKind.HandFurnace: return UI.Loc.T(k, "{0} if the hand contains a {1}. The hand type changes at the start of every wave", Mu($"x{value:0.##} Mult"), param >= 0 ? HandEvaluator.Name((HandType)param) : UI.Loc.T("hand.random", "random hand type"));
                        case BuffKind.Overclock: return UI.Loc.T(k, "{0}. 1 in {1} chance to break after a wave.", Mu($"+{value:0.#} Mult"), $"{value2:0}");
                        case BuffKind.Echo: return UI.Loc.T(k, "The next machine in this tower's order triggers twice");
                        case BuffKind.RingAmp: return UI.Loc.T(k, "{0} x the ring number of the tower (outer rings get more)", Mu($"+{value:0.#} Mult"));
                        case BuffKind.Mirror: return UI.Loc.T(k, "Copies the machine just before it in this tower's order");
                        case BuffKind.RoyalEngine: return UI.Loc.T(k, "Each Common machine on this tower also gives {0}", Mu($"x{value:0.##} Mult"));
                        case BuffKind.LastStand: return UI.Loc.T(k, "{0} for each life lost", Mu($"+x{value:0.##} Mult"));
                        case BuffKind.ShredderEngine: return UI.Loc.T(k, "Gains {0} for each card destroyed from your deck", Mu($"x{value:0.##} Mult"));
                        case BuffKind.Madness: return UI.Loc.T(k, "At wave start: gains {0} and destroys a random other machine", Mu($"x{value:0.##} Mult"));
                        case BuffKind.Scavenger: return UI.Loc.T(k, "With less than {0} lives: creates 1 random item at the start of each wave (needs a free item slot)", $"{value2:0}");
                        case BuffKind.LevelPress: return UI.Loc.T(k, "1 in {0} chance to level up the hand that bursts", $"{(value > 0f ? 1f / value : 0f):0}");
                        case BuffKind.Alchemist: return UI.Loc.T(k, "Gains {0} for each item you use", Mu($"+{value:0.#} Mult"));
                        case BuffKind.Garrison: return UI.Loc.T(k, "{0} for each tower on the map", Mu($"+{value:0.#} Mult"));
                        case BuffKind.Stencil: return UI.Loc.T(k, "{0} and {1} for each empty tower slot", Ch($"+{value:0.#} Chips"), Mu($"+{value2:0.#} Mult"));
                        case BuffKind.OpenHand: return UI.Loc.T(k, "{0} for each card left in your hand", Ch($"+{value:0.#} Chips"));
                        case BuffKind.SuitField: return UI.Loc.T(k, "Enemies in ring 1: all their card marks become {0}", SuitName(param));
                        case BuffKind.Reaper: return UI.Loc.T(k, "Gains {0} for each enemy killed in rings 1-2 this wave. Resets at wave end.", Mu($"x{value:0.##} Mult"));
                        default: return name;
                    }
                }
            }
        }

        [Serializable]
        public class ItemType
        {
            public ItemKind kind;
            public string name;
            [Tooltip("Shown in the shop and on the item button.")]
            public string description;
            public int cost = 3;
            [Tooltip("Slow: speed factor (0.5 = half speed). Extra discard: discards added.")]
            public float value = 1f;
            [Tooltip("Slow and Freeze: how long it lasts.")]
            public float seconds = 0f;
            [Tooltip("Shop rarity of the item (sheet Items). Its chance in the shop comes from the rarity weight below (Item rarity weights).")]
            public Rarity rarity = Rarity.Common;
            [Tooltip("0 = use the weight of its rarity. Any other number replaces it for this item only (sheet Items, column Weight).")]
            public float weight = 0f;

            /// <summary>Description in the chosen language (sheet Tooltips, key item.&lt;kind&gt;); the asset text is the English fallback.</summary>
            public string Description => UI.Loc.T("item." + kind, description);
        }

        [Serializable]
        public class TowerType
        {
            public TowerKind kind;
            public string name;
            public int cost = 5;
            public float range = 4f;
            [Tooltip("Shots per second (trap: mark pulses per second).")]
            public float fireRate = 1f;
            public float projectileSpeed = 12f;
            [Tooltip("Cannon blast radius / trap zone radius.")]
            public float areaRadius;
            public Color color = Color.white;
            [Tooltip("Traps are built on the path, the others next to it.")]
            public bool onPath;
        }

        [Header("Hands (PokerTD_Design.xlsx, sheet Hands)")]
        public HandStats[] hands =
        {
            new HandStats { hand = HandType.HighCard,      chips = 25,  mult = 1, chipsPerLevel = 0.60f },
            new HandStats { hand = HandType.Pair,          chips = 50,  mult = 2, chipsPerLevel = 0.50f },
            new HandStats { hand = HandType.TwoPair,       chips = 100, mult = 2, chipsPerLevel = 0.45f },
            new HandStats { hand = HandType.ThreeOfAKind,  chips = 150, mult = 3, chipsPerLevel = 0.40f },
            new HandStats { hand = HandType.Straight,      chips = 150, mult = 4, chipsPerLevel = 0.35f },
            new HandStats { hand = HandType.Flush,         chips = 175, mult = 4, chipsPerLevel = 0.30f },
            new HandStats { hand = HandType.FullHouse,     chips = 200, mult = 4, chipsPerLevel = 0.30f },
            new HandStats { hand = HandType.FourOfAKind,   chips = 300, mult = 7, chipsPerLevel = 0.25f, startsLocked = true },
            new HandStats { hand = HandType.StraightFlush, chips = 500, mult = 8, chipsPerLevel = 0.20f, startsLocked = true },
        };
        [Tooltip("Locked hands burst as High Card until they are unlocked.")]
        public bool useLocks = true;

        [Header("Hands")]
        [Tooltip("Cards needed for a Flush or a Straight. Each tower holds one card and the same card marks only once, so an enemy can carry at most (towers) different cards. 4 = like Balatro's Four Fingers joker.")]
        [Range(4, 5)] public int flushStraightCards = 5;
        [Tooltip("Test option. On: an enemy bursts at once when its marks already make the best hand the tower cards can reach (the best hand in the COMBOS panel), with no wait. Only for Pair or higher; High Card always waits for the timer. The HUD button can switch it during play.")]
        public bool burstAtBestHand = true;

        [Header("Marks")]
        [Tooltip("Seconds to wait for the next mark, by number of marks already on the enemy (1, 2, 3, 4). 5 marks burst at once.")]
        public float[] markWait = { 2f, 1.6f, 1.2f, 0.8f };

        [Header("Enemies and waves (sheet Inputs)")]
        public float baseHealth = 250f;
        public float healthGrowthPerAnte = 2f;
        public int wavesPerAnte = 3;
        [Tooltip("Health multiplier of wave 1, 2, 3 inside an ante (normal, elite, boss).")]
        public float[] waveHealth = { 1f, 1.25f, 1.5f };
        public int enemiesPerWave = 6;
        public int extraEnemiesPerAnte = 2;
        public float spawnInterval = 0.9f;
        public EnemyType[] enemies =
        {
            new EnemyType { name = "Normal", healthMultiplier = 1f,   speed = 2.0f, gold = 1, damage = 1, color = new Color(0.85f, 0.85f, 0.85f), size = 0.8f, fromAnte = 1, share = 1f },
            new EnemyType { name = "Speed",  healthMultiplier = 0.6f, speed = 3.6f, gold = 1, damage = 1, color = new Color(0.4f, 0.8f, 1f),    size = 0.6f, fromAnte = 2, share = 0.25f },
            new EnemyType { name = "Tank",   healthMultiplier = 3f,   speed = 1.2f, gold = 2, damage = 2, color = new Color(0.55f, 0.45f, 0.4f), size = 1.1f, fromAnte = 3, share = 0.2f },
            new EnemyType { name = "Boom",   healthMultiplier = 1.2f, speed = 1.8f, gold = 2, damage = 1, color = new Color(1f, 0.45f, 0.2f),   size = 0.8f, fromAnte = 4, share = 0.15f, stunRadius = 3f, stunSeconds = 2.5f },
        };

        [Header("Towers")]
        public TowerType[] towers =
        {
            new TowerType { kind = TowerKind.Cannon,  name = "Cannon",  cost = 6, range = 5f,   fireRate = 0.5f, projectileSpeed = 9f,  areaRadius = 2.6f, color = new Color(0.35f, 0.35f, 0.4f) },
            new TowerType { kind = TowerKind.Gatling, name = "Gatling", cost = 5, range = 4f,   fireRate = 3f,   projectileSpeed = 18f, color = new Color(0.8f, 0.65f, 0.25f) },
            new TowerType { kind = TowerKind.Trap,    name = "Trap",    cost = 4, range = 1.2f, fireRate = 1f,   areaRadius = 1.2f, color = new Color(0.6f, 0.25f, 0.6f), onPath = true },
        };

        [Header("Buff machines (PokerTD_Design.xlsx, sheet Machines)")]
        [Tooltip("All 28 machines. Values are drafts from the tracker (blue cells). The first four keep their card art (Machine_0-3).")]
        public BuffType[] buffs = MachineCatalog.Machines();
        [Tooltip("Width of one ring around a buff machine, in world units (one tile = 2). Number of rings = tower limit.")]
        public float ringWidth = 2.5f;
        [Tooltip("On: ring 1 (applied first) is the inner ring, closest to the machine. Off: ring 1 is the outer ring.")]
        public bool ringOneIsInner = true;
        [Tooltip("How many buff machines the player may own (placed + waiting), like joker slots.")]
        public int startMachineLimit = 5;
        [Header("Shop (step 5)")]
        [Tooltip("Random offers in the shop after each wave (machines, hand upgrades, slots, items, unlocks).")]
        public int shopOffers = 4;
        [Tooltip("OLD (before the shop rework): offers per zone. Not used any more; see shopMachineSlots.")]
        public int shopMachineOffers = 3, shopItemOffers = 3, shopUpgradeOffers = 3;
        [Tooltip("Chance weights of each offer kind. Unlocks only roll while a hand is still locked.")]
        public float machineWeight = 40f, handLevelWeight = 25f, itemWeight = 20f, towerSlotWeight = 6f, machineSlotWeight = 6f, unlockWeight = 3f;
        public int handLevelCost = 4;
        [Tooltip("Slot prices: base + step for every slot of that kind bought before.")]
        public int towerSlotCost = 8, machineSlotCost = 8, slotCostStep = 4;
        [Tooltip("Rare and expensive: unlocks Four of a Kind or Straight Flush.")]
        public int unlockCost = 20;
        [Tooltip("Reroll price at the start of each shop turn, and how much it goes up per reroll (Balatro: 5, +1).")]
        public int rerollCost = 3, rerollCostStep = 1;
        [Tooltip("One-use items the player can hold at once.")]
        public int itemSlots = 4;
        [Tooltip("Shop items (one use). The old 7 plus the linked items and tickets from the tracker (sheets Shop and Linked items).")]
        public ItemType[] items = MachineCatalog.Items();

        [Header("Shop rework (PokerTD_Design.xlsx, sheet Shop; Wong 2026-11-25)")]
        [Tooltip("Offers per zone at the start of the run: machines, items, upgrades. All three are rerolled.")]
        public int shopMachineSlots = 2, shopItemSlots = 2, shopUpgradeSlots = 1;
        [Tooltip("Most offers a zone can have. A Stall upgrade stops appearing once its zone is at this number.")]
        public int shopSlotMax = 3;
        [Tooltip("Chance per machine slot (Balatro: Uncommon 25%, Rare 5%; Common is the rest).")]
        [Range(0f, 1f)] public float uncommonChance = 0.2f, rareChance = 0.025f;   // Wong 2026-11-26: 25% / 5% -> 20% / 2.5%
        [Tooltip("Lucky Charm adds this to the Rare chance (0.02 = 5% -> 7%). Fair Odds adds this to the Uncommon chance (0.05 = 25% -> 30%).")]
        public float luckyCharmBonus = 0.02f, fairOddsBonus = 0.05f;
        [Tooltip("Upgrade prices ($, drafts): Machine / Item / Upgrade Stall, Reroll Discount, Lucky Charm, Fair Odds.")]
        public int stallCost = 10, rerollDiscountCost = 8, luckyCharmCost = 10, fairOddsCost = 8;
        [Tooltip("Chance weights of the new upgrades in the upgrade zone (drafts; hand level 25, slots 6, unlock 3 are above).")]
        public float stallWeight = 4f, rerollDiscountWeight = 4f, luckyCharmWeight = 3f, fairOddsWeight = 3f;
        [Tooltip("Reroll Discount lowers the first reroll price by $1 per buy, down to this price.")]
        public int rerollFloor = 1;
        [Tooltip("Selling a placed machine gives back this part of its cost (Balatro: half).")]
        [Range(0f, 1f)] public float sellBack = 0.5f;

        [Header("Item rarity weights (PokerTD_Design.xlsx, sheet Shop part 4; drafts 2026-11-26)")]
        [Tooltip("Chance weight of an item by its rarity. Chance of one item = its weight / sum of all weights. 0 = never in the shop (Legendary).")]
        public float itemWeightCommon = 10f, itemWeightUncommon = 5f, itemWeightRare = 2f, itemWeightLegendary = 0f;

        /// <summary>Shop weight of an item: its own weight when set, else the weight of its rarity.</summary>
        public float ItemWeight(ItemType it)
        {
            if (it == null) return 0f;
            if (it.weight > 0f) return it.weight;
            switch (it.rarity)
            {
                case Rarity.Common: return itemWeightCommon;
                case Rarity.Uncommon: return itemWeightUncommon;
                case Rarity.Rare: return itemWeightRare;
                default: return itemWeightLegendary;
            }
        }

        [Header("Turns")]
        [Tooltip("Cards dealt each battle turn (Balatro hand size: 8).")]
        public int baseHandSize = 8;
        [Tooltip("Extra cards for each tower slot above the base hand size.")]
        public int cardsPerExtraTower = 2;
        [Tooltip("Off: a card that is already on the enemy does not restart its burst timer.")]
        public bool sameCardResetsTimer = false;
        [Tooltip("Towers aim first at enemies that do not carry their card yet.")]
        public bool aimAtUnmarked = true;
        [Tooltip("Discards per battle turn (Balatro starts with 3).")]
        public int discardsPerTurn = 3;
        [Tooltip("How many towers may stand on the map at the start. More can be bought later.")]
        public int startTowerLimit = 5;
        [Tooltip("Seconds for the board to sink into the shop and rise again.")]
        public float boardMoveSeconds = 0.9f;

        [Header("Player")]
        public int startLives = 20;
        public int startGold = 15;
        [Tooltip("Gold after each wave: base + per ante (sheet Inputs).")]
        public int waveGold = 4;
        public int waveGoldPerAnte = 1;

        public HandStats Stats(HandType hand)
        {
            foreach (var h in hands) if (h.hand == hand) return h;
            return hands[0];
        }

        /// <summary>8 cards; above 8 tower slots, 2 more per slot.</summary>
        public int HandSize(int towerLimit) => baseHandSize + cardsPerExtraTower * Mathf.Max(0, towerLimit - baseHandSize);

        public float WaitAfter(int marks) => marks <= 0 ? markWait[0] : markWait[Mathf.Min(marks, markWait.Length) - 1];
    }
}
