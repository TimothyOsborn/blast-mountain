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
        "autopilot" => RunAutopilot(args[1..]),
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

          run <script.txt|replay.rpl> [--trace SECONDS] [--set Key=Value ...]
              Simulate an input script or replay headless and print a trace and summary.
          record <script.txt> <out.rpl> [--set Key=Value ...] [--comment TEXT]
              Compile an input script into a replay file with expectations of the final state.
          verify <replay.rpl> [...]
              Re-simulate replays and compare against their expectations. Exit 1 on any mismatch.
          rebake <replay.rpl> [...]
              Re-simulate replays and overwrite their expectations (after an intended physics change).
          autopilot <out.rpl> [--mistakes] [--seconds N] [--trace SECONDS] [--prefix script.txt] [--set Key=Value ...]
              Drive the test climb with a keyboard-only test bot (optionally after a scripted prefix) and save
              the run as a replay. Used to check the course is completable with the base kit.
        """);
}

static int RunAutopilot(string[] args)
{
    var list = args.ToList();
    var tuning = ParseSets(list);
    double seconds = double.Parse(Opt(list, "--seconds", "120"));
    double traceEvery = double.Parse(Opt(list, "--trace", "1"));
    string prefixPath = Opt(list, "--prefix", "");
    var prefix = prefixPath.Length > 0 ? InputScript.Compile(File.ReadAllText(prefixPath)) : new List<InputFrame>();

    var recorder = new ReplayRecorder(TestClimb.LevelId, tuning);
    var bot = new WheelBot(Level.ById(TestClimb.LevelId), tuning.Clone());
    var pilot = new Autopilot(list.Contains("--mistakes") ? Autopilot.MistakesPlan : Autopilot.ClimbPlan);
    long traceTicks = Math.Max(1, (long)Math.Round(traceEvery * WheelBot.SimHz));
    long maxTicks = (long)(seconds * WheelBot.SimHz);
    long summitHold = -1;
    while (bot.Tick < maxTicks)
    {
        var input = bot.Tick < prefix.Count ? prefix[(int)bot.Tick] : pilot.Next(bot);
        recorder.Record(input);
        bot.Step(input);
        if (bot.Tick % traceTicks == 0 || (bot.Events & ~BotEvents.Landed) != 0)
            Console.WriteLine($"{bot.Tick / (double)WheelBot.SimHz,7:0.00} x={bot.WheelPos.X,7:0.00} y={bot.WheelPos.Y,6:0.00} v={bot.Speed,5:0.00} tilt={bot.TiltRadians * 180 / Math.PI,6:0.0} {bot.Mode,-9} {input,-14} {(bot.Events == BotEvents.None ? "" : bot.Events.ToString())}" +
                              (bot.Events.HasFlag(BotEvents.Fell) ? $" drop={bot.LastFallHeight:0.0}m" : ""));
        if (bot.Summited && summitHold < 0) summitHold = bot.Tick + 2 * WheelBot.SimHz;
        if (summitHold >= 0 && bot.Tick >= summitHold) break;
    }
    var replay = recorder.Replay;
    replay.Comments.Add(Opt(list, "--comment", "Recorded from the keyboard-only test autopilot (tools/Redline.Cli autopilot)."));
    foreach (var kv in Replay.CaptureExpectations(bot)) replay.Expectations[kv.Key] = kv.Value;
    replay.Save(args[0]);
    PrintSummary(bot);
    Console.WriteLine($"wrote {args[0]} ({replay.TickCount} ticks)");
    return 0;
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

static int Run(string[] args)
{
    var list = args.ToList();
    var replay = LoadAny(args[0], ParseSets(list));
    double traceEvery = double.Parse(Opt(list, "--trace", "0.5"));
    var player = new ReplayPlayer(replay);
    var bot = player.Bot;
    long traceTicks = Math.Max(1, (long)Math.Round(traceEvery * WheelBot.SimHz));
    Console.WriteLine("   time      x       y    speed   tilt  susp  mode       in             events");
    while (!player.Finished)
    {
        var input = player.StepOne();
        bool log = bot.Tick % traceTicks == 0 || (bot.Events & ~(BotEvents.Landed)) != 0;
        if (log)
        {
            Console.WriteLine(
                $"{bot.Tick / (double)WheelBot.SimHz,7:0.000} {bot.WheelPos.X,7:0.00} {bot.WheelPos.Y,7:0.00} {bot.Speed,6:0.00} {bot.TiltRadians * 180 / Math.PI,6:0.0} " +
                $"{(bot.TorsoPos - bot.WheelPos).Length - 0.55,5:0.000} {bot.Mode,-10} {input,-14} {(bot.Events == BotEvents.None ? "" : bot.Events.ToString())}" +
                (bot.Events.HasFlag(BotEvents.Fell) ? $" drop={bot.LastFallHeight:0.0}m" : ""));
        }
    }
    PrintSummary(bot);
    return 0;
}

static void PrintSummary(WheelBot bot)
{
    Console.WriteLine($"final: t={bot.Tick / (double)WheelBot.SimHz:0.00}s pos={bot.WheelPos} mode={bot.Mode} tilt={bot.TiltRadians * 180 / Math.PI:0.0}deg " +
                      $"bails={bot.Bails} falls={bot.Falls} heightLost={bot.TotalHeightLost:0.0} maxY={bot.MaxHeight:0.00} summit={(bot.Summited ? (bot.SummitTick / (double)WheelBot.SimHz).ToString("0.00") + "s" : "no")} " +
                      $"hash={bot.ComputeStateHash():x16}");
}

static int Record(string[] args)
{
    var list = args.ToList();
    var tuning = ParseSets(list);
    var replay = InputScript.ToReplay(File.ReadAllText(args[0]), tuning);
    replay.Comments.Add(Opt(list, "--comment", $"Compiled from input script {Path.GetFileName(args[0])}"));
    var bot = ReplayPlayer.Run(replay);
    foreach (var kv in Replay.CaptureExpectations(bot)) replay.Expectations[kv.Key] = kv.Value;
    replay.Save(args[1]);
    PrintSummary(bot);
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
        var bot = ReplayPlayer.Run(replay);
        replay.Expectations.Clear();
        foreach (var kv in Replay.CaptureExpectations(bot)) replay.Expectations[kv.Key] = kv.Value;
        replay.Save(path);
        Console.WriteLine($"rebaked {path}");
        PrintSummary(bot);
    }
    return 0;
}
