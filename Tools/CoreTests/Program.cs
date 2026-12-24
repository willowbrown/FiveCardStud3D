using System;
using System.Collections.Generic;
using System.Linq;
using Stud.Core;

int failures = 0;
void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL: " + what); } }

List<Card> H(string s) => s.Split(' ').Select(t => new Card("..23456789TJQKA".IndexOf(t[0]), "cdhs".IndexOf(t[1]))).ToList();
int S(string s) => HandEvaluator.Score(H(s));

// One hand per category, weakest first: each must beat the one before it.
string[] ladder =
{
    "2c 5d 7h 9s Jc", "2c 2d 7h 9s Jc", "2c 2d 7h 7s Jc", "2c 2d 2h 9s Jc", "Ac 2d 3h 4s 5c",
    "2c 5c 7c 9c Jc", "2c 2d 2h 9s 9c", "2c 2d 2h 2s Jc", "Ac 2c 3c 4c 5c"
};
for (int i = 1; i < ladder.Length; i++) Check(S(ladder[i]) > S(ladder[i - 1]), ladder[i] + " beats " + ladder[i - 1]);
Check(S("2c 3d 4h 5s 6c") > S("Ac 2d 3h 4s 5c"), "six high straight beats the wheel");
Check(S("Ac Ad 2h 3s 4c") > S("Kc Kd Ah Qs Jc"), "aces beat kings");
Check(S("9c 9d Ah 3s 2c") > S("9h 9s Kh Qs Jc"), "kicker decides");
Check(S("9c 9d Ah 3s 2c") == S("9h 9s As 3c 2d"), "equal hands tie");
Check(HandEvaluator.RankOf(S("2c 3c 4c 5c")) == HandRank.HighCard, "four cards cannot be a straight flush");

// Play many hands with random and bot decisions; chips must be conserved.
var rng = new Random(7);
var game = new StudGame(new[] { "A", "B", "C", "D", "E", "F" }, rng);
var bot = new BotBrain(0.5f, 0.5f, 0.08f, rng);
int showdowns = 0;
for (int hand = 0; hand < 3000; hand++)
{
    var before = game.Players.Sum(p => p.Chips < StudGame.BigBet ? StudGame.StartingChips : p.Chips);
    game.StartHand();
    int steps = 0;
    GameEvent e;
    while ((e = game.Next()) != null)
    {
        if (e.Type == EventType.Showdown) showdowns++;
        if (e.Type == EventType.Turn)
            game.Act(hand < 300 ? bot.Decide(game, e.Seat) : (ActionType)(rng.Next(10) < 2 ? 0 : rng.Next(10) < 6 ? 1 : 2));
        if (++steps > 500) { Check(false, "hand did not end"); break; }
    }
    Check(!game.HandInProgress, "hand finished");
    Check(game.Players.All(p => p.Chips >= 0), "no negative stacks");
    Check(game.Players.All(p => p.Cards.Count <= 5), "at most five cards");
    var after = game.Players.Sum(p => p.Chips);
    Check(after == before, "chips are conserved");
    if (failures > 0) break;
}

Console.WriteLine($"showdowns seen: {showdowns}");
Console.WriteLine(failures == 0 ? "ALL TESTS PASSED" : $"{failures} failure(s)");
return failures + TableTests.Run() == 0 ? 0 : 1;


