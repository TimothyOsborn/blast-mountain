using Redline.Sim;
using Xunit;

namespace Redline.Sim.Tests;

public class SimulationTests
{
    private static WheelBot NewBot(Tuning? tuning = null) => new(TestClimb.Build(), tuning ?? new Tuning());

    private static WheelBot RunScript(string script, Tuning? tuning = null)
    {
        var bot = NewBot(tuning);
        foreach (var f in InputScript.Compile(script)) bot.Step(f);
        return bot;
    }

    [Fact]
    public void DetMathMatchesSystemMath()
    {
        for (double x = -50; x <= 50; x += 0.0137)
        {
            Assert.InRange(DetMath.Sin(x) - Math.Sin(x), -1e-10, 1e-10);
            Assert.InRange(DetMath.Cos(x) - Math.Cos(x), -1e-10, 1e-10);
        }
    }

    [Fact]
    public void IdleRobotStaysUprightOnTheGyro()
    {
        var bot = RunScript("0 -\nend 10");
        Assert.Equal(BotMode.Riding, bot.Mode);
        Assert.InRange(bot.TiltRadians, -0.01, 0.01);
        Assert.InRange(bot.WheelPos.X, -0.01, 0.01);
        Assert.True(bot.WheelGrounded);
    }

    [Fact]
    public void SameInputsGiveBitIdenticalStates()
    {
        const string script = "0 -\n0.5 W\n2 W D\n2.4 W\n4 S\n5 F\n5.3 W A\n7 -\nend 9";
        var a = RunScript(script);
        var b = RunScript(script);
        Assert.Equal(a.ComputeStateHash(), b.ComputeStateHash());
        Assert.Equal(a.Tick, b.Tick);
    }

    [Fact]
    public void DifferentInputsGiveDifferentStates()
    {
        var a = RunScript("0 W\nend 2");
        var b = RunScript("0 W=0.99\nend 2");
        Assert.NotEqual(a.ComputeStateHash(), b.ComputeStateHash());
    }

    [Fact]
    public void DrivingMovesForwardAndTurningReversesIt()
    {
        var bot = RunScript("0 -\n0.5 W=0.6\nend 3");
        Assert.True(bot.WheelPos.X > 2, $"x={bot.WheelPos.X}");
        Assert.Equal(1, bot.Facing);

        var turned = RunScript("0 F\n0.3 W=0.6\nend 3");
        Assert.Equal(-1, turned.Facing);
        Assert.True(turned.WheelPos.X < -1, $"x={turned.WheelPos.X}");
    }

    [Fact]
    public void TurnRespectsItsCooldownAndNeedsAFreshPress()
    {
        var bot = NewBot();
        var press = InputFrame.FromAnalog(0, 0, 0, true);
        bot.Step(press);
        Assert.Equal(-1, bot.Facing);
        for (int i = 0; i < 200; i++) bot.Step(press); // held: no repeat
        Assert.Equal(-1, bot.Facing);
        bot.Step(InputFrame.Idle);
        bot.Step(press);
        Assert.Equal(1, bot.Facing);
        bot.Step(InputFrame.Idle);
        bot.Step(press); // within cooldown
        Assert.Equal(1, bot.Facing);
    }

    [Fact]
    public void HoldingLeanFaceplantsIntoAHeadHitBailThenReboots()
    {
        var bot = NewBot();
        bool bailed = false;
        foreach (var f in InputScript.Compile("0 D\nend 2"))
        {
            bot.Step(f);
            bailed |= bot.Events.HasFlag(BotEvents.Bail);
        }
        Assert.True(bailed);
        Assert.Equal(1, bot.Bails);
        Assert.NotEqual(BotMode.Riding, bot.Mode);

        // No input while bailed has any effect; the robot reboots where it came to rest.
        for (int i = 0; i < 6 * WheelBot.SimHz && bot.Mode != BotMode.Riding; i++) bot.Step(InputFrame.FromAnalog(1, 0, 1, false));
        Assert.Equal(BotMode.Riding, bot.Mode);
        Assert.InRange(bot.TiltRadians, -0.2, 0.2);
        Assert.Equal(1, bot.Bails);
    }

    [Fact]
    public void FullThrottleLaunchWhipsTheTorsoBackButIsSurvivable()
    {
        var bot = NewBot();
        double maxTilt = 0;
        foreach (var f in InputScript.Compile("0 W\nend 3"))
        {
            bot.Step(f);
            maxTilt = Math.Max(maxTilt, bot.TiltRadians);
        }
        Assert.Equal(0, bot.Bails);
        Assert.InRange(maxTilt * 180 / Math.PI, 20, 80);
    }

