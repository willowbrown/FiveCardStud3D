using System;

namespace Stud.Core
{
    [Serializable]
    public sealed class SeatInfo
    {
        public string Name = "";
        public int Chips;
        public int Character;
        public bool Human;
    }

    /// <summary>One message between the table and a player. Fields not used by a type stay at their defaults.</summary>
    [Serializable]
    public sealed class Msg
    {
        public const int Protocol = 1;

        public string Type = "";
        public int Seat = -1;
        public int Card = -1;          // only filled in if the receiver is allowed to see it
        public bool FaceUp;
        public int Amount;
        public string Text = "";
        public int Character;
        public bool CanFold;
        public bool CanRaise;
        public string CallLabel = "";
        public string RaiseLabel = "";
        public SeatInfo[] Seats;
    }
}
