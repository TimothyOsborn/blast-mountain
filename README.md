# Redline Apex — M0 prototype

A 2D physics climb as a fragile one-wheeled robot. This repository holds the **M0 physics prototype** from the
game design document: the Wheel-bot with the base kit only (drive, brake, lean, turn; no hop), custom
deterministic fixed-timestep physics, a self-righting ground gyro, head-strike bails, a greybox test climb,
deterministic replays and a headless replay regression test. Art is placeholder shapes only.

- Engine: **Godot 4.8 (.NET)** with **C#** (.NET 10)
- Simulation: plain C# library (`src/Redline.Sim`) with no engine dependency, stepped at a fixed **240 Hz**
- Rendering interpolates between simulation states; the camera looks ahead, zooms out with speed and never rotates

## Repository layout

| Path | What |
|---|---|
| `src/Redline.Sim/` | Deterministic simulation: wheel-bot dynamics, terrain collision, tuning, replays, the test climb |
| `game/` | Godot 4.8 C# project: input, rendering, camera, debug overlay, live tuning panel, replay record/playback |
| `tests/Redline.Sim.Tests/` | xUnit tests, including the replay regression test |
| `replays/` | Recorded replays (`*.rpl`) with expected final states; every file here is a regression test |
| `tools/Redline.Cli/` | `redline` CLI: run input scripts headless, record, verify and rebake replays, test autopilot |
| `.github/workflows/ci.yml` | CI: .NET tests, CLI replay verification, Godot headless build plus in-engine replay verification |

## Running

