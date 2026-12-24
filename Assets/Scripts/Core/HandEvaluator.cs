using System.Collections.Generic;

namespace Stud.Core
{
    public enum HandRank { HighCard, Pair, TwoPair, ThreeOfAKind, Straight, Flush, FullHouse, FourOfAKind, StraightFlush }

    public static class HandEvaluator
    {
        /// <summary>
        /// Scores 1 to 5 cards; a higher score wins. With fewer than five cards
        /// (the exposed cards) straights and flushes do not count.
        /// </summary>
        public static int Score(IReadOnlyList<Card> cards)
        {
            var count = new int[15];
            foreach (var c in cards) count[c.Rank]++;

            // Ranks ordered by how many we hold, then by rank: that is the tie-break order.
            int key = 0, used = 0, most = 0, second = 0;
            for (int n = 4; n >= 1; n--)
                for (int r = 14; r >= 2; r--)
                {
                    if (count[r] != n) continue;
                    key = (key << 4) | r;
                    used++;
                    if (most == 0) most = n;
                    else if (second == 0) second = n;
                }
            for (; used < 5; used++) key <<= 4;

            var rank = most == 4 ? HandRank.FourOfAKind
                : most == 3 && second == 2 ? HandRank.FullHouse
                : most == 3 ? HandRank.ThreeOfAKind
                : most == 2 && second == 2 ? HandRank.TwoPair
                : most == 2 ? HandRank.Pair
                : HandRank.HighCard;

            if (cards.Count == 5 && rank == HandRank.HighCard)
            {
                bool flush = true;
                for (int i = 1; i < 5; i++) flush &= cards[i].Suit == cards[0].Suit;

                int high = (key >> 16) & 15, low = key & 15;
                bool wheel = high == 14 && ((key >> 12) & 15) == 5;   // A-2-3-4-5
                bool straight = high - low == 4 || wheel;
                if (straight) key = (wheel ? 5 : high) << 16;

                if (straight && flush) rank = HandRank.StraightFlush;
                else if (flush) rank = HandRank.Flush;
                else if (straight) rank = HandRank.Straight;
            }

            return ((int)rank << 20) | key;
        }

        public static HandRank RankOf(int score) => (HandRank)(score >> 20);

        public static string Describe(IReadOnlyList<Card> cards)
        {
            int score = Score(cards);
            int top = (score >> 16) & 15, next = (score >> 12) & 15;
            switch (RankOf(score))
            {
                case HandRank.StraightFlush: return top == 14 ? "Royal flush" : $"Straight flush, {Name(top)} high";
                case HandRank.FourOfAKind: return $"Four {Plural(top)}";
                case HandRank.FullHouse: return $"Full house, {Plural(top)} over {Plural(next)}";
                case HandRank.Flush: return $"Flush, {Name(top)} high";
                case HandRank.Straight: return $"Straight, {Name(top)} high";
                case HandRank.ThreeOfAKind: return $"Three {Plural(top)}";
                case HandRank.TwoPair: return $"Two pair, {Plural(top)} and {Plural(next)}";
                case HandRank.Pair: return $"Pair of {Plural(top)}";
                default: return $"{Name(top)} high";
            }
        }

        private static string Name(int r)
        {
            string[] names = { "", "", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Jack", "Queen", "King", "Ace" };
            return names[r];
        }

        private static string Plural(int r) => r == 6 ? "Sixes" : Name(r) + "s";
    }
}
