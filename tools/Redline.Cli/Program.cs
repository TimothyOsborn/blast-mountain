using System.Globalization;
using Redline.Sim;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

if (args.Length == 0)
{
    PrintUsage();
    return 2;
}

try
{
    return args[0] switch
    {
        "run" => Run(args[1..]),
        "record" => Record(args[1..]),
        "verify" => Verify(args[1..]),
        "rebake" => Rebake(args[1..]),
        "map" => Map(args[1..]),
        "bot-boss" => RunBossBot(args[1..]),
        "bot-climb" => RunClimbBot(args[1..]),
        _ => Usage(),
    };
}
catch (Exception e)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 1;
}

static int Usage() { PrintUsage(); return 2; }

static void PrintUsage()
{
    Console.WriteLine("""
        redline - Redline Apex simulation tool

          run <script.txt|replay.rpl> [--trace TICKS] [--from TICK] [--set Key=Value ...]
              Simulate an input script or replay headless and print a trace (every TICKS ticks and on events).
          record <script.txt> <out.rpl> [--set Key=Value ...] [--comment TEXT]
              Compile an input script into a replay file with expectations of the final state.
          verify <replay.rpl> [...]
              Re-simulate replays and compare against their expectations. Exit 1 on any mismatch.
          rebake <replay.rpl> [...]
              Re-simulate replays and overwrite their expectations (after an intended simulation change).
          map [climb|gym]
              Print a level as ASCII (# solid, = one-way, ^ spikes). Default: climb.
          bot-boss <out.rpl> [--level climb|gym] [--seconds N] [--trace TICKS] [--set Key=Value ...]
              Fight the test boss from the boss-gate belay with the test bot (base moves and basic shot only)
              and save its inputs as a replay. Default level: climb.
          bot-climb <out.rpl> [--trace TICKS]
              Climb from Base Camp to the boss gate and fight the Test Ram. Saves the inputs as a replay.
        """);
}

static Replay LoadAny(string path, Tuning tuning)
{
    var text = File.ReadAllText(path);
    return text.StartsWith("redline-replay", StringComparison.Ordinal) ? Replay.Parse(text) : InputScript.ToReplay(text, tuning);
}

static Tuning ParseSets(IList<string> args)
{
    var t = new Tuning();
    for (int i = 0; i < args.Count; i++)
    {
        if (args[i] != "--set") continue;
        var kv = args[i + 1].Split('=');
        t.Set(kv[0], Tuning.ParseValue(kv[1]));
    }
    return t;
}

static string Opt(IList<string> args, string name, string fallback)
{
    int i = args.IndexOf(name);
    return i >= 0 && i + 1 < args.Count ? args[i + 1] : fallback;
}

static string Px(int sub) => (sub / (double)Fx.One).ToString("0.00");

static int Run(string[] args)
{
    var list = args.ToList();
    var replay = LoadAny(args[0], ParseSets(list));
    long every = long.Parse(Opt(list, "--trace", "30"));
    long from = long.Parse(Opt(list, "--from", "0"));
    var player = new ReplayPlayer(replay);
    var w = player.World;
    Console.WriteLine("  tick       x       y     vx     vy  hp state      room input     events");
    while (!player.Finished)
    {
        var input = player.StepOne();
        var interesting = w.Events & ~(SimEvents.Shot | SimEvents.EnemyHit);
        if (w.Tick >= from && (w.Tick % every == 0 || interesting != SimEvents.None))
        {
            var p = w.Player;
            Console.WriteLine($"{w.Tick,6} {Px(p.X),7} {Px(p.Y),7} {Px(p.Vx),6} {Px(p.Vy),6} {p.Hp,3} {p.State,-10} {w.Room,4} {input,-9} " +
                              $"k={w.EnemiesKilled} {(w.Events == SimEvents.None ? "" : w.Events.ToString())}" +
                              (w.Boss is { Active: true } b ? $"  boss hp={b.Hp} state={b.State} x={Px(b.X)}" : ""));
        }
    }
    PrintSummary(w);
    return 0;
}

static void PrintSummary(World w)
{
    var p = w.Player;
    Console.WriteLine($"final: tick={w.Tick} pos=({Px(p.X)}, {Px(p.Y)}) state={p.State} hp={p.Hp} deaths={p.Deaths} hits={p.HitsTaken} " +
                      $"room={w.Room} kills={w.EnemiesKilled} boss_hp={w.Boss?.Hp} boss_defeats={w.BossDefeats} hash={w.ComputeStateHash():x16}");
}

static int Record(string[] args)
{
    var list = args.ToList();
    var tuning = ParseSets(list);
    var replay = InputScript.ToReplay(File.ReadAllText(args[0]), tuning);
    replay.Comments.Add(Opt(list, "--comment", $"Compiled from input script {Path.GetFileName(args[0])}"));
    var w = ReplayPlayer.Run(replay);
    foreach (var kv in Replay.CaptureExpectations(w)) replay.Expectations[kv.Key] = kv.Value;
    replay.Save(args[1]);
    PrintSummary(w);
    Console.WriteLine($"wrote {args[1]} ({replay.TickCount} ticks)");
    return 0;
}

