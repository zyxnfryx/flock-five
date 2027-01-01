using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using FlockFive;

public static class Program
{
    const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;
    static int pass, fail;

    static object Call(string name, params object[] args) =>
        typeof(Build82LevelChecks).GetMethod(name, Flags).Invoke(null, args);

    static string Sec(Stopwatch sw) => sw.Elapsed.TotalSeconds.ToString("F3", CultureInfo.InvariantCulture);

    static void Check(string name, bool ok, string why)
    {
        if (ok) pass++;
        else
        {
            fail++;
            Console.WriteLine("FAIL " + name + ": " + why);
        }
    }

    static int IndexOf(int number) => (int)Call("IndexOf", number);

    public static int Main(string[] args)
    {
        Console.Out.Flush();
        string mode = args.Length > 0 ? args[0] : "all";
        if (mode == "suite" || mode == "all")
        {
            Suite();
            Phases();
        }
        if (mode == "regression" || mode == "all") Regression();
        if (mode == "detail") Detail();
        if (mode == "ladder") DetailLadder();
        Console.WriteLine("SUMMARY passed=" + pass + " failed=" + fail);
        Console.Out.Flush();
        // A timed-out worker must not keep the process alive.
        Environment.Exit(fail == 0 ? 0 : 1);
        return fail == 0 ? 0 : 1;
    }

    static void Suite()
    {
        var sw = Stopwatch.StartNew();
        Build82LevelChecks.Run(Check);
        Console.WriteLine("SUITE Build82LevelChecks.Run " + Sec(sw) + " s; passed=" + pass + " failed=" + fail);
        Console.Out.Flush();
    }

    static void Phases()
    {
        var total = Stopwatch.StartNew();
        int beforePass = pass, beforeFail = fail;
        foreach (var phase in new[] { "CheckIdentity", "CheckValidator", "CheckAssign", "CheckLadder", "CheckSolo", "CheckTraps" })
        {
            int p = pass, f = fail;
            var sw = Stopwatch.StartNew();
            Call(phase, (Action<string, bool, string>)Check);
            Console.WriteLine("PHASE " + phase + " " + Sec(sw) + " s; passed=" + (pass - p) + " failed=" + (fail - f));
            Console.Out.Flush();
        }
        Console.WriteLine("PHASES total " + Sec(total) + " s; passed=" + (pass - beforePass) + " failed=" + (fail - beforeFail));
    }

