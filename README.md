# Redline Apex: the Scrapyard climb

A precision action platformer with rage-game stakes. The default level is one continuous climb:
Base Camp, a spine, one junction belay, one spur, and a boss gate. The M0 movement gym is still available with
`--level gym`.

It contains:

- a deterministic 60 Hz integer fixed-point simulation with tile AABB collision;
- Piton's run, variable jump, dash, dash-jump, wall-slide and wall-jump, with HP, knockback, invulnerability,
  instant-kill spikes and belay respawns;
- the Redline heat blaster behind a swappable weapon interface: heat as power, a red band, overheat lockout, a perfect-vent blast, and recoil on red-band shots;
- a double-jump cache, two locked waves, Ramjaw, Plow Charge and a summit beacon, plus the original gym;
- falls with no damage, belays that light on touch and go dark if you fall below them, and death back to the highest lit belay;
- live tuning, a debug overlay, a hitbox view, replays, a CLI and headless regression tests.

The game renders at 640 x 360 and is shown at a whole-number scale. Telegraph, shot, heat, vent and fall cues are synthesised at startup.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and
[Godot 4.8 .NET](https://godotengine.org/download) (the "mono" build).

```bash
dotnet build game/RedlineApex.csproj
godot --path game                       # or open game/project.godot in the Godot editor and press F5
```

Useful options go after `--`:

```bash
godot --path game -- --room 4                       # climb rooms: 0 camp, 1 junction, 2 precision, 3 combat, 4 boss gate, 5 catch
godot --path game -- --level gym --room 3           # M0 gym boss gate
godot --path game -- --play-replay ../replays/climb-ascent.rpl
godot --path game -- --play-replay ../replays/boss-fight.rpl
godot --path game -- --play-replay ../replays/movement-tour.rpl,../replays/combat-run.rpl --loop-replay
godot --path game -- --default-tuning               # ignore your saved tuning
godot --path game -- --tuning my.cfg                # Key=Value lines, e.g. DashSpeed=900
godot --path game -- --no-overlay --fps-log
```

The demo video was rendered with Godot's Movie Maker mode, which renders every frame at a fixed 60 FPS:

```bash
godot --path game --resolution 1280x720 --write-movie demo.avi --fixed-fps 60 -- --no-overlay \
  --play-replay ../replays/climb-ascent.rpl --quit-after-playlist
```

## Controls

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Move | Arrows or WASD | D-pad or left stick (counts past half tilt) |
| Jump (hold for higher) | Space or K | A |
| Dash (tap for short, hold for full) | Shift or L | B or right trigger |
| Fire (hold for repeated blaster shots, tap for Plow) | J | X |
| Pause / resume | Esc | Start |
| Vent | U | Y |
| Use coolant | C | LT |
| Previous / next weapon | Q / E | LB / RB |
| Back to the blaster | R | LB + RB |

Dash-jump: jump during a dash, or press both together; Piton keeps dash speed until landing. Wall-jump: jump while
sliding down a wall or within a few pixels of one; hold dash as well for a dash-wall-jump. Shots go horizontally
(GDD: horizontal-only aim); while wall-sliding Piton fires away from the wall.

The blaster has one heat gauge. Cool shots are pellets with no recoil, up to 3 on screen. In the red band, shots are heavy and piercing and push Piton back about half a tile (a short hop in the air). A shot that would pass the gauge overheats the blaster for about 90 frames: no shooting and no recoil. Vent (U) dumps heat; inside the highlighted window just before overheating it also fires a short-range vent blast. Coolant is stored on pickup and used with C. Overclock lasts about 10 seconds. Hot Streak builds on kills and is lost on a hit.

In the climb, held fire waits through the cooling delay before the shot that would overheat. At default tuning that's 12 ticks (200 ms) to press Vent when **VENT NOW** appears. A fresh Shoot press still commits as soon as the normal cooldown allows. The gym keeps its original timing. **AIR READY** means you can still jump in midair; **AIR USED** clears on landing.

Normal launches resume the last climb. The single `user://climb-v1.rpl` slot is replaced atomically every 120 ticks, on pause and on clean exit. It replays the input history and verifies the state hash before continuing, including in midair or mid-fight. Save cost and resume time grow with run length. Returning outside camp or midair starts paused, as does losing focus during live play. Press Esc or Start to continue. Old saves verify with their original timing before switching to the new held-fire window. Incompatible saves are preserved and trigger practice mode. Gym, replay playback, `--room`, `--tuning`, `--default-tuning`, F5 and F9 are practice/debug paths and don't overwrite progress. Relaunch normally to resume. Combat practice pauses on respawn to prevent unattended repeat deaths. The debug overlay starts hidden.

Debug keys:

| Key | Action |
| --- | --- |
| F1 | Tuning panel (sliders; changes are recorded into the replay) |
| F2 | Debug overlay (state, position, velocity, HP, input) and the controls line |
| F3 | Hitbox view: collision box (blue), hurtbox (green), enemy hurtboxes (yellow) and hitboxes (red), shots, spike hazard boxes |
| F5 / Back | Restart the current room start |
| F9 | Restart at the next room start (climb: camp, junction, precision, combat, boss gate, catch) |
| F6 | Save the current run as a replay (to `user://replays`) |
| F7 | Play the last saved replay |

## The climb

The default level is one vertical map. The camera previews adjoining vertical rooms as Piton approaches a boundary. Missing a jump can drop you into the room below. Falls deal no damage.

1. **Base Camp**: the start belay and a short zig-zag up into the spine.
2. **Spine**: cross each wide catch deck to reach the next offset shelf. The marked channel to the right drops all the way to camp.
3. **Junction**: light the left belay, dash-jump across the hole and collect the twin chevrons. Jump again in midair once before landing. Wall kicks and hot-shot air hops don't spend this jump. Cross the high bridge to enter the spur.
4. **Precision**: climb the ledges past Overclock, then dash-jump across six tiles to the lit landing. A double jump can recover a short launch. The shaft preview shows the distance down to Catch.
5. **Combat**: the entrance seals behind you. Shoot the walker and turret, then jump to line up shots on the flyer. Clear both waves to open the climb. Coolant is on the left.
6. **Boss gate**: rest at the belay; walk left to engage Ramjaw. Jump the plow, dash past the leap and leave the highlighted car lane. Climb the wreck to dodge. Victory unlocks Plow Charge and raises a deck in this same arena. If you missed the jump cache there's a spare on the floor. Double-jump onto the deck, select Plow, face left and fire to smash the scrap and reach the beacon. Plow is armoured and spends all available heat for extra damage. The arena remains playable.
7. **Catch**: the bottom of the costly pitch, with the slope strip, and a walk back to camp.

Climb belays light on touch and go dark as soon as Piton's feet drop below them. Death returns you to the highest lit belay with full HP and resets enemies and temporary supplies. There are no lives and no game over. Overclock, Coolant and Hot Streak are lost on death or when you fall below the belay where they were gained. Double jump, Plow, the boss clear and beacon progress persist.

## The gym

`--level gym` loads the M0 movement gym: one map of five rooms. The camera locks to the room Piton is in and scrolls between rooms.

1. **Run and jump**: steps of 1, 2 and 3 tiles (a full jump clears 3), a 3-tile spike pit (run-jump), a 6-tile spike
   pit (dash-jump), and one-way girders.
2. **Wall shaft**: two screens tall. Wall-jump up the pillar and the right wall to reach the combat floor.
3. **Combat**: a **walker** (crouches and flashes, then lunges), a **turret** (barrel glows, then fires a slow
   bullet) and a **sine flyer** (hovers and flashes over you, then drops a bomb). An Overclock chip and a Coolant canister sit on the floor. A belay before the boss gate.
4. **Boss arena**: the **Test Ram**, 32 HP, with three telegraphed attacks it cycles through:
   - Ram charge: rears back with the blade raised, then charges along the floor. Jump over it; it is stunned briefly on hitting a wall.
   - Hop: crouches, then leaps to where you stood. Dash out of the landing zone. From half HP its landing sends out shockwaves.
   - Scrap volley: raises its cannon, then fires 3 shots alternating low and high (5 shots below a quarter HP).
   It gets faster below half HP and rests less below a quarter. Every hit gives it a short flash in which it shrugs
   off shots, so the fight lasts long enough to learn the pattern.
5. **Fall-back**: under the combat room. Falling in costs time, not progress. It also has the slope strip: a
   45 degree hill with a plateau, a 22.5 degree way down, a V valley and a small 22.5 degree hill.

Slopes are floors only, backed by solid rock. Piton keeps the same horizontal speed on them (running, dashing and
dash-jumping), stays on the ground going down them without hopping, steps onto flat ground at either end without a
bump, and can stand, jump and land anywhere on them. Shots stop at the slope surface. Walkers treat a slope as a
ledge, so enemies stay on flat ground.

Fairness rules from the GDD are built in: every enemy attack has a telegraph of at least 20 frames and every boss
attack at least 30 (the tuning panel cannot go lower); enemies only act while Piton is in their room; re-entering a
room resets it; spikes are bright red and white and their hazard box is smaller than the art.

## Tuning

Every feel value is an integer in `src/Redline.Sim/Tuning.cs`, and the F1 panel lists them all with a description.
Speeds are in 1/256 px per frame (256 = 1 px/f = 60 px/s), durations in frames at 60 Hz. The main knobs:

| Knob | Default | What it does |
| --- | --- | --- |
| `RunSpeed` | 384 (1.5 px/f) | Run speed; instant start and stop |
| `Gravity` | 64 | Fall acceleration per frame |
| `JumpSpeed` | 1248 (4.9 px/f) | Take-off speed; a full jump rises about 50 px (3 tiles) |
| `JumpCutSpeed` | 256 | Upward speed cap when jump is released (variable height) |
| `MaxFallSpeed` | 1408 (5.5 px/f) | Terminal fall speed |
| `CoyoteFrames` / `JumpBufferFrames` | 5 / 6 | Late and early jump forgiveness |
| `DashSpeed` / `DashFrames` | 888 (3.5 px/f) / 30 | Dash speed (kept through a dash-jump) and longest dash |
| `DashReleaseEnds` | 1 | Releasing dash ends it (tap for a short dash) |
| `WallStickFrames` / `WallSlideSpeed` | 4 / 469 | Pause on catching a wall, then slide speed |
| `WallJumpSpeed` / `WallKickFrames` | 1248 / 7 | Wall-jump height and how long the kick away from the wall locks steering |
| `WallJumpReachPx` | 3 | How close to a wall a jump counts as a wall-jump |
| `MaxHp` | 8 | HP pips |
| `KnockbackSpeed` / `KnockbackFrames` / `InvulnFrames` | 307 / 20 / 75 | Hit reaction |
| `ShotSpeed` / `ShotMaxOnScreen` / `ShotCooldown` | 1536 (6 px/f) / 3 / 4 | Cool pellet |
| `HeatPerShot` / `RedBandStart` / `PerfectVentStart` / `HeatMax` | 32 / 160 / 224 / 256 | Heat per shot, red band, perfect-vent window, overheat |
| `CoolDelay` / `CoolPerTick` / `OverheatFrames` | 12 / 2 / 90 | Cooling delay, cooling rate, lockout |
| `RecoilPx` / `RecoilHopSpeed` | 8 / 384 | Ground recoil (half a tile) and the air hop |
| `OverclockFrames` | 600 | Overclock duration (about 10 s) |
| `WalkerTelegraph` / `TurretTelegraph` / `FlyerTelegraph` | 24 / 30 / 24 | Enemy wind-ups (minimum 20) |
| `BossTelegraph` / `BossRecover` / `BossInvulnFrames` / `BossHp` | 36 / 40 / 12 / 32 | Boss wind-up (minimum 30), rest, hit flash, HP |

"Save as my defaults" in the panel writes `user://tuning.cfg`, which is loaded on the next start unless you pass
`--default-tuning`. Tuning changes during a run are stored in its replay, so replays stay exact.

## The blaster and adding a weapon mechanic

The default weapon is the Redline heat blaster (GDD 10.1). There is no hold-to-charge. Every weapon shares one heat
gauge on `Arsenal.Heat`. Weapons implement `IWeapon` in `src/Redline.Sim/Weapons.cs`:

```csharp
public interface IWeapon
{
    int Id { get; }
    string Name { get; }
    int Meter { get; }                 // 0..256 for a HUD meter (charge, heat, ammo), or -1
    void Reset();
    void Tick(World world, Player player, Trigger trigger, bool canFire);
    void AddTo(ref StateHasher h);     // hash all weapon state so replays stay exact
}
```

`Trigger` gives the shoot button's held, pressed and released state plus how many frames it has been held, so a
hold, release, tap-rhythm or meter mechanic needs no new input plumbing. A weapon spawns `Projectile`s (team, size,
speed, damage, pierce, gravity) into the world. To try a mechanic, add a class and list it in `Arsenal.Default()`.
Q/E switch between weapons, and the HUD shows the name and meter. `CombatTests.ANewWeaponPlugsInThroughTheInterface`
adds a release-to-fire test weapon this way.

## How it is built

- `src/Redline.Sim`: the simulation, a plain .NET library with no Godot dependency. Positions are 1/256 px
  integers; there is no floating point anywhere in it (a test checks this), so results are bit-exact on every
  platform. 60 ticks per second, one tick per displayed frame. Collision is swept per axis against the 16 px tile grid
  (solid, one-way, spike).
- `game/`: the Godot project. It only reads the simulation state and draws it. The game is drawn at 640 x 360 into
  a SubViewport, then shown at the largest whole-number scale that fits the window (2x at 1280 x 720 and on Steam
  Deck, 3x at 1920 x 1080, 6x at 4K), centred with black bars, nearest-neighbour, with positions snapped to whole
  pixels and no interpolation. The SubViewport lets the debug overlay and tuning panel draw at full window resolution so they stay readable.
- `tools/Redline.Cli`: the `redline` command-line tool.
- `tests/Redline.Sim.Tests`: xUnit tests for movement frame data, combat, fairness rules, determinism and replays.
- `replays/`: recorded replays checked by the tests and CI, with the input scripts they were made from in
  `replays/scripts/`.

Infrastructure copied from the closed Wheel-bot prototype (PR #1, pinned commit `3a4647b6…`) and adapted: the replay
format, harness and recorder, the state hasher, the tuning panel, the debug overlay, the headless verifier, the input
self-test, the CLI, the tests layout and CI. None of the Wheel-bot physics was kept.

## Replays, tests and the CLI

```bash
dotnet test tests/Redline.Sim.Tests                         # unit tests and replay regression
dotnet run --project tools/Redline.Cli -- verify replays/*.rpl
dotnet run --project tools/Redline.Cli -- run replays/scripts/movement-tour.txt --trace 30
dotnet run --project tools/Redline.Cli -- record replays/scripts/combat-run.txt replays/combat-run.rpl
dotnet run --project tools/Redline.Cli -- bot-climb replays/climb-ascent.rpl  # camp through Ramjaw to beacon
dotnet run --project tools/Redline.Cli -- bot-boss replays/boss-fight.rpl --level gym
dotnet run --project tools/Redline.Cli -- map                                # the climb as ASCII; `map gym` for the gym
godot --headless --path game -- --verify-replays ../replays                  # same check inside Godot
godot --headless --path game -- --input-selftest                             # keyboard and gamepad bindings
```

A replay (`.rpl`) is a short text file: level, optional start position, the starting tuning, tuning changes, the
run-length-encoded buttons of every frame, and the expected final state including a hash of the whole simulation.
Input scripts (`replays/scripts/*.txt`) list `<tick> <buttons>` lines (`L R U D J X S Q E V C`, `-` for none). `U` is up; vent is `V` and coolant is `C`. After an
intended change to the simulation, rebake the expectations with `redline rebake replays/*.rpl` (and re-run
`bot-boss` if the boss changed) and review the diff.

CI runs the tests and the CLI check on Linux and Windows (the same replays must give the same hashes on both), then
builds the Godot project, imports it, and runs the in-engine replay check and the input self-test headless.

## Measuring input latency

`--input-selftest` checks synthetic keyboard and controller events through the Godot bindings and verifies that jump, dash and shot start on the first sampled simulation tick. It does **not** measure physical input, display or compositor latency.

For a hardware measurement, record the device, OS, build, display refresh rate, VSync, controller connection and frame rate. Film a switch-contact LED and the player together at ≥240 fps. From rest in camp, press Jump, Dash and Fire separately with cooldowns cleared. Count camera frames from LED onset to the first visible movement or muzzle flash. Convert with `1000 × frames / camera fps` ms, and divide by 16.67 ms for 60 Hz frames. Repeat at varied points in the display cycle (at least 30 trials per button and device); report median, p95 and camera-frame uncertainty separately for keyboard and controller. No hardware result is claimed here.

## M0 status

| GDD M0 item | Status |
| --- | --- |
| Fresh project, reusable infrastructure copied from the pinned PR #1 commit | Done |
| Fixed-point 60 Hz simulation | Done |
| Run, jump, dash, dash-jump, wall-slide, wall-jump | Done |
| Redline heat blaster, shared heat gauge, red-band recoil | Done. Carry challenges and biome heat modifiers are design-only for now |
| Tile collision | Done: solid, one-way, spike, and 45 and 22.5 degree slopes |
| Room camera | Done |
| Pixel-perfect 640 x 360 integer-scaled view | Done |
| Greybox movement gym with placeholder pixel sprites | Done |
| 3 test enemies (walker, turret, sine flyer), one test boss pattern | Done |
| Live tuning panel, hitbox debug view | Done |
| Exit: one-frame input latency verified | Done in the simulation: tests check that jump, dash and shot react on the same tick the button is first seen. Not yet measured end to end on hardware |
| Exit: replays bit-exact on Linux and Windows | Checked by CI on both |
| Exit: testers call the controls tight | Needs playtesters |
| Exit: title cleared or replaced | Not started (trademark and Steam name search) |

This remains a prototype, not the Steam demo. Music, narration, air dash and further levels are not included.
