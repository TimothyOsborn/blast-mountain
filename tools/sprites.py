"""Validate native pixel sheets, or split/join them for single-frame editing."""

import argparse
import hashlib
from pathlib import Path

from PIL import Image

TOOLS = Path(__file__).resolve().parent
ART = TOOLS.parent / "game" / "art"
# Cell width and height, columns, rows. Column order matches PixelArt.cs.
SHEETS = {
    "piton": (24, 32, 12, 2),
    "ramjaw": (56, 40, 5, 1),
    "walker": (24, 20, 4, 1),
    "flyer": (22, 16, 2, 1),
    "turret": (20, 18, 2, 1),
    "belay": (16, 42, 2, 1),
    "tiles": (16, 16, 8, 1),
    "basalt": (16, 16, 8, 6),
    "sky": (640, 360, 1, 1),
    "peaks": (1280, 360, 1, 1),
    "foundry": (1280, 448, 1, 1),
}
PALETTE = {
    tuple(map(int, line.split()[:3]))
    for line in (TOOLS / "alpine.gpl").read_text().splitlines()
    if line.strip() and line.strip()[0].isdigit()
}


def cells(name):
    w, h, columns, rows = SHEETS[name]
    for row in range(rows):
        for col in range(columns):
            yield f"{name}-{row}-{col:02}.png", (col * w, row * h, (col + 1) * w, (row + 1) * h)


def check(frame, label):
    if not frame.getbbox():
        raise SystemExit(f"{label}: empty frame")
    for _, (r, g, b, a) in frame.getcolors(frame.width * frame.height):
        if a not in (0, 255):
            raise SystemExit(f"{label}: partial alpha {a}")
        if a and (r, g, b) not in PALETTE:
            raise SystemExit(f"{label}: unknown colour #{r:02x}{g:02x}{b:02x}")


def read(path, size):
    with Image.open(path) as img:
        if img.format != "PNG" or img.size != size or img.n_frames != 1:
            raise SystemExit(f"{path}: expected one {size} PNG, got {img.size}")
        return img.convert("RGBA")


def process(name, action, folder):
    w, h, columns, rows = SHEETS[name]
    size = w * columns, h * rows
    path = ART / f"{name}.png"
    sheet = Image.new("RGBA", size) if action == "join" else read(path, size)
    for label, bounds in cells(name):
        frame = read(folder / label, (w, h)) if action == "join" else sheet.crop(bounds)
        check(frame, label)
        if action == "split":
            folder.mkdir(parents=True, exist_ok=True)
            frame.save(folder / label)
        elif action == "join":
            sheet.paste(frame, bounds)
    if action == "join":
        sheet.save(path)
    print(f"{hashlib.sha256(path.read_bytes()).hexdigest()}  game/art/{path.name}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="action", required=True)
    commands.add_parser("lint")
    for command in ("split", "join"):
        sub = commands.add_parser(command)
        sub.add_argument("name", choices=SHEETS)
        sub.add_argument("folder", type=Path)
    args = parser.parse_args()
    if args.action == "lint":
        expected = {ART / f"{name}.png" for name in SHEETS}
        mismatch = set(ART.rglob("*.png")) ^ expected
        if mismatch:
            raise SystemExit(f"Unknown or missing sheets: {sorted(mismatch)}")
        for name in SHEETS:
            process(name, args.action, None)
    else:
        process(args.name, args.action, args.folder)
