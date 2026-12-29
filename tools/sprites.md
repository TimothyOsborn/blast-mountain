# Cinder Pass — native pixel sheets

`game/art/*.png` are the editable sources. Original AI-generated art for this project:
GPT-6.3 Astra designed the pixel clusters, poses and scenery directly on the native grid
using Python/Pillow drawing primitives. No external artwork, paid generators, training
or runtime AI. The PNGs, not a generator, are authoritative. For future imports record
the author/tool, source, permitted use and edits here; `lint` prints the source hashes
in CI so each build's files can be matched to Git history.

From the repository root, with Python 3 and Pillow (`python3 -m pip install Pillow==13.0.0` in a venv):

```sh
python3 tools/sprites.py split piton /tmp/piton
# Edit the individual PNGs with a 1 px pencil; import tools/alpine.gpl into GIMP.
python3 tools/sprites.py join piton /tmp/piton
python3 tools/sprites.py lint
godot --headless --path game --import
godot --path game -- --room 4 --no-overlay
```

Alternatively edit the whole sheet in Aseprite or another pixel editor. Export
untrimmed, no padding, no antialiasing, 100% scale. `join` replaces the sheet only
after validating every cell. Keep the lossless `.import` files. Lint checks exact
dimensions, one image per sheet, nonempty cells, opaque or transparent pixels and
the visible RGB palette. It cannot distinguish intentional colour blocks from
upscaled details inside a correctly sized frame. Inspect the silhouette at 1× and
check wall contact, muzzle, damage flash and feet against the in-game debug boxes.

- Piton: 24×32, foot anchor (12,32), facing right. Rows 0/1 = carried/firing.
  Columns: idle ×2, run ×4, jump, fall, dash, wall slide, wall kick, hurt.
  Keep the shooting barrel at y=14 (dash 19). Move `VisorOffset` with the head.
- Ramjaw: 56×40. Ready, ram, hop, volley, stunned. Walker: 24×20, steps ×2,
  windup, lunge. Turret: 20×18, idle/windup. Flyer: 22×16, rotor ×2.
  Godot adds a dark exterior contour and derives mirrored and flash variants.
- Belay: 16×42, unlit/lit. Tiles: 16×16, spikes (danger starts at row 6),
  four one-way girders, three steel lips. Basalt repeats over 8×6 cells.
  Sky is screen-space; peaks and foundry scroll independently.

The sheet contract lives in `sprites.py` and `PixelArt.cs`. Sprite dimensions
are visual only; collision, state transitions and timing are not imported.
Procedural effects, text and runtime tints are outside the PNG palette check.
