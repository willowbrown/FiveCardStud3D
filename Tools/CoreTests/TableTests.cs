using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Stud.Core;

public static class TableTests
{
    public static int Run()
    {
        int failures = 0;
        void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL: " + what); } }

        string[] bots = { "Marcus", "Elena", "Victor", "Priya", "Sam", "Nadia" };
        var session = new TableSession("Hosty", 0, 1000, bots, new Random(3));
        var got = new Dictionary<int, List<Msg>>();
        session.Send += (c, m) => { if (!got.ContainsKey(c)) got[c] = new List<Msg>(); got[c].Add(m); };
        session.Open();

        // Five people replace the five bots; a sixth is turned away.
        for (int c = 1; c <= 5; c++) Check(session.Join(c, "Hosty", 0), "join " + c);
        Check(session.People == 6, "six people");
        Check(!session.Join(6, "Late", 1) && got[6].Single().Type == "reject", "full table rejects");
        var seating = got[5].Last(m => m.Type == "table").Seats;
        Check(seating.Select(s => s.Name).Distinct().Count() == 6, "names are unique");
        Check(seating.Select(s => s.Character).Distinct().Count() == 6, "avatars are unique");
        session.Leave(5); session.Leave(4);
        Check(session.People == 4, "leaving gives the seat back");

        // Play hands with everyone checking or calling; nobody may see another's hole card.
        for (int hand = 0; hand < 50; hand++)
        {
            foreach (var list in got.Values) list.Clear();
            session.Deal();
            for (int step = 0; step < 200 && session.Game.HandInProgress; step++)
            {
                int c = Enumerable.Range(0, 4).First(x => session.SeatOf(x) == session.Game.ToAct);
                session.Act((c + 1) % 4, ActionType.Fold);      // out of turn: must be ignored
                session.Act(c, ActionType.CheckCall);
            }
            Check(!session.Game.HandInProgress, "hand ends");
            for (int c = 0; c < 4; c++)
                Check(got[c].Where(m => m.Type == "deal" && !m.FaceUp).All(m => (m.Card >= 0) == (m.Seat == session.SeatOf(c))), "hole cards stay private");
            if (failures > 0) return failures;
        }

        // Joining during a hand waits for the next one; leaving on your turn does not stall the table.
        session.Deal();
        Check(session.Join(7, "Mid", 2), "mid-hand join");
        Check(!got[7].Any(m => m.Type == "deal"), "waiting player is told nothing about the hand");
        for (int step = 0; step < 200 && session.Game.HandInProgress; step++)
        {
            int c = Enumerable.Range(0, 4).FirstOrDefault(x => session.SeatOf(x) == session.Game.ToAct, -1);
            if (c > 0) session.Leave(c);
            else if (c == 0) session.Act(0, ActionType.CheckCall);
            else session.Tick(TableSession.TurnSeconds + 1);
        }
        Check(!session.Game.HandInProgress, "hand ends after people leave");
        got[7].Clear();
        session.Deal();
        Check(got[7].Any(m => m.Type == "deal" && m.Seat == session.SeatOf(7) && !m.FaceUp && m.Card >= 0), "joiner is dealt in");

        // Real sockets on this computer.
        var options = new JsonSerializerOptions { IncludeFields = true };
        using (var host = new NetHost(27599))
        using (var client = new NetClient("127.0.0.1:27599"))
        {
            var inbound = new List<string>();
            int id = 0;
            void Pump(Func<bool> done)
            {
                for (int i = 0; i < 300 && !done(); i++)
                {
                    host.Poll((c, t) => { id = c; inbound.Add(t); });
                    Thread.Sleep(10);
                }
            }
            Pump(() => client.Connected);
            client.Send(JsonSerializer.Serialize(new Msg { Type = "hello", Text = "Zoë" }, options));
            Pump(() => inbound.Count > 0);
            Check(inbound.Count == 1 && JsonSerializer.Deserialize<Msg>(inbound[0], options).Text == "Zoë", "host receives");
            host.Send(id, "reply");
            string reply = null;
            Pump(() => client.TryReceive(out reply));
            Check(reply == "reply", "client receives");
            client.Send(new string('x', 5000));                // oversized: the host drops the connection
            Pump(() => inbound.Count > 1);
            Check(inbound.Count == 2 && inbound[1] == null, "oversized message disconnects");
        }

        Console.WriteLine(failures == 0 ? "TABLE AND NETWORK TESTS PASSED" : $"{failures} table failure(s)");
        return failures;
    }
}
