using System;
using System.Collections.Generic;
using UnityEngine;

namespace PokerTD
{
    /// <summary>
    /// The run: lives, gold, ante and wave, hand levels and unlocks, and the phase.
    /// Two turns, like Unrailed 2: after a wave the board sinks and the shop comes up
    /// (Shop); Continue brings the board back, the cards are dealt and the player builds
    /// and arranges towers (Deploy); Start Wave sends the enemies (Wave). The run is
    /// endless and ends when the base has no lives left.
    /// </summary>
    public class TDGame : MonoBehaviour
    {
        public enum Phase { Shop, Deploy, Wave, GameOver }

        public static TDGame Instance { get; private set; }
        public TDConfig config;

        public int Lives { get; private set; }
        public int Gold { get; private set; }
        /// <summary>Waves finished or started so far, 1-based for the current one.</summary>
        public int WaveNumber { get; private set; } = 1;
        public int Ante => (WaveNumber - 1) / config.wavesPerAnte + 1;
        public int WaveInAnte => (WaveNumber - 1) % config.wavesPerAnte + 1;
        public Phase Current { get; private set; } = Phase.Deploy;

        public event Action Changed;
        public CardHand Hand { get; } = new CardHand();
        /// <summary>How many towers may stand on the map.</summary>
        public int TowerLimit { get; private set; }
        public void RaiseTowerLimit(int amount = 1) { TowerLimit += amount; Changed?.Invoke(); }
        /// <summary>How many buff machines may stand on the map.</summary>
        public int MachineLimit { get; private set; }
        public void RaiseMachineLimit(int amount = 1) { MachineLimit += amount; Changed?.Invoke(); }

        /// <summary>Machines bought in the shop and not placed yet (placed in the Deploy phase).</summary>
        public readonly List<TDConfig.BuffType> MachineStock = new List<TDConfig.BuffType>();
        /// <summary>Random offers for sale in the current shop turn (mixed kinds, see ShopOffer).</summary>
        public readonly List<ShopOffer> Offers = new List<ShopOffer>();
        public int MachinesOwned => MachineStock.Count + BuffMachine.All.Count;
        /// <summary>The machine limit counts only machines placed on the board. The stock has no limit.</summary>
        public bool CanPlaceMachine => BuffMachine.All.Count < MachineLimit;
        /// <summary>Sells a machine that waits in the stock (right-click its button in Deploy). Same price as a placed one.</summary>
        public bool SellStock(int index)
        {
            if (Current != Phase.Deploy || index < 0 || index >= MachineStock.Count) return false;
            AddGold(SellValue(MachineStock[index]));
            MachineStock.RemoveAt(index);
            return true;
        }

        public int SellValue(TDConfig.BuffType buff) => Mathf.Max(1, Mathf.FloorToInt(buff.cost * config.sellBack));

        // ---------- early burst (test option) ----------

        /// <summary>Test switch for config.burstAtBestHand (starts with the config value, the HUD button flips it).</summary>
        public bool BurstAtBestHand { get; set; }

        /// <summary>Hand that really counts: a locked hand bursts as High Card.</summary>
        public HandType Effective(HandType hand) => IsUnlocked(hand) ? hand : HandType.HighCard;

        int bestFrame = -1;
        HandType bestHand;
        /// <summary>
        /// Best hand (after locks) that one enemy can get from the cards on the towers. An enemy holds at
        /// most 5 different cards, so every group of 1-5 tower cards is checked. Worked out once per frame.
        /// </summary>
        public HandType BestReachableHand
        {
            get
            {
                if (bestFrame == Time.frameCount) return bestHand;
                bestFrame = Time.frameCount;
                var cards = new List<Card>();
                foreach (var t in Tower.All) if (t.HasCard && !cards.Contains(t.Card)) cards.Add(t.Card);
                bestHand = HandType.HighCard;
                BestOf(cards, 0, new List<Card>(5));
                return bestHand;
            }
        }

        void BestOf(List<Card> cards, int from, List<Card> pick)
        {
            if (pick.Count > 0)
            {
                var h = Effective(HandEvaluator.Evaluate(pick));
                if (h > bestHand) bestHand = h;
            }
            if (pick.Count == 5) return;
            for (int i = from; i < cards.Count; i++)
            {
                pick.Add(cards[i]);
                BestOf(cards, i + 1, pick);
                pick.RemoveAt(pick.Count - 1);
            }
        }

