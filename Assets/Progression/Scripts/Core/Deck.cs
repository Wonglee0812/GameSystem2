using System.Collections.Generic;
using UnityEngine;

namespace PokerTD
{
    /// <summary>
    /// The run's deck. It starts as a normal 52-card deck and keeps its changes for the whole run
    /// (Wong, 2026-11-25): cards destroyed by the Shredder are gone, cards changed by a Dye or Rank Up /
    /// Rank Down stay changed. At the start of every battle turn all owned cards are gathered and
    /// shuffled again, like Balatro.
    /// </summary>
    public class Deck
    {
        readonly List<Card> owned = new List<Card>();   // every card of the run
        readonly List<Card> pile = new List<Card>();    // cards left to draw this turn
        bool made;

        /// <summary>Cards left to draw this turn.</summary>
        public int Count => pile.Count;
        /// <summary>All cards the player owns this run (52 at the start).</summary>
        public int Size => owned.Count;
        public IReadOnlyList<Card> Owned => owned;
        /// <summary>Cards still to draw this turn (the deck panel shows the others grey).</summary>
        public IReadOnlyList<Card> Pile => pile;

        /// <summary>New battle turn: all owned cards back in the pile, shuffled.</summary>
        public void Reset()
        {
            if (!made)
            {
                for (int s = 0; s < 4; s++)
                    for (int r = 2; r <= 14; r++) owned.Add(new Card(r, (Suit)s));
                made = true;
            }
            pile.Clear();
            pile.AddRange(owned);
            for (int i = pile.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (pile[i], pile[j]) = (pile[j], pile[i]);
            }
        }

        public bool TryDraw(out Card card)
        {
            card = default;
            if (pile.Count == 0) return false;
            card = pile[pile.Count - 1];
            pile.RemoveAt(pile.Count - 1);
            return true;
        }

        /// <summary>Destroys one copy of the card for the rest of the run (Shredder).</summary>
        public bool Destroy(Card card) => owned.Remove(card);

        /// <summary>Changes one copy of the card for the rest of the run (Dyes, Rank Up, Rank Down).</summary>
        public bool Change(Card from, Card to)
        {
            int i = owned.IndexOf(from);
            if (i < 0) return false;
            owned[i] = to;
            return true;
        }
    }
}
