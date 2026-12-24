using System;
using System.Collections.Generic;

namespace Stud.Core
{
    public enum ActionType { Fold, CheckCall, BetRaise }

    public sealed class Player
    {
        public string Name;
        public int Chips;
        public int RoundBet;        // put in during the current betting round
        public int HandBet;         // put in during the whole hand (antes included)
        public bool Folded;
        public bool Acted;          // acted since the last full bet or raise
        public bool Raised;         // bet or raised at some point this hand
        public readonly List<Card> Cards = new List<Card>(5);   // Cards[0] is the hole card

        public bool AllIn => !Folded && Chips == 0;
        public List<Card> UpCards => Cards.Count > 1 ? Cards.GetRange(1, Cards.Count - 1) : new List<Card>();
    }

    public enum EventType { Rebuy, Ante, Deal, BringIn, Turn, Action, Street, Showdown, Win, HandOver }

    public sealed class GameEvent
    {
        public EventType Type;
        public int Seat = -1;
        public Card Card;
        public bool FaceUp;
        public int Amount;
        public string Text = "";
    }

    /// <summary>
    /// Five card stud, fixed limit. Call StartHand, then take events with Next().
    /// After a Turn event, call Act before asking for the next event.
    /// </summary>
    public sealed class StudGame
    {
        public const int Ante = 5, BringInAmount = 10, SmallBet = 20, BigBet = 40, MaxRaises = 3, StartingChips = 1000;

        public readonly List<Player> Players = new List<Player>();
        public int Street { get; private set; }          // number of cards each player has
        public int CurrentBet { get; private set; }
        public int Raises { get; private set; }
        public int ToAct { get; private set; } = -1;
        public bool HandInProgress { get; private set; }
        public int Pot { get; private set; }

        private readonly Deck deck;
        private readonly Queue<GameEvent> events = new Queue<GameEvent>();
        private int cursor;
        private int firstDealt;

        public StudGame(IEnumerable<string> names, Random random = null)
        {
            foreach (var n in names) Players.Add(new Player { Name = n, Chips = StartingChips });
            deck = new Deck(random ?? new Random());
        }

        public int Increment => Street <= 3 ? SmallBet : BigBet;

        public int ToCall(int seat) => Math.Max(0, CurrentBet - Players[seat].RoundBet);

        public bool CanRaise(int seat)
        {
            var p = Players[seat];
            if (p.Acted || Raises >= MaxRaises || p.Chips <= ToCall(seat)) return false;
            for (int i = 0; i < Players.Count; i++)
                if (i != seat && !Players[i].Folded && Players[i].Chips > 0) return true;
            return false;
        }

        /// <summary>The total round bet a raise would reach.</summary>
        public int RaiseTarget() => CurrentBet < SmallBet && Street == 2 ? SmallBet : CurrentBet + Increment;

        public void StartHand()
        {
            if (HandInProgress) throw new InvalidOperationException("A hand is already running.");
            HandInProgress = true;
            events.Clear();
            deck.Shuffle();
            Pot = 0;
            ToAct = -1;
            firstDealt = (firstDealt + 1) % Players.Count;

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.Cards.Clear();
                p.Folded = p.Acted = p.Raised = false;
                p.RoundBet = p.HandBet = 0;
                if (p.Chips < BigBet)
                {
                    p.Chips = StartingChips;
                    Emit(EventType.Rebuy, i, StartingChips, p.Name + " buys back in");
                }
            }
            for (int i = 0; i < Players.Count; i++)
            {
                Pay(i, Ante);
                Players[i].RoundBet = 0;
                Emit(EventType.Ante, i, Ante);
            }

            Street = 1;
            DealRound(false);
            Street = 2;
            DealRound(true);

            // The lowest exposed card brings it in (suits break ties, clubs lowest).
            int low = -1;
            for (int i = 0; i < Players.Count; i++)
                if (low < 0 || Players[i].Cards[1].Id < Players[low].Cards[1].Id) low = i;
            CurrentBet = BringInAmount;
            Raises = 0;
            Pay(low, BringInAmount);
            Players[low].Acted = true;
            Emit(EventType.BringIn, low, BringInAmount, Players[low].Name + " brings it in");
            cursor = low;
            AdvanceTurn();
        }

        public GameEvent Next() => events.Count > 0 ? events.Dequeue() : null;

