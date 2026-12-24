using System;
using System.Collections.Generic;

namespace Stud.Core
{
    /// <summary>
    /// A computer opponent. It only looks at what a person in that seat could see:
    /// its own cards and every card that has been exposed.
    /// </summary>
    public sealed class BotBrain
    {
        public float Looseness;    // 0 = waits for good cards, 1 = plays almost anything
        public float Aggression;   // how readily it bets and raises
        public float Bluff;        // chance to bet with a weak hand
        private readonly Random random;

        public BotBrain(float looseness, float aggression, float bluff, Random random)
        {
            Looseness = looseness;
            Aggression = aggression;
            Bluff = bluff;
            this.random = random;
        }

        public ActionType Decide(StudGame game, int seat)
        {
            int toCall = game.ToCall(seat);
            bool canRaise = game.CanRaise(seat);

            int opponents = 0;
            for (int i = 0; i < game.Players.Count; i++)
                if (i != seat && !game.Players[i].Folded) opponents++;

            // 1.0 means an average share of the pot; above that is better than average.
            double equity = Equity(game, seat, 600);
            double strength = equity * (opponents + 1) + (random.NextDouble() - 0.5) * 0.2;

            if (canRaise)
            {
                if (strength > 1.75 - 0.5 * Aggression && random.NextDouble() < 0.35 + 0.6 * Aggression)
                    return ActionType.BetRaise;
                if (random.NextDouble() < Bluff * (toCall == 0 ? 1.0 : 0.35))
                    return ActionType.BetRaise;
            }
            if (toCall == 0) return ActionType.CheckCall;

            double potOdds = toCall / (double)(game.Pot + toCall);
            double needed = potOdds * (1.25 - 0.7 * Looseness);
            return equity >= needed && strength > 0.85 - 0.45 * Looseness
                ? ActionType.CheckCall
                : ActionType.Fold;
        }

        public double Equity(StudGame game, int seat, int trials)
        {
            var me = game.Players[seat];
            var seen = new bool[52];
            foreach (var c in me.Cards) seen[c.Id] = true;
            foreach (var p in game.Players)
                for (int i = 1; i < p.Cards.Count; i++) seen[p.Cards[i].Id] = true;   // folded up cards were seen too

            var unseen = new List<Card>();
            for (int i = 0; i < 52; i++) if (!seen[i]) unseen.Add(Card.FromId(i));

            var opponents = new List<Player>();
            for (int i = 0; i < game.Players.Count; i++)
                if (i != seat && !game.Players[i].Folded) opponents.Add(game.Players[i]);
            if (opponents.Count == 0) return 1;

            double share = 0;
            var hand = new List<Card>(5);
            for (int t = 0; t < trials; t++)
            {
                int left = unseen.Count;
                Card Draw()
                {
                    int i = random.Next(left--);
                    var c = unseen[i];
                    unseen[i] = unseen[left];
                    unseen[left] = c;
                    return c;
                }

                hand.Clear();
                hand.AddRange(me.Cards);
                while (hand.Count < 5) hand.Add(Draw());
                int mine = HandEvaluator.Score(hand);

                int ties = 1;
                bool lost = false;
                foreach (var o in opponents)
                {
                    hand.Clear();
                    for (int i = 1; i < o.Cards.Count; i++) hand.Add(o.Cards[i]);
                    var hole = Draw();
                    // Someone who has been raising is more likely to hold a hole card that pairs.
                    if (o.Raised && !Pairs(hole, hand)) hole = Draw();
                    hand.Add(hole);
                    while (hand.Count < 5) hand.Add(Draw());

                    int theirs = HandEvaluator.Score(hand);
                    if (theirs > mine) { lost = true; break; }
                    if (theirs == mine) ties++;
                }
                if (!lost) share += 1.0 / ties;
            }
            return share / trials;
        }

        private static bool Pairs(Card card, List<Card> others)
        {
            foreach (var c in others) if (c.Rank == card.Rank) return true;
            return false;
        }
    }
}