    static void Report(string label, Board b, int cap)
    {
        Console.WriteLine("BEGIN " + label);
        Console.Out.Flush();
        long alloc = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();
        var r = GardenSolve.Search(b, cap);
        sw.Stop();
        Console.WriteLine("SEARCH " + label + " => " + r.Outlook + " nodes=" + r.Nodes + " moves=" + r.Moves +
            " ms=" + sw.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) +
            " allocMB=" + ((GC.GetAllocatedBytesForCurrentThread() - alloc) / 1048576.0).ToString("F1", CultureInfo.InvariantCulture));
        Console.Out.Flush();
    }

    static void DetailLadder()
    {
        for (int i = 0; i < LevelData.Count; i++)
        {
            var b = LevelData.Open(i);
            int n = LevelData.Peek(i).Number;
            Report("ladder-" + n + "-normal", b, Build82LevelChecks.NodeCap);
            Report("ladder-" + n + "-gift", (Board)Call("Unlock", b), Build82LevelChecks.NodeCap);
        }
    }

    static Board TrapPost(Build82LevelChecks.Proof pr)
    {
        var s = LevelData.Open(IndexOf(pr.Level));
        GardenSolve.Drain(s);
        foreach (var tok in pr.Path.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var ft = tok.Split('>');
            s = (Board)Call("Apply", s, int.Parse(ft[0]), int.Parse(ft[1]));
        }
        return (Board)Call("Apply", s, pr.From, pr.To);
    }

    static void DetailTraps()
    {
        foreach (var pr in Build82LevelChecks.Proofs)
        {
            if (pr.Level >= 18 && pr.Level <= 25) continue;
            Report("trap-" + pr.Level, TrapPost(pr), Build82LevelChecks.NodeCap);
        }
    }

    static void Detail()
    {
        DetailTraps();
        DetailLadder();
    }

    static void Bounded(string label, Board board, int cap, GardenSolve.Outlook expected, int seconds, long maxAllocatedMB)
    {
        GardenSolve.Report report = default;
        Exception error = null;
        long allocated = 0;
        var sw = Stopwatch.StartNew();
        var thread = new Thread(() =>
        {
            try
            {
                long start = GC.GetAllocatedBytesForCurrentThread();
                report = GardenSolve.Search(board, cap);
                allocated = GC.GetAllocatedBytesForCurrentThread() - start;
            }
            catch (Exception e) { error = e; }
        });
        thread.IsBackground = true;
        thread.Start();
        bool done = thread.Join(TimeSpan.FromSeconds(seconds));
        if (!done)
        {
            Check(label, false, "timed out after " + Sec(sw) + " s (limit " + seconds + " s)");
            Console.WriteLine("SUMMARY passed=" + pass + " failed=" + fail);
            Console.Out.Flush();
            Environment.Exit(1);
        }
        long mb = allocated / 1048576;
        bool ok = error == null && report.Outlook == expected && mb <= maxAllocatedMB;
        Console.WriteLine("REGRESSION " + label + " => " + report.Outlook + " nodes=" + report.Nodes +
            " moves=" + report.Moves + " time=" + Sec(sw) + " s allocMB=" + mb + (ok ? " PASS" : " FAIL"));
        Check(label, ok, error != null ? error.ToString() :
            "expected " + expected + ", got " + report.Outlook + "; allocated " + mb + " MB, limit " + maxAllocatedMB + " MB");
    }

    static void Regression()
    {
        var gift = (Board)Call("Unlock", LevelData.Open(IndexOf(39)));
        Bounded("garden-39-gift-bounded", gift, Build82LevelChecks.NodeCap, GardenSolve.Outlook.Winnable, 5, 512);

        for (int i = 0; i < LevelData.Count; i++)
        {
            var b = LevelData.Open(i);
            string before = GardenSolve.Key(b);
            int n = LevelData.Peek(i).Number;
            var r = GardenSolve.Search(b, Build82LevelChecks.NodeCap);
            Check("input-unchanged-" + n, before == GardenSolve.Key(b), "Search changed the caller's board");
            Check("winnable-" + n, r.Outlook == GardenSolve.Outlook.Winnable, r.Outlook.ToString());
            var u = GardenSolve.Search((Board)Call("Unlock", b), Build82LevelChecks.NodeCap);
            Check("gift-winnable-" + n, u.Outlook == GardenSolve.Outlook.Winnable, u.Outlook.ToString());
        }

        int traps = 0;
        foreach (var pr in Build82LevelChecks.Proofs)
        {
            if (pr.Level >= 18 && pr.Level <= 25) continue;
            traps++;
            var post = TrapPost(pr);
            var r = GardenSolve.Search(post, Build82LevelChecks.NodeCap);
            Check("trap-proof-" + pr.Level, r.Outlook == GardenSolve.Outlook.Tangled, r.Outlook.ToString());
        }
        Console.WriteLine("REGRESSION trap proofs checked=" + traps);

        Check("null-board", GardenSolve.Search(null).Outlook == GardenSolve.Outlook.Tangled, "null board");
        Check("empty-board", GardenSolve.Search(new Board()).Outlook == GardenSolve.Outlook.Winnable, "empty board");

        var limited = (Board)Call("Unlock", LevelData.Open(IndexOf(39)));
        var zero = GardenSolve.Search(limited, 0);
        Check("zero-cap-unknown", zero.Outlook == GardenSolve.Outlook.Unknown, zero.Outlook.ToString());

        // A complete set on a waiting feeder: check a single winning hop.
        var one = new Board();
        one.Live = new BirdColor?[] { BirdColor.Ruby, BirdColor.Gold };
        var from = new BranchState();
        var to = new BranchState();
        from.Birds.Add(new Bird(BirdColor.Ruby));
        for (int i = 0; i < 4; i++) to.Birds.Add(new Bird(BirdColor.Ruby));
        one.Branches.Add(from);
        one.Branches.Add(to);
        var win = GardenSolve.Search(one, 1);
        Check("one-hop-win", win.Outlook == GardenSolve.Outlook.Winnable && win.Moves == 1, win.Outlook + " moves=" + win.Moves);

        // Fill every limb so no legal hop exists.
        var stuck = new Board();
        stuck.Live = new BirdColor?[] { BirdColor.Peach, null };
        for (int i = 0; i < 2; i++)
        {
            var br = new BranchState();
            for (int k = 0; k < 5; k++) br.Birds.Add(new Bird((i + k) % 2 == 0 ? BirdColor.Ruby : BirdColor.Gold));
            stuck.Branches.Add(br);
        }
        Check("stuck-board", GardenSolve.Search(stuck).Outlook == GardenSolve.Outlook.Tangled, "stuck board");

        // Default caller limits: an arbitrary large cap must still terminate.
        var a = GardenSolve.Search(gift, Build82LevelChecks.NodeCap);
        var again = GardenSolve.Search(gift, Build82LevelChecks.NodeCap);
        Check("deterministic", a.Outlook == again.Outlook && a.Nodes == again.Nodes && a.Moves == again.Moves, "repeated search differs");
    }
}
