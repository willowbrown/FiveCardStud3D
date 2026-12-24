using System;
using System.Collections.Generic;

namespace Stud.Core
{
    public readonly struct Card : IEquatable<Card>
    {
        public readonly int Rank;   // 2..14 (11=J, 12=Q, 13=K, 14=A)
        public readonly int Suit;   // 0=clubs, 1=diamonds, 2=hearts, 3=spades

        public Card(int rank, int suit) { Rank = rank; Suit = suit; }

        public int Id => (Rank - 2) * 4 + Suit;
        public static Card FromId(int id) => new Card(id / 4 + 2, id % 4);

        public static string RankText(int rank) =>
            rank == 14 ? "A" : rank == 13 ? "K" : rank == 12 ? "Q" : rank == 11 ? "J" : rank.ToString();

        public override string ToString() => RankText(Rank) + "cdhs"[Suit];
        public bool Equals(Card other) => Id == other.Id;
        public override bool Equals(object obj) => obj is Card c && Equals(c);
        public override int GetHashCode() => Id;
    }

    public sealed class Deck
    {
        private readonly List<Card> cards = new List<Card>(52);
        private readonly Random random;

        public Deck(Random random) { this.random = random; Shuffle(); }

        public void Shuffle()
        {
            cards.Clear();
            for (int i = 0; i < 52; i++) cards.Add(Card.FromId(i));
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
        }

        public Card Draw()
        {
            var c = cards[cards.Count - 1];
            cards.RemoveAt(cards.Count - 1);
            return c;
        }
    }
}
