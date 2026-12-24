using System;
using System.Collections.Generic;
using System.Text;

namespace Stud.Core
{
    /// <summary>
    /// The table as run by the single player or the host: owns the deck, seats people in place of
    /// bots, plays the bots and tells each person only what they are allowed to see.
    /// </summary>
    public sealed class TableSession
    {
        public const int HostConnection = 0;
        public const float TurnSeconds = 45;

        private sealed class Seat
        {
            public string BotName, Name;
            public int Character;
            public int Connection = -1;   // -1 while a bot plays this seat
            public bool Waiting;          // joined during a hand; takes over at the next one
            public string WaitingName;
        }

        public readonly StudGame Game;
        private readonly Seat[] seats = new Seat[6];
        private readonly IReadOnlyList<string> names;   // bot names, one per character
        private readonly BotBrain[] bots = new BotBrain[6];
        private float turnClock;

        /// <summary>Raised for every message a connected person should receive.</summary>
        public event Action<int, Msg> Send;

        public TableSession(string hostName, int hostCharacter, int hostChips, IReadOnlyList<string> botNames, Random random)
        {
            this.names = botNames;
            var table = new string[6];
            var characters = new List<int> { 0, 1, 2, 3, 4, 5 };
            hostCharacter = Math.Max(0, Math.Min(5, hostCharacter));
            characters.Remove(hostCharacter);

            for (int i = 0; i < 6; i++)
            {
                int character = i == 0 ? hostCharacter : characters[i - 1];
                seats[i] = new Seat { BotName = botNames[character], Character = character };
                seats[i].Name = seats[i].BotName;
                table[i] = seats[i].Name;
            }
            seats[0].Connection = HostConnection;
            seats[0].Name = table[0] = UniqueName(hostName, 0);

            Game = new StudGame(table, random);
            Game.Players[0].Name = table[0];
            Game.Players[0].Chips = Math.Max(StudGame.BigBet, hostChips);

            // looseness, aggression, bluff
            float[,] style = { { .5f, .5f, .05f }, { .35f, .75f, .06f }, { .75f, .30f, .04f }, { .25f, .35f, .02f }, { .65f, .80f, .14f }, { .50f, .55f, .07f } };
            for (int i = 0; i < 6; i++) bots[i] = new BotBrain(style[i, 0], style[i, 1], style[i, 2], random);
        }

        public int People
        {
            get
            {
                int n = 0;
                foreach (var s in seats) if (s.Connection >= 0) n++;
                return n;
            }
        }

        public int SeatOf(int connection)
        {
            for (int i = 0; i < 6; i++) if (seats[i].Connection == connection) return i;
            return -1;
        }

        /// <summary>Sends the current seating to the host. Call once after subscribing to Send.</summary>
        public void Open() => SendTable(HostConnection);

        public bool Join(int connection, string name, int character)
        {
            if (connection < 0 || SeatOf(connection) >= 0) return false;
            int seat = -1;
            for (int i = 1; i < 6 && seat < 0; i++) if (seats[i].Connection < 0) seat = i;
            if (seat < 0)
            {
                Send?.Invoke(connection, new Msg { Type = "reject", Text = "That table is full." });
                return false;
            }

            var s = seats[seat];
            s.Connection = connection;
            s.WaitingName = UniqueName(name, seat);

            // Give them the avatar they picked unless another person already has it.
            for (int i = 0; i < 6; i++)
                if (i != seat && seats[i].Character == character && seats[i].Connection < 0)
                {
                    (seats[i].Character, s.Character) = (s.Character, seats[i].Character);
                    seats[i].BotName = names[seats[i].Character];
                    s.BotName = names[s.Character];
                    if (!Game.HandInProgress) seats[i].Name = Game.Players[i].Name = seats[i].BotName;
                    break;
                }

            if (Game.HandInProgress)
            {
                s.Waiting = true;
                SendTable(connection);
                Send?.Invoke(connection, Note("A hand is being played. You are dealt in on the next one."));
                Broadcast(Note(s.WaitingName + " is joining on the next hand."), connection);
            }
            else
            {
                TakeSeat(seat);
                BroadcastTable();
                Broadcast(Note(s.Name + " sits down."));
            }
            return true;
        }

        public void Leave(int connection)
        {
            int seat = SeatOf(connection);
            if (seat <= 0) return;
            var s = seats[seat];
            string gone = s.Waiting ? s.WaitingName : s.Name;
            s.Connection = -1;
            s.Waiting = false;
            s.Name = Game.Players[seat].Name = s.BotName;
            BroadcastTable();
            Broadcast(Note(gone + " left. " + s.BotName + " takes the seat."));

            if (Game.HandInProgress && Game.ToAct == seat)
            {
                Game.Act(bots[seat].Decide(Game, seat));
                Pump();
            }
        }

        public void Deal()
        {
            if (Game.HandInProgress) return;
            for (int i = 0; i < 6; i++) if (seats[i].Waiting) TakeSeat(i);
            BroadcastTable();
            Broadcast(new Msg { Type = "handstart" });
            Game.StartHand();
            Pump();
        }