    [Fact]
    public void GyroOnlyActsOnTheGround()
    {
        var bot = NewBot();
        // Lift the robot well clear of the ground with a small tilt and no spin.
        var lift = new Vec2(0, 6);
        bot.WheelPos += lift;
        bot.TorsoPos += lift;
        bot.TorsoAngle = 0.3;
        bot.TorsoPos = bot.WheelPos - WheelBotGeometry.AnchorLocal.Rotate(DetMath.Cos(0.3), DetMath.Sin(0.3));
        for (int i = 0; i < 48; i++) bot.Step(InputFrame.Idle);
        Assert.False(bot.WheelGrounded);
        // Without the gyro, nothing rights the torso in the air (only the pivot spring settles).
        Assert.True(bot.TiltRadians > 0.2, $"tilt={bot.TiltRadians}");
    }

    [Fact]
    public void VoltModeAppliesOneImpulsePerPress()
    {
        var tuning = new Tuning { LeanMode = LeanModel.Volt };
        var bot = NewBot(tuning);
        int volts = 0;
        var hold = InputFrame.FromAnalog(0, 0, 1, false);
        for (int i = 0; i < 120; i++)
        {
            bot.Step(hold);
            if (bot.Events.HasFlag(BotEvents.Volt)) volts++;
        }
        Assert.Equal(1, volts);
    }

    [Fact]
    public void BrakingAtAStandstillCreepsBackwards()
    {
        var bot = RunScript("0 S\nend 3");
        Assert.True(bot.WheelPos.X < -0.5, $"x={bot.WheelPos.X}");
        Assert.Equal(BotMode.Riding, bot.Mode);
    }

    [Fact]
    public void ReplayRoundTripsThroughTextExactly()
    {
        var tuning = new Tuning { Gravity = 7.123456789, LeanTorque = 41.5 };
        var replay = InputScript.ToReplay("0 -\n0.5 W\n1.5 W D=0.37\n2 F\n2.2 S=0.5\nend 4", tuning);
        replay.TuningEvents.Add(new TuningEvent(300, "GyroMaxTorque", 33.3));
        replay.TuningEvents.Add(new TuningEvent(500, "LeanMode", 1));

        var parsed = Replay.Parse(replay.Serialize());
        Assert.Equal(replay.Frames, parsed.Frames);
        Assert.Equal(replay.TuningEvents, parsed.TuningEvents);
        Assert.Equal(replay.InitialTuning.ComputeHash(), parsed.InitialTuning.ComputeHash());
        Assert.Equal(ReplayPlayer.Run(replay).ComputeStateHash(), ReplayPlayer.Run(parsed).ComputeStateHash());
    }

    [Fact]
    public void LiveSessionWithTuningChangesReplaysIdentically()
    {
        // Simulate a live session: tuning changes mid-run are recorded and must replay exactly.
        var tuning = new Tuning();
        var level = TestClimb.Build();
        var live = new WheelBot(level, tuning.Clone());
        var recorder = new ReplayRecorder(level.Id, tuning);
        var frames = InputScript.Compile("0 -\n0.3 W\n1.2 W D\n1.6 W\n3 S\nend 5");
        for (int i = 0; i < frames.Count; i++)
        {
            if (i == 400)
            {
                live.Tuning.Set("MotorTorque", 70);
                recorder.RecordTuningChange(live.Tick, "MotorTorque", 70);
            }
            if (i == 700)
            {
                live.Tuning.Set("LeanMode", 1);
                recorder.RecordTuningChange(live.Tick, "LeanMode", 1);
            }
            recorder.Record(frames[i]);
            live.Step(frames[i]);
        }

        var replayed = ReplayPlayer.Run(Replay.Parse(recorder.Replay.Serialize()));
        Assert.Equal(live.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void InputQuantisationIsStable()
    {
        var f = InputFrame.FromAnalog(0.5, 0.25, -0.5, true);
        Assert.Equal(128, f.Throttle);
        Assert.Equal(64, f.Brake);
        Assert.Equal(-64, f.Lean);
        Assert.True(f.Turn);
    }

    [Fact]
    public void TerrainPolygonsAreClosedAndCounterClockwise()
    {
        var level = TestClimb.Build();
        foreach (var poly in level.Terrain.Polygons)
            Assert.True(TerrainPolygon.SignedArea(poly.Points) > 0);
        Assert.True(level.Terrain.SegmentCount > 50);
    }
}