        public void Act(ActionType action)
        {
            if (ToAct < 0) throw new InvalidOperationException("Nobody is due to act.");
            int seat = ToAct;
            var p = Players[seat];
            int toCall = ToCall(seat);
            string text;
            ToAct = -1;

            if (action == ActionType.BetRaise && !CanRaise(seat)) action = ActionType.CheckCall;
            if (action == ActionType.Fold && toCall == 0) action = ActionType.CheckCall;

            switch (action)
            {
                case ActionType.Fold:
                    p.Folded = true;
                    text = "Fold";
                    break;
                case ActionType.BetRaise:
                    int target = RaiseTarget();
                    bool opening = CurrentBet == 0;
                    Pay(seat, target - p.RoundBet);
                    if (p.RoundBet >= target)
                    {
                        foreach (var other in Players) other.Acted = false;
                        Raises++;
                    }
                    CurrentBet = Math.Max(CurrentBet, p.RoundBet);
                    p.Raised = true;
                    text = p.AllIn ? "All in" : (opening ? "Bet " : "Raise to ") + p.RoundBet;
                    break;
                default:
                    Pay(seat, toCall);
                    text = p.AllIn ? "All in" : toCall == 0 ? "Check" : "Call " + toCall;
                    break;
            }
            p.Acted = true;
            Emit(EventType.Action, seat, p.RoundBet, text);
            AdvanceTurn();
        }

        private void Pay(int seat, int amount)
        {
            var p = Players[seat];
            amount = Math.Min(amount, p.Chips);
            p.Chips -= amount;
            p.RoundBet += amount;
            p.HandBet += amount;
            Pot += amount;
        }

        private void Emit(EventType type, int seat = -1, int amount = 0, string text = "") =>
            events.Enqueue(new GameEvent { Type = type, Seat = seat, Amount = amount, Text = text });

        private void DealRound(bool faceUp)
        {
            for (int k = 0; k < Players.Count; k++)
            {
                int i = (firstDealt + k) % Players.Count;
                if (Players[i].Folded) continue;
                var card = deck.Draw();
                Players[i].Cards.Add(card);
                events.Enqueue(new GameEvent { Type = EventType.Deal, Seat = i, Card = card, FaceUp = faceUp });
            }
        }

        private int Live()
        {
            int n = 0;
            foreach (var p in Players) if (!p.Folded) n++;
            return n;
        }

        private bool NeedsToAct(int seat)
        {
            var p = Players[seat];
            if (p.Folded || p.Chips == 0) return false;
            if (p.RoundBet < CurrentBet) return true;
            if (p.Acted) return false;
            // Nobody left to bet against: no action needed.
            for (int i = 0; i < Players.Count; i++)
                if (i != seat && !Players[i].Folded && Players[i].Chips > 0) return true;
            return false;
        }

        private void AdvanceTurn()
        {
            while (true)
            {
                if (Live() == 1) { Finish(); return; }

                for (int k = 1; k <= Players.Count; k++)
                {
                    int i = (cursor + k) % Players.Count;
                    if (!NeedsToAct(i)) continue;
                    cursor = i;
                    ToAct = i;
                    Emit(EventType.Turn, i);
                    return;
                }

                if (Street == 5) { Finish(); return; }

                Street++;
                CurrentBet = 0;
                Raises = 0;
                foreach (var p in Players) { p.RoundBet = 0; p.Acted = false; }
                Emit(EventType.Street, -1, Street);
                DealRound(true);

                // The best exposed hand acts first.
                int best = -1, bestScore = -1;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Folded) continue;
                    int s = HandEvaluator.Score(Players[i].UpCards);
                    if (s > bestScore) { bestScore = s; best = i; }
                }
                cursor = (best + Players.Count - 1) % Players.Count;
            }
        }

        private void Finish()
        {
            var scores = new int[Players.Count];
            bool contested = Live() > 1;
            if (contested)
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Folded) continue;
                    scores[i] = HandEvaluator.Score(Players[i].Cards);
                    Emit(EventType.Showdown, i, 0, HandEvaluator.Describe(Players[i].Cards));
                }

            // Build main and side pots from what each live player put in.
            var levels = new SortedSet<int>();
            foreach (var p in Players) if (!p.Folded) levels.Add(p.HandBet);

            var won = new int[Players.Count];
            int previous = 0, paid = 0;
            foreach (int level in levels)
            {
                int pot = 0;
                foreach (var p in Players) pot += Math.Max(0, Math.Min(p.HandBet, level) - previous);
                if (level == levels.Max) pot = Pot - paid;   // includes any folded money above the top level
                paid += pot;
                previous = level;

                var winners = new List<int>();
                int best = -1;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].Folded || Players[i].HandBet < level) continue;
                    if (scores[i] > best) { best = scores[i]; winners.Clear(); }
                    if (scores[i] == best) winners.Add(i);
                }
                for (int w = 0; w < winners.Count; w++)
                    won[winners[w]] += pot / winners.Count + (w < pot % winners.Count ? 1 : 0);
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (won[i] == 0) continue;
                Players[i].Chips += won[i];
                Emit(EventType.Win, i, won[i], Players[i].Name + " wins " + won[i]
                    + (contested ? " with " + HandEvaluator.Describe(Players[i].Cards).ToLowerInvariant() : ""));
            }
            Pot = 0;
            ToAct = -1;
            HandInProgress = false;
            Emit(EventType.HandOver);
        }
    }
}