        public void Act(int connection, ActionType action)
        {
            int seat = SeatOf(connection);
            if (seat < 0 || !Game.HandInProgress || Game.ToAct != seat || seats[seat].Waiting) return;
            if (action < ActionType.Fold || action > ActionType.BetRaise) return;
            Game.Act(action);
            Pump();
        }

        /// <summary>Checks or folds for someone who takes too long while others wait.</summary>
        public void Tick(float seconds)
        {
            if (People < 2 || !Game.HandInProgress || Game.ToAct < 0) return;
            turnClock += seconds;
            if (turnClock < TurnSeconds) return;
            Game.Act(Game.ToCall(Game.ToAct) == 0 ? ActionType.CheckCall : ActionType.Fold);
            Pump();
        }

        private void TakeSeat(int seat)
        {
            var s = seats[seat];
            s.Waiting = false;
            s.Name = Game.Players[seat].Name = s.WaitingName;
            Game.Players[seat].Chips = StudGame.StartingChips;
        }

        private bool BotPlays(int seat) => seats[seat].Connection < 0 || seats[seat].Waiting;

        private void Pump()
        {
            GameEvent e;
            while ((e = Game.Next()) != null)
            {
                switch (e.Type)
                {
                    case EventType.Turn:
                        turnClock = 0;
                        SendTurn(e.Seat);
                        if (!BotPlays(e.Seat)) return;
                        Game.Act(bots[e.Seat].Decide(Game, e.Seat));
                        break;

                    case EventType.Deal:
                        Each(connection => new Msg
                        {
                            Type = "deal", Seat = e.Seat, FaceUp = e.FaceUp,
                            Card = e.FaceUp || SeatOf(connection) == e.Seat ? e.Card.Id : -1
                        });
                        break;

                    case EventType.Showdown:
                        Broadcast(new Msg { Type = "reveal", Seat = e.Seat, Card = Game.Players[e.Seat].Cards[0].Id, Text = e.Text });
                        break;

                    case EventType.HandOver:
                        Broadcast(new Msg { Type = "handover", Seats = SeatList() });
                        break;

                    default:
                        Broadcast(new Msg { Type = e.Type.ToString().ToLowerInvariant(), Seat = e.Seat, Amount = e.Amount, Text = e.Text });
                        break;
                }
            }
        }

        private void SendTurn(int seat)
        {
            Each(connection =>
            {
                var msg = new Msg { Type = "turn", Seat = seat };
                if (SeatOf(connection) == seat && !BotPlays(seat))
                {
                    int toCall = Game.ToCall(seat);
                    msg.CallLabel = toCall == 0 ? "Check" : "Call " + Math.Min(toCall, Game.Players[seat].Chips);
                    msg.RaiseLabel = (Game.CurrentBet == 0 ? "Bet " : "Raise ") + Game.RaiseTarget();
                    msg.CanFold = toCall > 0;
                    msg.CanRaise = Game.CanRaise(seat);
                }
                return msg;
            });
        }

        private SeatInfo[] SeatList()
        {
            var list = new SeatInfo[6];
            for (int i = 0; i < 6; i++)
                list[i] = new SeatInfo
                {
                    Name = seats[i].Name,
                    Chips = Game.Players[i].Chips,
                    Character = seats[i].Character,
                    Human = seats[i].Connection >= 0 && !seats[i].Waiting
                };
            return list;
        }

        private void SendTable(int connection) =>
            Send?.Invoke(connection, new Msg { Type = "table", Seat = SeatOf(connection), Seats = SeatList() });

        private void BroadcastTable()
        {
            for (int i = 0; i < 6; i++) if (seats[i].Connection >= 0) SendTable(seats[i].Connection);
        }

        private void Each(Func<int, Msg> make)
        {
            for (int i = 0; i < 6; i++)
                if (seats[i].Connection >= 0 && !seats[i].Waiting)
                    Send?.Invoke(seats[i].Connection, make(seats[i].Connection));
        }

        private void Broadcast(Msg msg, int except = -1)
        {
            for (int i = 0; i < 6; i++)
                if (seats[i].Connection >= 0 && seats[i].Connection != except && (!seats[i].Waiting || msg.Type == "note"))
                    Send?.Invoke(seats[i].Connection, msg);
        }

        private static Msg Note(string text) => new Msg { Type = "note", Text = text };

        /// <summary>Trims a typed name to something safe to show, different from everyone else's.</summary>
        public static string CleanName(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name ?? "")
                if (!char.IsControl(c) && c != '<' && c != '>' && text.Length < 14) text.Append(c);
            var clean = text.ToString().Trim();
            return clean.Length == 0 ? "Player" : clean;
        }

        private string UniqueName(string wanted, int seat)
        {
            string name = CleanName(wanted), result = name;
            for (int n = 2; ; n++)
            {
                bool taken = false;
                for (int i = 0; i < 6; i++)
                    if (i != seat && seats[i] != null)
                        taken |= string.Equals(seats[i].Name, result, StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(seats[i].WaitingName, result, StringComparison.OrdinalIgnoreCase) && seats[i].Connection > 0;
                if (!taken) return result;
                result = name + " " + n;
            }
        }
    }
}