Requirements: [.NET SDK 10](https://dotnet.microsoft.com/download) and the
[Godot 4.8 .NET editor](https://godotengine.org/download) (the ".NET" build, not the standard one).

```bash
# Run the game from the editor: open game/project.godot in Godot 4.8 .NET and press F5.
# Or from the command line:
dotnet build game/RedlineApex.csproj
godot --path game

# Start straight into a replay:
godot --path game -- --play-replay ../replays/autopilot-headhit-and-fall.rpl
```

Other game options (after `--`): `--replay-dir DIR` (where F6 saves, default `user://replays`),
`--tuning FILE` (`Key=Value` lines), `--default-tuning` (ignore your saved tuning), `--loop-replay`.

### Tests (headless)

```bash
dotnet test tests/Redline.Sim.Tests                      # unit tests + replay regression
dotnet run --project tools/Redline.Cli -- verify replays/*.rpl
godot --headless --path game --import                     # first time only
godot --headless --path game -- --verify-replays ../replays   # same check inside the Godot runtime
godot --headless --path game -- --input-selftest              # keyboard + gamepad bindings, synthetic events
```

The replay regression test re-simulates every `replays/*.rpl` from its recorded inputs and compares the final
state with the expectations stored in the file: a 64-bit hash over every bit of the simulation state, plus
readable values (position, tilt, mode, bails, falls, summit tick). One flipped bit anywhere fails the test.

## Controls

| Action | Gamepad | Keyboard | Behaviour |
|---|---|---|---|
| Drive | Right trigger (analog) | W / Up | Hub torque in the facing direction. Too much at once whips the torso back. |
| Brake / reverse | Left trigger (analog) | S / Down | Brakes the wheel (pitches the head forward). Held at a standstill, creeps backwards. |
| Lean | Left stick X (analog) | A / D, Left / Right | Torso torque: A = counter-clockwise, D = clockwise. Shifts weight on the ground, rotates you in the air. |
| Turn | B | F | Swivel to face the other way. |
| Lean model | Back / Select | Tab | Toggle analog lean and Elasto Mania style volts (one fixed impulse per press). |
| Restart (debug only) | Start | F5 | Back to the start with a fresh recording. Not part of the game design (no resets). |
| Save replay | | F6 | Saves the current run (inputs plus tuning changes) with its expected final state. |
| Play replay | | F7 | Plays the last saved replay and checks the final state matches ("REPLAY VERIFIED"). |
| Tuning panel | | F1 | Live sliders for every physics parameter (mouse). |
| Debug overlay | | F2 | Speed, tilt, suspension, mode, height, falls, bails, inputs, key tuning values. |
| Colliders | | F3 | Shows the wheel, torso and head colliders (the head is red). |

Keyboard input is digital (full drive or nothing); there is no hidden smoothing, by design.

## The rules the prototype implements

- **Bodies:** a wheel (radius 0.45 m) and a torso joined by a sprung pivot at the hub (suspension along the
  torso axis, stiff sideways). Wheel, hip and chest colliders can scrape terrain. **The head is the only weak point.**
- **Hub motor and brake** act between wheel and torso, so a share of their torque kicks the torso
  (`MotorReactionScale`). Acceleration and braking also pitch the torso through its own inertia.
- **Ground gyro:** a fixed PD self-righting torque towards upright, capped at `GyroMaxTorque`, only while the
  wheel touches terrain. Identical for every player. Full lean beats it past about 30 degrees, so you can flip yourself.
- **Head strike = bail** (any touch by default, `HeadHitSpeed = 0`): controls cut out, the robot ragdolls, and
  when it comes to rest it reboots upright *where it lies*. No reset, no checkpoint. A short head-hit grace
  follows a reboot so you are not instantly bailed again.
- **Falls:** an airborne drop of 3 m or more counts as a fall and the height lost is tracked. Height is the
  currency; there are no checkpoints in the test climb.
- **Determinism:** fixed 240 Hz step, quantised inputs (bytes), no randomness, no wall-clock time, no engine
  physics. Trigonometry uses `DetMath` (pure IEEE arithmetic) because `Math.Sin`/`Math.Cos` can differ between
  platforms and runtimes.

## The greybox test climb

Left to right: start flat, a gentle slope, five 0.17 m steps, rolling bumps, a **low overhang** (head hazard),
a **31 degree slope**, a **ravine jump** (miss it and you drop ~9 m into the valley), the valley exit ramp, and a
31 then 37 degree **final pitch** to the summit flag. The keyboard-only test autopilot reaches the summit in about
49 s with drive, brake and lean only, which checks the GDD's level rule that the base kit is enough.

## Tuning

Open the panel with **F1** and drag sliders while driving; every change is recorded into the replay at the tick it
happened, so replays stay exact. **Save as my defaults** writes `user://tuning.cfg` (loaded at start-up);
**Reset to defaults** restores the built-in values from `src/Redline.Sim/Tuning.cs`.

The knobs that matter most for feel:

| Parameter | Default | Effect |
|---|---|---|
| `GyroMaxTorque` | 60 N·m | Ceiling of the self-righting torque. The main "hard but fair" dial: lower = more QWOP, higher = sticky. |
| `GyroStiffness` / `GyroDamping` | 120 / 20 | How eagerly the gyro returns to upright, and how much it damps wobble. |
| `LeanTorque` | 44 N·m | Analog lean strength. Above the gyro cap's effective hold it lets you flip yourself on the ground. |
| `MotorTorque` | 48 N·m | Hub torque. Enough to climb about 35 degrees from slow; more torque = more whip on launch. |
| `MotorReactionScale` | 0.3 | Share of drive and brake torque fed into the torso (1 = physically correct and very twitchy). |
| `BrakeTorque` | 30 N·m | Higher = shorter stops, but hard braking flips you over the bars. |
| `VoltImpulse` / `VoltCooldown` | 2.4 N·m·s / 0.35 s | Volt lean model strength and repeat rate. |
| `Gravity` | 7.5 m/s² | Slightly low, per the GDD. |
| `WheelFriction` | 1.6 | Exaggerated grip. |
| `SuspensionStiffness` / `Damping` / `Travel` | 2200 / 110 / 0.14 | Bounce of the sprung torso. |

Reference behaviour with the defaults: full throttle from a standstill whips the torso back about 40 degrees and
recovers; holding lean alone faceplants in about a second; full brake from 7 m/s pitches forward about 57 degrees
and recovers.

## Replays

`*.rpl` is a small text format: the level, the tuning at tick 0, `event` lines for every live tuning change,
run-length encoded `input` lines (`count throttle brake lean buttons`), and `expect` lines for the final state.

```bash
# Record a scripted input timeline into a replay (see InputScript.cs for the syntax)
dotnet run --project tools/Redline.Cli -- record my-script.txt replays/my-test.rpl
# Run anything headless with a trace
dotnet run --project tools/Redline.Cli -- run replays/autopilot-clean-summit.rpl --trace 1
# After an intended physics change, re-bake the expectations (review the diff!)
dotnet run --project tools/Redline.Cli -- rebake replays/*.rpl
```

Recorded replays in `replays/`:

- `autopilot-clean-summit.rpl`: clean keyboard-only run to the summit.
- `autopilot-headhit-and-fall.rpl`: flips onto its head on the 31 degree slope (bail, tumbles back down), then
  under-commits the ravine jump and falls 9.4 m into the valley, then still summits.
- `autopilot-volt-mode.rpl`: the same autopilot using volts.

To add a live recording as a regression test: play, press **F6**, and copy the saved file from the replay
directory into `replays/` (start the game with `--replay-dir ../replays` to save there directly).

## M0 status against the GDD exit criteria

| GDD M0 item | Status |
|---|---|
| Godot + C# | Done (Godot 4.8 .NET, C# on .NET 10). |
| Wheel-bot physics, custom, fixed timestep | Done (240 Hz, interpolated rendering). |
| Both lean models (analog and volts) | Done, toggle with Tab. Which one to keep is a feel decision. |
| Head bails | Done (ragdoll, reboot where it lies, no reset). |
| Replay test | Done (xUnit, CLI and in-Godot headless, all in CI). |
| Exit: "Replays deterministic" | Met on one platform (Linux x64; Debug and Release builds agree). Cross-platform (Windows, Steam Deck) not yet verified. |
| Exit: "Fun to drive with no goals" | Needs human playtesting; it can't be verified by tests. |
| Local ComfyUI, one AI part edited and rigged in-engine with unifying shaders; exit: "AI-to-rig pipeline works" | Not in this pass (placeholder shapes only, by request). |
| Trademark and Steam store name search for "Redline Apex"; exit: "Title cleared or replaced" | Not in this pass (not a coding task). |

Known limitations: the valley route after a missed ravine jump costs height but little time (it rejoins the main
route); the renderer is the GL Compatibility one so it runs on machines without a GPU.