        /// <summary>A wave may only start when at least one tower holds a card (towers without a card never shoot).</summary>
        public bool CanStartWave => Current == Phase.Deploy && Tower.All.Exists(t => t.HasCard);

        // ---------- shop (step 5) ----------

        public int TowerSlotsBought { get; private set; }
        public int MachineSlotsBought { get; private set; }
        /// <summary>Price of the next reroll. Back to RerollBase at every new shop turn.</summary>
        public int RerollCost { get; private set; }

        // shop rework (PokerTD_Design.xlsx, sheet Shop; Wong 2026-11-25)
        /// <summary>Offers per shop zone; each Stall upgrade adds one, up to config.shopSlotMax.</summary>
        public int ShopMachineSlots { get; private set; }
        public int ShopItemSlots { get; private set; }
        public int ShopUpgradeSlots { get; private set; }
        /// <summary>First reroll price of a shop turn (config.rerollCost minus Reroll Discounts, not below config.rerollFloor).</summary>
        public int RerollBase { get; private set; }
        public bool LuckyCharmBought { get; private set; }
        public bool FairOddsBought { get; private set; }
        /// <summary>Chance per machine slot after Lucky Charm / Fair Odds.</summary>
        public float RareChance => config.rareChance + (LuckyCharmBought ? config.luckyCharmBonus : 0f);
        public float UncommonChance => config.uncommonChance + (FairOddsBought ? config.fairOddsBonus : 0f);
        /// <summary>Tickets waiting for the next shop roll (Rare Ticket / Uncommon Ticket).</summary>
        public bool RareTicket { get; private set; }
        public bool UncommonTicket { get; private set; }

        /// <summary>One-use items held by the player (at most config.itemSlots).</summary>
        public readonly List<TDConfig.ItemType> Items = new List<TDConfig.ItemType>();
        public bool ItemSlotsFull => Items.Count >= config.itemSlots;

        public bool CanBuy(ShopOffer offer) =>
            Current == Phase.Shop && Gold >= offer.Cost(this) && !(offer.kind == OfferKind.Item && ItemSlotsFull);