static int Verify(string[] args)
{
    int failures = 0;
    foreach (var path in args)
    {
        var replay = Replay.Load(path);
        if (replay.Expectations.Count == 0)
        {
            Console.WriteLine($"SKIP {path}: no expectations");
            continue;
        }
        var actual = Replay.CaptureExpectations(ReplayPlayer.Run(replay));
        var diffs = replay.Expectations
            .Where(kv => !actual.TryGetValue(kv.Key, out var a) || a != kv.Value)
            .Select(kv => $"{kv.Key}: expected {kv.Value}, got {(actual.TryGetValue(kv.Key, out var a) ? a : "<missing>")}")
            .ToList();
        if (diffs.Count == 0) Console.WriteLine($"PASS {path} ({replay.TickCount} ticks, hash {actual["hash"]})");
        else
        {
            failures++;
            Console.WriteLine($"FAIL {path}");
            foreach (var d in diffs) Console.WriteLine($"  {d}");
        }
    }
    return failures == 0 ? 0 : 1;
}

static int Rebake(string[] args)
{
    foreach (var path in args)
    {
        var replay = Replay.Load(path);
        var w = ReplayPlayer.Run(replay);
        replay.Expectations.Clear();
        foreach (var kv in Replay.CaptureExpectations(w)) replay.Expectations[kv.Key] = kv.Value;
        replay.Save(path);
        Console.WriteLine($"rebaked {path}");
        PrintSummary(w);
    }
    return 0;
}

static int RunBossBot(string[] args)
{
    var list = args.ToList();
    var tuning = ParseSets(list);
    int seconds = int.Parse(Opt(list, "--seconds", "120"));
    long every = long.Parse(Opt(list, "--trace", "60"));
    string levelId = Opt(list, "--level", Climb.LevelId);
    var level = Level.ById(levelId);
    var gate = level.Spawns.Last(s => s.Kind == SpawnKind.Belay);
    var start = FxVec.FromPx(gate.X, gate.Y);
    level.Start = start;
    var w = new World(level, tuning.Clone());
    var recorder = new ReplayRecorder(level.Id, tuning, start);
    var bot = new BossBot();
    long stopAt = seconds * World.SimHz;
    while (w.Tick < stopAt)
    {
        var input = bot.Next(w);
        recorder.Record(input);
        w.Step(input);
        if (w.Tick % every == 0 || (w.Events & (SimEvents.PlayerHurt | SimEvents.PlayerDied | SimEvents.BossDefeated)) != 0)
            Console.WriteLine($"{w.Tick,6} x={Px(w.Player.X),7} hp={w.Player.Hp} {w.Player.State,-9} boss hp={w.Boss!.Hp,2} {w.Boss.State,2} x={Px(w.Boss.X)} {w.Events}");
        if (w.Events.HasFlag(SimEvents.BossDefeated)) stopAt = Math.Min(stopAt, w.Tick + 60);
    }
    var replay = recorder.Replay;
    replay.Comments.Add($"Test boss fight by the CLI boss bot (redline bot-boss) on {level.Id}: base moves and the basic shot only.");
    foreach (var kv in Replay.CaptureExpectations(w)) replay.Expectations[kv.Key] = kv.Value;
    replay.Save(args[0]);
    PrintSummary(w);
    Console.WriteLine($"wrote {args[0]} ({replay.TickCount} ticks)");
    return 0;
}

static int RunClimbBot(string[] args)
{
    var list = args.ToList();
    long every = long.Parse(Opt(list, "--trace", "60"));
    var tuning = new Tuning();
    var level = Climb.Build();
    var w = new World(level, tuning.Clone());
    var recorder = new ReplayRecorder(Climb.LevelId, tuning);
    var bot = new ClimbBot();
    int stopAt = 60 * 180;
    while (w.Tick < stopAt)
    {
        var input = bot.Next(w);
        recorder.Record(input);
        w.Step(input);
        if (w.Tick % every == 0 || (w.Events & (SimEvents.PlayerDied | SimEvents.Belay | SimEvents.BelayLost | SimEvents.BossDefeated | SimEvents.RoomChanged)) != 0)
            Console.WriteLine($"{w.Tick,6} x={Px(w.Player.X),7} y={Px(w.Player.Y),7} room={w.Room} goal={bot.Goal} in={input} g={(w.Player.Grounded ? 1 : 0)} hp={w.Player.Hp} deaths={w.Player.Deaths} lit={w.LitBelays} {w.Events}");
        if (w.BossDefeats > 0) stopAt = (int)Math.Min(stopAt, w.Tick + 30);
        if (w.Player.Deaths > 8) break;
    }
    var replay = recorder.Replay;
    replay.Comments.Add("Greybox climb by the CLI climb bot (redline bot-climb): Base Camp to the Test Ram.");
    foreach (var kv in Replay.CaptureExpectations(w)) replay.Expectations[kv.Key] = kv.Value;
    replay.Save(args[0]);
    PrintSummary(w);
    Console.WriteLine($"wrote {args[0]} ({replay.TickCount} ticks) boss={bot.FightingBoss}");
    return w.BossDefeats > 0 ? 0 : 1;
}

static int Map(string[] args)
{
    string id = args.Length > 0 ? args[0] : Climb.LevelId;
    Console.Write(Level.ById(id).ToAscii());
    return 0;
}
