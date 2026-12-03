using UnityEngine;

namespace PokerTD
{
    public enum OfferKind
    {
        Machine, HandLevel, TowerSlot, MachineSlot, Item, Unlock,
        // shop upgrades (sheet Shop, part 2; Wong 2026-11-25)
        MachineStall, ItemStall, UpgradeStall, RerollDiscount, LuckyCharm, FairOdds
    }

    public enum ItemKind
    {
        Slow, ExtraDiscard, BurstMarked, Freeze, HandLevel, TowerSlot, MachineSlot,
        // linked items: work on the cards selected in the hand (sheet Linked items)
        Shredder, HeartDye, DiamondDye, ClubDye, SpadeDye, RankUp, RankDown,
        // tickets (sheet Shop, part 3)
        RareTicket, UncommonTicket
    }

    /// <summary>
    /// One thing for sale in the shop turn. The shop rolls a mixed row of these by weight
    /// (TDConfig, header Shop): buff machines, hand upgrades (like Balatro's Planet cards),
    /// extra tower or machine slots, one-use items and, rarely, the unlock of a locked hand.
    /// </summary>
    public class ShopOffer
    {
        public OfferKind kind;
        public TDConfig.BuffType machine;      // Machine
        public HandType hand;                   // HandLevel, Unlock
        public TDConfig.ItemType item;          // Item

        /// <summary>Upgrades live in the third shop zone (everything that is not a machine or an item).</summary>
        public bool IsUpgrade => kind != OfferKind.Machine && kind != OfferKind.Item;

        /// <summary>Tooltip text for the shop upgrades (sheet Shop, part 2).</summary>
        public string UpgradeText(TDGame game)
        {
            var c = game.config;
            switch (kind)
            {
                case OfferKind.MachineStall: return UI.Loc.T("upgrade.U05", "+1 machine slot in the shop (now {0}, max {1}).", game.ShopMachineSlots, c.shopSlotMax);
                case OfferKind.ItemStall: return UI.Loc.T("upgrade.U06", "+1 item slot in the shop (now {0}, max {1}).", game.ShopItemSlots, c.shopSlotMax);
                case OfferKind.UpgradeStall: return UI.Loc.T("upgrade.U07", "+1 upgrade slot in the shop (now {0}, max {1}).", game.ShopUpgradeSlots, c.shopSlotMax);
                case OfferKind.RerollDiscount: return UI.Loc.T("upgrade.U08", "Rerolls cost $1 less (first reroll now ${0}, lowest ${1}).", game.RerollBase, c.rerollFloor);
                case OfferKind.LuckyCharm: return UI.Loc.T("upgrade.U09", "Rare machine chance {0}% -> {1}%. One buy.", $"{game.RareChance * 100f:0.#}", $"{(game.RareChance + c.luckyCharmBonus) * 100f:0.#}");
                case OfferKind.FairOdds: return UI.Loc.T("upgrade.U10", "Uncommon machine chance {0}% -> {1}%. One buy.", $"{game.UncommonChance * 100f:0.#}", $"{(game.UncommonChance + c.fairOddsBonus) * 100f:0.#}");
                default: return null;
            }
        }

        /// <summary>Price right now. Slot prices go up after each slot bought.</summary>
        public int Cost(TDGame game)
        {
            var c = game.config;
            switch (kind)
            {
                case OfferKind.Machine: return machine.cost;
                case OfferKind.HandLevel: return c.handLevelCost;
                case OfferKind.TowerSlot: return c.towerSlotCost + c.slotCostStep * game.TowerSlotsBought;
                case OfferKind.MachineSlot: return c.machineSlotCost + c.slotCostStep * game.MachineSlotsBought;
                case OfferKind.Item: return item.cost;
                case OfferKind.MachineStall:
                case OfferKind.ItemStall:
                case OfferKind.UpgradeStall: return c.stallCost;
                case OfferKind.RerollDiscount: return c.rerollDiscountCost;
                case OfferKind.LuckyCharm: return c.luckyCharmCost;
                case OfferKind.FairOdds: return c.fairOddsCost;
                default: return c.unlockCost;
            }
        }

        public string Title
        {
            get
            {
                switch (kind)
                {
                    case OfferKind.Machine: return machine.DisplayName;
                    case OfferKind.HandLevel: return UI.Loc.T("title.handlevel", "{0} +1 level", HandEvaluator.Name(hand));
                    case OfferKind.TowerSlot: return UI.Loc.T("title.towerslot", "+1 tower slot");
                    case OfferKind.MachineSlot: return UI.Loc.T("title.machineslot", "+1 machine slot");
                    case OfferKind.Item: return item.name;
                    case OfferKind.MachineStall: return "Machine Stall";
                    case OfferKind.ItemStall: return "Item Stall";
                    case OfferKind.UpgradeStall: return "Upgrade Stall";
                    case OfferKind.RerollDiscount: return "Reroll Discount";
                    case OfferKind.LuckyCharm: return "Lucky Charm";
                    case OfferKind.FairOdds: return "Fair Odds";
                    default: return UI.Loc.T("title.unlock", "Unlock {0}", HandEvaluator.Name(hand));
                }
            }
        }

        public string Label
        {
            get
            {
                switch (kind)
                {
                    case OfferKind.Machine: return "buff machine";
                    case OfferKind.HandLevel: return "hand upgrade";
                    case OfferKind.TowerSlot:
                    case OfferKind.MachineSlot: return "slot · uncommon";
                    case OfferKind.Item: return "item · " + item.description;
                    case OfferKind.Unlock: return "unlock · rare";
                    default: return "shop upgrade";
                }
            }
        }

        public Color Color
        {
            get
            {
                switch (kind)
                {
                    case OfferKind.Machine: return machine.color;
                    case OfferKind.HandLevel: return new Color(0.45f, 0.75f, 1f);
                    case OfferKind.TowerSlot:
                    case OfferKind.MachineSlot: return new Color(0.5f, 0.9f, 0.5f);
                    case OfferKind.Item: return new Color(1f, 0.85f, 0.4f);
                    case OfferKind.Unlock: return new Color(1f, 0.45f, 0.85f);
                    default: return new Color(0.75f, 0.6f, 1f);
                }
            }
        }
    }
}
