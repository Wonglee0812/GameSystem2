using UnityEngine;

namespace PokerTD
{
    /// <summary>
    /// Default lists for TDConfig: the 28 buff machines and the shop items. The numbers are the draft
    /// values of the tracker Desktop/GameSystem/02_Progression/2_Design/PokerTD_Design.xlsx (sheets Machines, Shop and
    /// Linked items, Wong 2026-11-25). TDConfig.asset holds a copy that can be changed in the Inspector;
    /// "Poker TD/Reset Machines And Items" copies these defaults into the asset again.
    /// </summary>
    public static class MachineCatalog
    {
        static TDConfig.BuffType M(string id, string name, TDConfig.BuffKind kind, TDConfig.Rarity rarity, float value, int cost, Color color, float value2 = 0f, int param = -1) =>
            new TDConfig.BuffType { id = id, name = name, kind = kind, rarity = rarity, value = value, value2 = value2, param = param, cost = cost, color = color };

        public static TDConfig.BuffType[] Machines()
        {
            const TDConfig.Rarity C = TDConfig.Rarity.Common, U = TDConfig.Rarity.Uncommon, R = TDConfig.Rarity.Rare;
            return new[]
            {
                // the four old machines first: their card art is Machine_0 to Machine_3
                M("M01", "Chip Press",      TDConfig.BuffKind.AddChips,       C, 50f,   6, new Color(0.3f, 0.55f, 1f)),
                M("M03", "Chip Booster",    TDConfig.BuffKind.PercentChips,   C, 0.25f, 7, new Color(0.3f, 0.85f, 0.9f)),
                M("M02", "Mult Coil",       TDConfig.BuffKind.AddMult,        C, 4f,    6, new Color(1f, 0.35f, 0.3f)),
                M("M10", "xMult Core",      TDConfig.BuffKind.XMult,          U, 1.5f,  9, new Color(0.95f, 0.3f, 0.75f)),
                M("M04", "Heart Lens",      TDConfig.BuffKind.SuitMult,       C, 3f,    5, new Color(0.95f, 0.3f, 0.4f),  0f, (int)Suit.Hearts),
                M("M05", "Diamond Lens",    TDConfig.BuffKind.SuitMult,       C, 3f,    5, new Color(1f, 0.6f, 0.25f),    0f, (int)Suit.Diamonds),
                M("M06", "Club Lens",       TDConfig.BuffKind.SuitMult,       C, 3f,    5, new Color(0.35f, 0.75f, 0.4f), 0f, (int)Suit.Clubs),
                M("M07", "Spade Lens",      TDConfig.BuffKind.SuitMult,       C, 3f,    5, new Color(0.55f, 0.55f, 0.8f), 0f, (int)Suit.Spades),
                M("M08", "Twin Coil",       TDConfig.BuffKind.PairMult,       C, 8f,    5, new Color(1f, 0.5f, 0.6f)),
                M("M09", "Vault",           TDConfig.BuffKind.Vault,          C, 2f,    5, new Color(0.45f, 0.85f, 0.45f)),
                M("M11", "Snowball",        TDConfig.BuffKind.Snowball,       U, 2f,    7, new Color(0.75f, 0.9f, 1f)),
                M("M12", "Hand Furnace",    TDConfig.BuffKind.HandFurnace,    U, 2f,    7, new Color(1f, 0.45f, 0.15f)),
                M("M13", "Overclock",       TDConfig.BuffKind.Overclock,      U, 15f,   7, new Color(1f, 0.22f, 0.22f), 6f),
                M("M14", "Echo",            TDConfig.BuffKind.Echo,           U, 2f,    7, new Color(0.6f, 0.5f, 1f)),
                M("M15", "Ring Amp",        TDConfig.BuffKind.RingAmp,        U, 2f,    7, new Color(0.95f, 0.55f, 0.95f)),
                M("M16", "Mirror",          TDConfig.BuffKind.Mirror,         R, 1f,    9, new Color(0.85f, 0.95f, 1f)),
                M("M17", "Royal Engine",    TDConfig.BuffKind.RoyalEngine,    R, 1.25f, 9, new Color(0.95f, 0.75f, 0.2f)),
                M("M18", "Last Stand",      TDConfig.BuffKind.LastStand,      U, 0.25f, 7, new Color(0.8f, 0.15f, 0.2f)),
                M("M19", "Shredder Engine", TDConfig.BuffKind.ShredderEngine, R, 0.5f,  9, new Color(0.65f, 0.65f, 0.65f)),
                M("M20", "Madness Core",    TDConfig.BuffKind.Madness,        U, 0.5f,  7, new Color(0.7f, 0.2f, 0.9f)),
                M("M21", "Scavenger",       TDConfig.BuffKind.Scavenger,      R, 1f,    9, new Color(0.6f, 0.75f, 0.35f), 5f),
                M("M22", "Level Press",     TDConfig.BuffKind.LevelPress,     U, 0.25f, 7, new Color(0.45f, 0.75f, 1f)),
                M("M23", "Alchemist",       TDConfig.BuffKind.Alchemist,      U, 2f,    7, new Color(0.3f, 0.9f, 0.75f)),
                M("M24", "Garrison",        TDConfig.BuffKind.Garrison,       C, 3f,    5, new Color(0.8f, 0.62f, 0.45f)),
                M("M25", "Stencil",         TDConfig.BuffKind.Stencil,        U, 20f,   7, new Color(0.92f, 0.92f, 0.92f), 2f),
                M("M26", "Open Hand",       TDConfig.BuffKind.OpenHand,       C, 10f,   5, new Color(1f, 0.75f, 0.6f)),
                M("M27", "Suit Field",      TDConfig.BuffKind.SuitField,      R, 1f,    9, new Color(0.4f, 0.95f, 0.95f)),
                M("M28", "Reaper",          TDConfig.BuffKind.Reaper,         U, 0.25f, 7, new Color(0.45f, 0.45f, 0.6f)),
            };
        }