        public bool BuyOffer(int index)
        {
            if (index < 0 || index >= Offers.Count) return false;
            var offer = Offers[index];
            if (!CanBuy(offer) || !TrySpend(offer.Cost(this))) return false;
            switch (offer.kind)
            {
                case OfferKind.Machine: MachineStock.Add(offer.machine); break;
                case OfferKind.HandLevel: levels[offer.hand] = Level(offer.hand) + 1; break;
                case OfferKind.TowerSlot: TowerSlotsBought++; TowerLimit++; break;
                case OfferKind.MachineSlot: MachineSlotsBought++; MachineLimit++; break;
                case OfferKind.Item: Items.Add(offer.item); break;
                case OfferKind.Unlock: unlocked.Add(offer.hand); break;
                case OfferKind.MachineStall: ShopMachineSlots = Mathf.Min(config.shopSlotMax, ShopMachineSlots + 1); break;
                case OfferKind.ItemStall: ShopItemSlots = Mathf.Min(config.shopSlotMax, ShopItemSlots + 1); break;
                case OfferKind.UpgradeStall: ShopUpgradeSlots = Mathf.Min(config.shopSlotMax, ShopUpgradeSlots + 1); break;
                case OfferKind.RerollDiscount:
                    RerollBase = Mathf.Max(config.rerollFloor, RerollBase - 1);
                    RerollCost = Mathf.Max(config.rerollFloor, RerollCost - 1);   // works in this shop turn too
                    break;
                case OfferKind.LuckyCharm: LuckyCharmBought = true; break;
                case OfferKind.FairOdds: FairOddsBought = true; break;
            }
            Offers.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        public bool Reroll()
        {
            if (Current != Phase.Shop || !TrySpend(RerollCost)) return false;
            RerollCost += config.rerollCostStep;
            RollOffers();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// A new row of offers (shop rework, Wong 2026-11-25): ShopMachineSlots machines, ShopItemSlots items and
        /// ShopUpgradeSlots upgrades; all three zones are rerolled. Each machine slot first rolls its rarity
        /// (Common 70 / Uncommon 25 / Rare 5, Balatro), then a machine of that rarity (no two of the same in one roll).
        /// A ticket makes sure the roll has at least one machine of its rarity.
        /// </summary>
        void RollOffers()
        {
            Offers.Clear();
            var rolled = new List<TDConfig.BuffType>();
            for (int i = 0; i < ShopMachineSlots; i++)
            {
                var m = RollMachine(RollRarity(), rolled);
                if (m != null) { rolled.Add(m.Base); Offers.Add(new ShopOffer { kind = OfferKind.Machine, machine = m }); }
            }
            ApplyTicket(ref rareTicketFlag, TDConfig.Rarity.Rare, rolled);
            ApplyTicket(ref uncommonTicketFlag, TDConfig.Rarity.Uncommon, rolled);
            RareTicket = rareTicketFlag; UncommonTicket = uncommonTicketFlag;

            var items = new List<TDConfig.ItemType>(config.items);
            for (int i = 0; i < ShopItemSlots; i++)
            {
                var it = PickItem(items);
                if (it == null) break;
                Offers.Add(new ShopOffer { kind = OfferKind.Item, item = it });
                items.Remove(it);   // no two of the same item in one roll
            }
            for (int i = 0; i < ShopUpgradeSlots; i++)
            {
                var o = RollUpgrade();
                if (o != null) Offers.Add(o);
            }
        }

        bool rareTicketFlag, uncommonTicketFlag;

        void ApplyTicket(ref bool flag, TDConfig.Rarity rarity, List<TDConfig.BuffType> rolled)
        {
            if (!flag) return;
            flag = false;
            int slot = -1;
            for (int i = 0; i < Offers.Count; i++)
            {
                if (Offers[i].kind != OfferKind.Machine) continue;
                if (Offers[i].machine.rarity == rarity) return;   // already there
                if (slot < 0 || Offers[i].machine.rarity == TDConfig.Rarity.Common) slot = i;   // replace a Common first
            }
            var m = RollMachine(rarity, rolled);
            if (m == null) return;
            if (slot >= 0) Offers[slot] = new ShopOffer { kind = OfferKind.Machine, machine = m };
            else Offers.Insert(0, new ShopOffer { kind = OfferKind.Machine, machine = m });
            rolled.Add(m.Base);
        }

        TDConfig.Rarity RollRarity()
        {
            float r = UnityEngine.Random.value;
            if (r < RareChance) return TDConfig.Rarity.Rare;
            if (r < RareChance + UncommonChance) return TDConfig.Rarity.Uncommon;
            return TDConfig.Rarity.Common;
        }

        /// <summary>A copy of a random machine of this rarity. Hand Furnace rolls an open hand (not High Card),
        /// Suit Field rolls a suit, when they appear in the shop.</summary>
        /// <summary>A random unlocked hand type, not High Card (Hand Furnace).</summary>
        int RollOpenHand()
        {
            var open = new List<HandType>();
            foreach (var h in config.hands) if (h.hand != HandType.HighCard && IsUnlocked(h.hand)) open.Add(h.hand);
            return open.Count > 0 ? (int)open[UnityEngine.Random.Range(0, open.Count)] : (int)HandType.Pair;
        }

        /// <summary>One item from the pool by weight (TDConfig.ItemWeight: rarity weight or the item's own).
        /// Items with weight 0 (Legendary) never come out. Null when nothing can come out.</summary>
        TDConfig.ItemType PickItem(List<TDConfig.ItemType> pool)
        {
            float total = 0f;
            foreach (var it in pool) total += Mathf.Max(0f, config.ItemWeight(it));
            if (total <= 0f) return null;
            float r = UnityEngine.Random.value * total;
            foreach (var it in pool)
            {
                float w = Mathf.Max(0f, config.ItemWeight(it));
                if (w <= 0f) continue;
                if (r < w) return it;
                r -= w;
            }
            for (int i = pool.Count - 1; i >= 0; i--) if (config.ItemWeight(pool[i]) > 0f) return pool[i];   // float rounding
            return null;
        }

        TDConfig.BuffType RollMachine(TDConfig.Rarity rarity, List<TDConfig.BuffType> skip)
        {
            var pool = new List<TDConfig.BuffType>();
            foreach (var b in config.buffs) if (b.rarity == rarity && !skip.Contains(b)) pool.Add(b);
            if (pool.Count == 0) foreach (var b in config.buffs) if (b.rarity == rarity) pool.Add(b);
            if (pool.Count == 0) return null;
            var m = pool[UnityEngine.Random.Range(0, pool.Count)].Copy();
            if (m.kind == TDConfig.BuffKind.HandFurnace && m.param < 0) m.param = RollOpenHand();
            if (m.kind == TDConfig.BuffKind.SuitField && m.param < 0) m.param = UnityEngine.Random.Range(0, 4);
            return m;
        }

        /// <summary>One upgrade by weight. Stalls only while their zone is below the max, Reroll Discount only
        /// while the first reroll costs more than the floor, Lucky Charm and Fair Odds only once.
        /// No two of the same upgrade in one roll.</summary>
        ShopOffer RollUpgrade()
        {
            var locked = new List<HandType>();
            var open = new List<HandType>();
            foreach (var h in config.hands) (IsUnlocked(h.hand) ? open : locked).Add(h.hand);
            var kinds = new List<OfferKind>();
            var weights = new List<float>();
            void Add(OfferKind k, float w, bool ok)
            {
                if (!ok || w <= 0f || (k != OfferKind.HandLevel && Offers.Exists(o => o.kind == k))) return;
                kinds.Add(k); weights.Add(w);
            }
            Add(OfferKind.HandLevel, config.handLevelWeight, open.Count > 0);
            Add(OfferKind.TowerSlot, config.towerSlotWeight, true);
            Add(OfferKind.MachineSlot, config.machineSlotWeight, true);
            Add(OfferKind.Unlock, config.unlockWeight, locked.Count > 0);
            Add(OfferKind.MachineStall, config.stallWeight, ShopMachineSlots < config.shopSlotMax);
            Add(OfferKind.ItemStall, config.stallWeight, ShopItemSlots < config.shopSlotMax);
            Add(OfferKind.UpgradeStall, config.stallWeight, ShopUpgradeSlots < config.shopSlotMax);
            Add(OfferKind.RerollDiscount, config.rerollDiscountWeight, RerollBase > config.rerollFloor);
            Add(OfferKind.LuckyCharm, config.luckyCharmWeight, !LuckyCharmBought);
            Add(OfferKind.FairOdds, config.fairOddsWeight, !FairOddsBought);
            if (kinds.Count == 0) return null;
            float total = 0f; foreach (float w in weights) total += w;
            float roll = UnityEngine.Random.value * total;
            int pick = 0;
            while (pick < kinds.Count - 1 && roll >= weights[pick]) { roll -= weights[pick]; pick++; }
            var o = new ShopOffer { kind = kinds[pick] };
            if (o.kind == OfferKind.HandLevel)
            {
                var free = open.FindAll(h => !Offers.Exists(x => x.kind == OfferKind.HandLevel && x.hand == h));
                if (free.Count == 0) free = open;
                o.hand = free[UnityEngine.Random.Range(0, free.Count)];
            }
            if (o.kind == OfferKind.Unlock) o.hand = locked[UnityEngine.Random.Range(0, locked.Count)];
            return o;
        }

        // ---------- items ----------

        /// <summary>Set while a Hand manual waits for the player to click a hand in the COMBOS panel.</summary>
        public int PickingHandForItem { get; private set; } = -1;

        /// <summary>Linked items work on the cards selected in the hand: how many cards they take at most (0 = not a card item).</summary>
        public static int CardItemMax(TDConfig.ItemType item)
        {
            switch (item.kind)
            {
                case ItemKind.Shredder: case ItemKind.HeartDye: case ItemKind.DiamondDye: case ItemKind.ClubDye:
                case ItemKind.SpadeDye: case ItemKind.RankUp: case ItemKind.RankDown: return Mathf.Max(1, Mathf.RoundToInt(item.value));
                default: return 0;
            }
        }

        /// <summary>Why the item can not be used now, or null when it can.</summary>
        public string ItemBlock(int index)
        {
            if (index < 0 || index >= Items.Count) return UI.Loc.T("item.block.empty", "empty");
            var item = Items[index];
            if (Current == Phase.GameOver) return UI.Loc.T("item.block.gameover", "game over");
            // tickets work at any time: they change the next shop roll
            if (item.kind == ItemKind.RareTicket) return RareTicket ? UI.Loc.T("item.block.rareticket", "a Rare Ticket is already waiting") : null;
            if (item.kind == ItemKind.UncommonTicket) return UncommonTicket ? UI.Loc.T("item.block.uncommonticket", "an Uncommon Ticket is already waiting") : null;
            bool board = Current == Phase.Deploy || Current == Phase.Wave;
            if (!board) return UI.Loc.T("item.block.board", "use on the board");
            int max = CardItemMax(item);
            if (max > 0)
            {
                if (Current != Phase.Deploy) return UI.Loc.T("item.block.deploy", "deploy only");
                int n = Hand.Selected.Count;
                return n >= 1 && n <= max ? null : UI.Loc.T("item.block.select", "select 1-{0} cards in your hand first", max);
            }
            switch (item.kind)
            {
                case ItemKind.Slow:
                case ItemKind.Freeze: return Enemy.All.Count > 0 ? null : UI.Loc.T("item.block.noenemy", "no enemies");
                case ItemKind.BurstMarked: return Enemy.All.Exists(e => e.Marks != null && e.Marks.Cards.Count > 0) ? null : UI.Loc.T("item.block.nomarked", "no marked enemy");
                case ItemKind.ExtraDiscard: return Current == Phase.Deploy ? null : UI.Loc.T("item.block.deploy", "deploy only");
                default: return null;
            }
        }

        public void UseItem(int index)
        {
            if (ItemBlock(index) != null) return;
            var item = Items[index];
            switch (item.kind)
            {
                case ItemKind.Slow:
                    foreach (var e in Enemy.All) e.Slow(item.value, item.seconds);
                    break;
                case ItemKind.Freeze:
                    Enemy front = null;
                    foreach (var e in Enemy.All) if (front == null || e.Progress > front.Progress) front = e;
                    front.Freeze(item.seconds);
                    break;
                case ItemKind.BurstMarked:
                    foreach (var e in Enemy.All.ToArray()) if (e != null && e.Marks != null) e.Marks.BurstNow();
                    break;
                case ItemKind.ExtraDiscard: Hand.AddDiscards(Mathf.RoundToInt(item.value)); break;
                case ItemKind.TowerSlot: TowerLimit++; break;
                case ItemKind.MachineSlot: MachineLimit++; break;
                case ItemKind.HandLevel:
                    PickingHandForItem = PickingHandForItem == index ? -1 : index;   // click again to cancel
                    Changed?.Invoke();
                    return;   // used up only when a hand is picked
                case ItemKind.Shredder:
                    int gone = Hand.ChangeSelected(c => null);
                    CardsDestroyed(gone);
                    break;
                case ItemKind.HeartDye: Hand.ChangeSelected(c => new Card(c.rank, Suit.Hearts)); break;
                case ItemKind.DiamondDye: Hand.ChangeSelected(c => new Card(c.rank, Suit.Diamonds)); break;
                case ItemKind.ClubDye: Hand.ChangeSelected(c => new Card(c.rank, Suit.Clubs)); break;
                case ItemKind.SpadeDye: Hand.ChangeSelected(c => new Card(c.rank, Suit.Spades)); break;
                case ItemKind.RankUp: Hand.ChangeSelected(c => new Card(c.rank >= 14 ? 2 : c.rank + 1, c.suit)); break;
                case ItemKind.RankDown: Hand.ChangeSelected(c => new Card(c.rank <= 2 ? 14 : c.rank - 1, c.suit)); break;
                case ItemKind.RareTicket: rareTicketFlag = RareTicket = true; break;
                case ItemKind.UncommonTicket: uncommonTicketFlag = UncommonTicket = true; break;
            }
            Items.RemoveAt(index);
            PickingHandForItem = -1;
            ItemUsed();
            Changed?.Invoke();
        }

        /// <summary>Finishes a Hand manual: +1 level to the hand clicked in the COMBOS panel.</summary>
        public bool PickHandForItem(HandType hand)
        {
            if (PickingHandForItem < 0 || PickingHandForItem >= Items.Count || !IsUnlocked(hand)) return false;
            Items.RemoveAt(PickingHandForItem);
            PickingHandForItem = -1;
            ItemUsed();
            LevelUp(hand);
            return true;
        }

        public void CancelHandPick() { PickingHandForItem = -1; Changed?.Invoke(); }

        readonly Dictionary<HandType, int> levels = new Dictionary<HandType, int>();
        readonly HashSet<HandType> unlocked = new HashSet<HandType>();

        void Awake()
        {
            Instance = this;
            Lives = config.startLives;
            Gold = config.startGold;
            TowerLimit = config.startTowerLimit;
            MachineLimit = config.startMachineLimit;
            BurstAtBestHand = config.burstAtBestHand;
            ShopMachineSlots = config.shopMachineSlots;
            ShopItemSlots = config.shopItemSlots;
            ShopUpgradeSlots = config.shopUpgradeSlots;
            RerollBase = Mathf.Max(config.rerollFloor, config.rerollCost);
            foreach (var h in config.hands) if (!h.startsLocked) unlocked.Add(h.hand);
        }

        // ---------- hands ----------

        public int Level(HandType hand) => levels.TryGetValue(hand, out int l) ? l : 1;
        public void LevelUp(HandType hand) { levels[hand] = Level(hand) + 1; Changed?.Invoke(); }
        public bool IsUnlocked(HandType hand) => !config.useLocks || unlocked.Contains(hand);
        public void Unlock(HandType hand) { unlocked.Add(hand); Changed?.Invoke(); }

        // ---------- gold and lives ----------

        public void AddGold(int amount) { Gold += amount; Changed?.Invoke(); }

        public bool TrySpend(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            Changed?.Invoke();
            return true;
        }

        public void LoseLives(int amount)
        {
            if (Current == Phase.GameOver) return;
            Lives = Mathf.Max(0, Lives - amount);
            if (amount > 0) foreach (var m in OwnedMachines()) if (m.kind == TDConfig.BuffKind.Snowball) m.stacks = 0f;   // Snowball back to 0
            if (Lives == 0) Current = Phase.GameOver;
            Changed?.Invoke();
        }

        // ---------- phases ----------

        void Start() => BeginDeploy();

        void BeginDeploy()
        {
            Current = Phase.Deploy;
            Hand.Deal(config.HandSize(TowerLimit), config.discardsPerTurn);
            Changed?.Invoke();
        }

        /// <summary>Shop -> board rises -> new deal.</summary>
        public void LeaveShop()
        {
            if (Current != Phase.Shop) return;
            BoardTransition.Instance.Rise(BeginDeploy);
        }

        public void StartWave()
        {
            if (!CanStartWave) return;
            Current = Phase.Wave;
            livesAtWaveStart = Lives;
            WaveStartMachines();
            WaveSpawner.Instance.Begin(Ante, WaveInAnte);
            Changed?.Invoke();
        }

        /// <summary>Called by the spawner when the last enemy of the wave is gone.</summary>
        public void WaveCleared()
        {
            if (Current != Phase.Wave) return;
            AddGold(config.waveGold + config.waveGoldPerAnte * (Ante - 1));
            WaveNumber++;
            WaveEndMachines();
            Current = Phase.Shop;
            foreach (var t in Tower.All) t.ClearCard();
            RerollCost = RerollBase;
            PickingHandForItem = -1;
            RollOffers();
            Changed?.Invoke();
            BoardTransition.Instance.Sink();
        }

        // ---------- machine hooks (PokerTD_Design.xlsx, column Trigger) ----------

        int livesAtWaveStart;

        /// <summary>Every machine the player owns: placed on the board and waiting in the stock.</summary>
        public IEnumerable<TDConfig.BuffType> OwnedMachines()
        {
            foreach (var m in MachineStock) yield return m;
            foreach (var b in BuffMachine.All) if (b != null) yield return b.Type;
        }

        /// <summary>Wave start: Madness Core gains a stack and destroys a random other placed machine;
        /// Scavenger makes an item below its lives limit; Reaper starts counting again.</summary>
        void WaveStartMachines()
        {
            foreach (var m in OwnedMachines())
            {
                if (m.kind == TDConfig.BuffKind.Reaper) m.stacks = 0f;
                if (m.kind == TDConfig.BuffKind.HandFurnace) m.param = RollOpenHand();   // Wong 2026-11-26: a new hand type every wave
            }
            foreach (var bm in BuffMachine.All.ToArray())
            {
                if (bm == null || !BuffMachine.All.Contains(bm)) continue;   // destroyed by an earlier Madness
                var m = bm.Type;
                if (m.kind == TDConfig.BuffKind.Madness)
                {
                    m.stacks += 1f;
                    var others = BuffMachine.All.FindAll(o => o != null && o != bm);
                    if (others.Count > 0) others[UnityEngine.Random.Range(0, others.Count)].Break(global::PokerTD.UI.Loc.T("float.madness", "Eaten by Madness"));
                    FloatText.Show($"x{1f + m.value * m.stacks:0.##} Mult", bm.transform.position + Vector3.up * 3f, new Color(0.8f, 0.4f, 1f));
                }
                else if (m.kind == TDConfig.BuffKind.Scavenger && Lives < m.value2 && !ItemSlotsFull && config.items.Length > 0)
                {
                    for (int i = 0; i < Mathf.Max(1, Mathf.RoundToInt(m.value)) && !ItemSlotsFull; i++)
                    {
                        var it = PickItem(new List<TDConfig.ItemType>(config.items));
                        if (it != null) Items.Add(it);
                    }
                    FloatText.Show(global::PokerTD.UI.Loc.T("float.item", "+1 item"), bm.transform.position + Vector3.up * 2.4f, new Color(1f, 0.85f, 0.4f));
                }
            }
        }

        /// <summary>Wave cleared: Snowball grows when no life was lost; each Overclock may break (1 in value2);
        /// Reaper resets.</summary>
        void WaveEndMachines()
        {
            bool clean = Lives >= livesAtWaveStart;
            foreach (var m in OwnedMachines())
            {
                if (m.kind == TDConfig.BuffKind.Snowball && clean) m.stacks += 1f;
                if (m.kind == TDConfig.BuffKind.Reaper) m.stacks = 0f;
            }
            foreach (var bm in BuffMachine.All.ToArray())
                if (bm != null && bm.Type.kind == TDConfig.BuffKind.Overclock && bm.Type.value2 > 0f && UnityEngine.Random.value < 1f / bm.Type.value2)
                    bm.Break(global::PokerTD.UI.Loc.T("float.overclock", "Overclock broke!"));
        }

        /// <summary>An enemy died here: every placed Reaper with the spot in its rings 1-2 gains a stack.</summary>
        public void EnemyKilled(Vector3 at)
        {
            foreach (var bm in BuffMachine.All)
            {
                if (bm == null || bm.Type.kind != TDConfig.BuffKind.Reaper) continue;
                int ring = bm.RingOf(at);
                if (ring >= 1 && ring <= 2) bm.Type.stacks += 1f;
            }
        }

        /// <summary>Suit of the first Suit Field whose ring 1 holds this point, or -1.</summary>
        public static int FieldSuit(Vector3 at)
        {
            foreach (var bm in BuffMachine.All)
                if (bm != null && bm.Type.kind == TDConfig.BuffKind.SuitField && bm.Type.param >= 0 && bm.RingOf(at) == 1) return bm.Type.param;
            return -1;
        }

        /// <summary>Level Press hit: +1 level to the hand that burst.</summary>
        public void LevelPressHit(HandType hand, Vector3 at)
        {
            LevelUp(hand);
            FloatText.Show(global::PokerTD.UI.Loc.T("float.levelup", "{0} level up!", HandEvaluator.Name(hand)), at + Vector3.up * 3f, new Color(0.45f, 0.75f, 1f));
        }

        /// <summary>Items used: Alchemist gains a stack.</summary>
        void ItemUsed()
        {
            foreach (var m in OwnedMachines()) if (m.kind == TDConfig.BuffKind.Alchemist) m.stacks += 1f;
        }

        /// <summary>Cards destroyed from the deck: Shredder Engine gains a stack per card.</summary>
        void CardsDestroyed(int count)
        {
            if (count <= 0) return;
            foreach (var m in OwnedMachines()) if (m.kind == TDConfig.BuffKind.ShredderEngine) m.stacks += count;
            Changed?.Invoke();
        }

        /// <summary>Enemy health for the current ante and wave (sheet Run Sim, column Normal HP).</summary>
        public float WaveHealth(int ante, int waveInAnte) =>
            config.baseHealth * Mathf.Pow(config.healthGrowthPerAnte, ante - 1) * config.waveHealth[Mathf.Clamp(waveInAnte - 1, 0, config.waveHealth.Length - 1)];
    }
}
