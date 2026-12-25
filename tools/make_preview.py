"""Draws docs/odin.gif for the README from the app's own sprites. Usage: python tools/make_preview.py"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).parent.parent
SIZE = 96


def strip(name):
    im = Image.open(ROOT / "src/Barfolk/assets/characters/odin/sprites" / f"{name}_west.png")
    return [im.crop((x, 0, x + SIZE, SIZE)) for x in range(0, im.width, SIZE)]


helmet = lambda name: strip(f"horned-helmet/{name}")
sit = helmet("sit")
columns = [
    helmet("idle") * 2 + sit + sit[-1:] * 15,
    helmet("walk") * 5,
    helmet("run") * 5,
    helmet("idle") + strip("horned-helmet/transform") + (strip("fly") * 3)[:19],
    strip("wizard-hat/walk") * 5,
]
frames = []
for i in range(40):
    frame = Image.new("RGBA", (SIZE * len(columns), SIZE), (38, 44, 58, 255))
    for x, column in enumerate(columns):
        frame.alpha_composite(column[i % len(column)], (x * SIZE, 0))
    frames.append(frame.resize((frame.width * 2, frame.height * 2), Image.Resampling.NEAREST).convert("P", palette=Image.Palette.ADAPTIVE, colors=128))
frames[0].save(ROOT / "docs/odin.gif", save_all=True, append_images=frames[1:], duration=100, loop=0)