        public static TDConfig.ItemType[] Items() => new[]
        {
            new TDConfig.ItemType { kind = ItemKind.Slow,         rarity = TDConfig.Rarity.Common, name = "Slow",           cost = 3,  value = 0.5f, seconds = 5f, description = "all enemies half speed 5s" },
            new TDConfig.ItemType { kind = ItemKind.ExtraDiscard, rarity = TDConfig.Rarity.Common, name = "Extra discard",  cost = 2,  value = 1f,  description = "+1 discard this turn" },
            new TDConfig.ItemType { kind = ItemKind.BurstMarked,  rarity = TDConfig.Rarity.Uncommon, name = "Detonate",       cost = 4,  description = "burst every marked enemy now" },
            new TDConfig.ItemType { kind = ItemKind.Freeze,       rarity = TDConfig.Rarity.Common, name = "Freeze",         cost = 3,  seconds = 4f, description = "stop the front enemy 4s" },
            new TDConfig.ItemType { kind = ItemKind.HandLevel,    rarity = TDConfig.Rarity.Uncommon, name = "Hand manual",    cost = 6,  description = "+1 level to a hand you pick" },
            new TDConfig.ItemType { kind = ItemKind.TowerSlot,    rarity = TDConfig.Rarity.Rare, name = "Tower permit",   cost = 10, description = "+1 tower slot" },
            new TDConfig.ItemType { kind = ItemKind.MachineSlot,  rarity = TDConfig.Rarity.Rare, name = "Machine permit", cost = 10, description = "+1 machine slot" },
            // linked items (sheet Linked items): select cards in your hand first, then use the item
            new TDConfig.ItemType { kind = ItemKind.Shredder,     rarity = TDConfig.Rarity.Uncommon, name = "Shredder",       cost = 5, value = 2f, description = "destroy 1-2 selected hand cards from your deck for the rest of the run" },
            new TDConfig.ItemType { kind = ItemKind.HeartDye,     rarity = TDConfig.Rarity.Common, name = "Heart Dye",      cost = 4, value = 3f, description = "up to 3 selected hand cards become Hearts for the rest of the run" },
            new TDConfig.ItemType { kind = ItemKind.DiamondDye,   rarity = TDConfig.Rarity.Common, name = "Diamond Dye",    cost = 4, value = 3f, description = "up to 3 selected hand cards become Diamonds for the rest of the run" },
            new TDConfig.ItemType { kind = ItemKind.ClubDye,      rarity = TDConfig.Rarity.Common, name = "Club Dye",       cost = 4, value = 3f, description = "up to 3 selected hand cards become Clubs for the rest of the run" },
            new TDConfig.ItemType { kind = ItemKind.SpadeDye,     rarity = TDConfig.Rarity.Common, name = "Spade Dye",      cost = 4, value = 3f, description = "up to 3 selected hand cards become Spades for the rest of the run" },
            new TDConfig.ItemType { kind = ItemKind.RankUp,       rarity = TDConfig.Rarity.Common, name = "Rank Up",        cost = 3, value = 2f, description = "+1 rank to up to 2 selected hand cards (A becomes 2)" },
            new TDConfig.ItemType { kind = ItemKind.RankDown,     rarity = TDConfig.Rarity.Common, name = "Rank Down",      cost = 3, value = 2f, description = "-1 rank to up to 2 selected hand cards (2 becomes A)" },
            // tickets (sheet Shop, part 3)
            new TDConfig.ItemType { kind = ItemKind.RareTicket,     rarity = TDConfig.Rarity.Rare, name = "Rare Ticket",     cost = 6, description = "your next shop roll has at least 1 Rare machine" },
            new TDConfig.ItemType { kind = ItemKind.UncommonTicket, rarity = TDConfig.Rarity.Uncommon, name = "Uncommon Ticket", cost = 4, description = "your next shop roll has at least 1 Uncommon machine" },
        };
    }
}
