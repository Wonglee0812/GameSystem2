using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PokerTD
{
    /// <summary>
    /// Damage of one burst = chips x mult (sheet Burst in PokerTD_Design.xlsx).
    /// Chips = base chips x (1 + chips per level x (level - 1)); mult = base mult.
    /// Then every buff machine that reaches the last tower is applied one by one, in
    /// ring order (ring 1 first; same ring: built first). Locked hands count as High Card.
    /// Machine effects (PokerTD_Design.xlsx, sheet Machines):
    /// - conditions read the burst (suit count, hand type), the run (money, lives lost) or the board
    ///   (towers, empty tower slots, cards left in the hand, the ring of the tower);
    /// - order effects: Echo makes the next machine in the order trigger twice; Mirror copies the
    ///   machine just before it (Blueprint in Balatro); Royal Engine adds xMult after every Common machine;
    /// - scaling machines keep stacks on their own copy (TDConfig.BuffType.stacks), see TDGame for the hooks.
    /// </summary>
    public static class DamageCalc
    {
        public struct Result { public HandType hand; public float chips; public float mult; public float damage; }

        /// <summary>One buff on a tower: which machine, and in which of its rings the tower stands.</summary>
        public struct Buff { public BuffMachine machine; public int ring; }

        /// <summary>The burst that is being worked out.</summary>
        struct Ctx { public HandType hand; public IReadOnlyList<Card> cards; public bool real; public Vector3 at; }

        /// <summary>Damage of a burst of these cards, with the buffs of the tower that added the last card.
        /// real = false: only work out the number (no Level Press roll).</summary>
        public static Result Burst(IReadOnlyList<Card> cards, Tower lastTower, bool real = true)
        {
            var hand = Counted(HandEvaluator.Evaluate(cards));
            Start(hand, out float chips, out float mult);
            var ctx = new Ctx { hand = hand, cards = cards, real = real, at = lastTower != null ? lastTower.transform.position : Vector3.zero };
            var list = BuffsOn(lastTower);
            Run(list, ctx, ref chips, ref mult);
            return new Result { hand = hand, chips = chips, mult = mult, damage = chips * mult };
        }

        /// <summary>The buffs that reach a tower, sorted in the order they are applied.
        /// Suit Field and Scavenger are left out: they work on enemies or on the player.</summary>
        public static List<Buff> BuffsOn(Tower tower)
        {
            var list = new List<Buff>();
            if (tower == null) return list;
            foreach (var m in BuffMachine.All)
            {
                if (m == null || m.Type == null || !m.Type.BuffsTowers) continue;
                int ring = m.RingOf(tower.transform.position);
                if (ring > 0) list.Add(new Buff { machine = m, ring = ring });
            }
            // ring 1 first; same ring: the machine built first goes first
            list.Sort((a, b) => a.ring != b.ring ? a.ring.CompareTo(b.ring) : a.machine.BuildOrder.CompareTo(b.machine.BuildOrder));
            return list;
        }

        /// <summary>The machine whose effect a Mirror at index i copies (the one just before it, skipping
        /// other Mirrors), or -1 when there is none.</summary>
        public static int MirrorSource(List<Buff> list, int i)
        {
            int j = i - 1;
            while (j >= 0 && list[j].machine.Type.kind == TDConfig.BuffKind.Mirror) j--;
            return j;
        }

        static void Run(List<Buff> list, Ctx ctx, ref float chips, ref float mult)
        {
            // Royal Engine: every Common machine that triggers on this tower also gives xMult (Baseball Card)
            var royals = new List<TDConfig.BuffType>();
            foreach (var b in list) if (b.machine.Type.kind == TDConfig.BuffKind.RoyalEngine) royals.Add(b.machine.Type);

            int extra = 0;   // extra triggers for the next machine, from Echo
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                int times = 1 + extra;
                extra = 0;
                var effect = b.machine.Type;
                if (effect.kind == TDConfig.BuffKind.Mirror)
                {
                    int src = MirrorSource(list, i);
                    if (src < 0) continue;   // nothing to copy
                    effect = list[src].machine.Type;
                }
                for (int t = 0; t < times; t++)
                {
                    if (effect.kind == TDConfig.BuffKind.Echo) { extra++; continue; }
                    Apply(effect, b.ring, ctx, ref chips, ref mult);
                    if (b.machine.Type.rarity == TDConfig.Rarity.Common)
                        foreach (var r in royals) mult *= r.value;
                }
            }
        }

        static int SuitCount(IReadOnlyList<Card> cards, int suit)
        {
            int n = 0;
            if (cards != null) foreach (var c in cards) if ((int)c.suit == suit) n++;
            return n;
        }

        static bool HasPair(IReadOnlyList<Card> cards)
        {
            if (cards == null) return false;
            for (int i = 0; i < cards.Count; i++)
                for (int j = i + 1; j < cards.Count; j++)
                    if (cards[i].rank == cards[j].rank) return true;
            return false;
        }

        /// <summary>Lives lost this run (Last Stand).</summary>
        public static int LivesLost => Mathf.Max(0, TDGame.Instance.config.startLives - TDGame.Instance.Lives);
        public static int EmptyTowerSlots => Mathf.Max(0, TDGame.Instance.TowerLimit - Tower.All.Count);

        static void Apply(TDConfig.BuffType m, int ring, Ctx ctx, ref float chips, ref float mult)
        {
            var game = TDGame.Instance;
            float v = m.value;
            switch (m.kind)
            {
                case TDConfig.BuffKind.AddChips:     chips += v; break;
                case TDConfig.BuffKind.PercentChips: chips *= 1f + v; break;
                case TDConfig.BuffKind.AddMult:      mult += v; break;
                case TDConfig.BuffKind.XMult:        mult *= v; break;
                case TDConfig.BuffKind.SuitMult:     mult += v * SuitCount(ctx.cards, m.param); break;
                case TDConfig.BuffKind.PairMult:     if (HasPair(ctx.cards)) mult += v; break;
                case TDConfig.BuffKind.Vault:        chips += v * Mathf.Max(0, game.Gold); break;
                case TDConfig.BuffKind.Snowball:     mult += v * m.stacks; break;
                case TDConfig.BuffKind.HandFurnace:  if (m.param >= 0 && HandEvaluator.Contains(ctx.cards, (HandType)m.param)) mult *= v; break;
                case TDConfig.BuffKind.Overclock:    mult += v; break;
                case TDConfig.BuffKind.RingAmp:      mult += v * ring; break;
                case TDConfig.BuffKind.LastStand:    mult *= 1f + v * LivesLost; break;
                case TDConfig.BuffKind.ShredderEngine:
                case TDConfig.BuffKind.Madness:
                case TDConfig.BuffKind.Reaper:       mult *= 1f + v * m.stacks; break;
                case TDConfig.BuffKind.Alchemist:    mult += v * m.stacks; break;
                case TDConfig.BuffKind.Garrison:     mult += v * Tower.All.Count; break;
                case TDConfig.BuffKind.Stencil:      chips += v * EmptyTowerSlots; mult += m.value2 * EmptyTowerSlots; break;
                case TDConfig.BuffKind.OpenHand:     chips += v * game.Hand.Cards.Count; break;
                case TDConfig.BuffKind.LevelPress:
                    if (ctx.real && Random.value < v) game.LevelPressHit(ctx.hand, ctx.at);
                    break;
                // Echo, Mirror and Royal Engine work in Run; Suit Field and Scavenger never reach a tower
            }
        }

        /// <summary>Colours for chips and mult in tooltips (blue chips, red mult, like Balatro; Wong, 2026-11-25).</summary>
        public const string ChipsHex = "#4FA8FF", MultHex = "#FF5A4E";
        static string Ch(string t) => $"<color={ChipsHex}>{t}</color>";
        static string Mu(string t) => $"<color={MultHex}>{t}</color>";

        /// <summary>What a machine gives right now, for tooltips ("+6 Mult", "x1.5 Mult", "x2 Mult if Flush").</summary>
        public static string Now(TDConfig.BuffType m, int ring = 0)
        {
            var game = TDGame.Instance;
            float v = m.value;
            switch (m.kind)
            {
                case TDConfig.BuffKind.AddChips: return Ch($"+{v:0.#} Chips");
                case TDConfig.BuffKind.PercentChips: return Ch($"+{v * 100f:0}% Chips");
                case TDConfig.BuffKind.AddMult: return Mu($"+{v:0.#} Mult");
                case TDConfig.BuffKind.XMult: return Mu($"x{v:0.##} Mult");
                case TDConfig.BuffKind.SuitMult: return UI.Loc.T("now.SuitMult", "{0} per {1} card", Mu($"+{v:0.#} Mult"), TDConfig.BuffType.SuitOne(m.param));
                case TDConfig.BuffKind.PairMult: return UI.Loc.T("now.PairMult", "{0} with a Pair", Mu($"+{v:0.#} Mult"));
                case TDConfig.BuffKind.Vault: return UI.Loc.T("now.Vault", "{0} (${1})", Ch($"+{v * Mathf.Max(0, game.Gold):0} Chips"), game.Gold);
                case TDConfig.BuffKind.Snowball: return UI.Loc.T("now.Snowball", "{0} ({1} waves)", Mu($"+{v * m.stacks:0.#} Mult"), $"{m.stacks:0}");
                case TDConfig.BuffKind.HandFurnace: return UI.Loc.T("now.HandFurnace", "{0} if it contains {1}", Mu($"x{v:0.##} Mult"), m.param >= 0 ? HandEvaluator.Name((HandType)m.param) : "?");
                case TDConfig.BuffKind.Overclock: return UI.Loc.T("now.Overclock", "{0} (1 in {1} to break)", Mu($"+{v:0.#} Mult"), $"{m.value2:0}");
                case TDConfig.BuffKind.Echo: return UI.Loc.T("now.Echo", "next machine triggers twice");
                case TDConfig.BuffKind.RingAmp: return ring > 0 ? UI.Loc.T("now.RingAmp.ring", "{0} (ring {1})", Mu($"+{v * ring:0.#} Mult"), ring) : UI.Loc.T("now.RingAmp.free", "{0} x ring", Mu($"+{v:0.#} Mult"));
                case TDConfig.BuffKind.Mirror: return UI.Loc.T("now.Mirror", "copies the machine before it");
                case TDConfig.BuffKind.RoyalEngine: return UI.Loc.T("now.RoyalEngine", "{0} after each Common machine", Mu($"x{v:0.##} Mult"));
                case TDConfig.BuffKind.LastStand: return UI.Loc.T("now.LastStand", "{0} ({1} lives lost)", Mu($"x{1f + v * LivesLost:0.##} Mult"), LivesLost);
                case TDConfig.BuffKind.ShredderEngine: return UI.Loc.T("now.ShredderEngine", "{0} ({1} cards destroyed)", Mu($"x{1f + v * m.stacks:0.##} Mult"), $"{m.stacks:0}");
                case TDConfig.BuffKind.Madness: return Mu($"x{1f + v * m.stacks:0.##} Mult");
                case TDConfig.BuffKind.Reaper: return UI.Loc.T("now.Reaper", "{0} ({1} kills this wave)", Mu($"x{1f + v * m.stacks:0.##} Mult"), $"{m.stacks:0}");
                case TDConfig.BuffKind.Scavenger: return game.Lives < m.value2 ? UI.Loc.T("now.Scavenger.on", "active: 1 item per wave") : UI.Loc.T("now.Scavenger.off", "works below {0} lives", $"{m.value2:0}");
                case TDConfig.BuffKind.LevelPress: return UI.Loc.T("now.LevelPress", "1 in {0}: level up the hand", $"{(v > 0f ? 1f / v : 0f):0}");
                case TDConfig.BuffKind.Alchemist: return UI.Loc.T("now.Alchemist", "{0} ({1} items used)", Mu($"+{v * m.stacks:0.#} Mult"), $"{m.stacks:0}");
                case TDConfig.BuffKind.Garrison: return UI.Loc.T("now.Garrison", "{0} ({1} towers)", Mu($"+{v * Tower.All.Count:0.#} Mult"), Tower.All.Count);
                case TDConfig.BuffKind.Stencil: return UI.Loc.T("now.Stencil", "{0} {1} ({2} empty)", Ch($"+{v * EmptyTowerSlots:0} Chips"), Mu($"+{m.value2 * EmptyTowerSlots:0.#} Mult"), EmptyTowerSlots);
                case TDConfig.BuffKind.OpenHand: return UI.Loc.T("now.OpenHand", "{0} ({1} in hand)", Ch($"+{v * game.Hand.Cards.Count:0} Chips"), game.Hand.Cards.Count);
                case TDConfig.BuffKind.SuitField: return UI.Loc.T("now.SuitField", "ring 1 marks become {0}", TDConfig.BuffType.SuitName(m.param));
                default: return m.name;
            }
        }

        /// <summary>Full tooltip of a machine: name, rarity, effect text and what it gives now.</summary>
        public static string MachineTip(TDConfig.BuffType m, string extra = null)
        {
            var sb = new StringBuilder();
            string effect = m.Effect;
            sb.Append($"<b>{m.DisplayName.ToUpper()}</b>  <size=80%>{m.RarityTag}</size>\n<size=80%>{effect}{(effect.EndsWith(".") ? "" : ".")}");
            if (TDGame.Instance != null) sb.Append($"\n<color=#BBBBBB>{UI.Loc.T("tip.now", "Now:")}</color> {Now(m)}");
            if (!string.IsNullOrEmpty(extra)) sb.Append("\n" + extra);
            sb.Append("</size>");
            return sb.ToString();
        }

        /// <summary>Text for the tower hover panel: only the buffs on this tower, in the order they are applied
        /// (Wong, 2026-11-25: the example burst was too much). Chips buffs in blue, mult buffs in red.</summary>
        public static string Explain(Tower tower)
        {
            var sb = new StringBuilder();
            sb.Append($"<b>{tower.Type.name}</b>   {(tower.HasCard ? tower.Card.ToString() : UI.Loc.T("tower.nocard", "no card"))}\n");
            var buffs = BuffsOn(tower);
            if (buffs.Count == 0) { sb.Append($"<size=85%><color=#BBBBBB>{UI.Loc.T("tower.nobuff", "No buff machine reaches this tower.")}</color></size>"); return sb.ToString(); }
            sb.Append($"<size=85%><color=#BBBBBB>{UI.Loc.T("tower.order", "Buff order")}</color>");
            bool echo = false;
            for (int i = 0; i < buffs.Count; i++)
            {
                var b = buffs[i];
                var m = b.machine.Type;
                string what;
                if (m.kind == TDConfig.BuffKind.Mirror)
                {
                    int src = MirrorSource(buffs, i);
                    what = src < 0 ? $"<color=#BBBBBB>{UI.Loc.T("tower.nothing", "nothing to copy")}</color>" : UI.Loc.T("tower.copies", "copies {0}: {1}", buffs[src].machine.Type.DisplayName, Now(buffs[src].machine.Type, b.ring));
                }
                else what = Now(m, b.ring);
                sb.Append($"\n{i + 1}.  {m.DisplayName}  {what}{(echo ? "  <color=#B9A8FF>x2 (Echo)</color>" : "")}");
                echo = m.kind == TDConfig.BuffKind.Echo;
            }
            sb.Append("</size>");
            return sb.ToString();
        }

        static HandType Counted(HandType hand) => TDGame.Instance.IsUnlocked(hand) ? hand : HandType.HighCard;

        static void Start(HandType hand, out float chips, out float mult)
        {
            var game = TDGame.Instance;
            var s = game.config.Stats(hand);
            chips = s.chips * (1f + s.chipsPerLevel * (game.Level(hand) - 1));
            mult = s.mult;
        }
    }
}
