"""Draws the README's docs/<character>.gif files from the app's own sprites. Usage: python tools/make_preview.py"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).parent.parent
SIZE = 96
FRAMES = 40

# character -> looks; a second look is shown walking, in place of the nap
CHARACTERS = {"odin": ["horned-helmet", "wizard-hat"], "baby-dragon": [""], "ninja": [""]}


def strip(character, look, name):
    folder = ROOT / "src/Barfolk/assets/characters" / character / "sprites"
    file = folder / look / f"{name}_west.png"
    im = Image.open(file if file.exists() else folder / f"{name}_west.png").convert("RGBA")
    return [im.crop((x, 0, x + SIZE, SIZE)) for x in range(0, im.width, SIZE)]


def draw(character, looks):
    def get(name, look=looks[0]):
        return strip(character, look, name)

    columns = [
        get("idle") * 2 + get("sit") + get("sit")[-1:] * 15,
        get("walk") * 5,
        get("run") * 5,
        get("idle") + get("transform") + (get("fly") * 4)[:19],
        get("sleep") + get("sleep")[-1:] * 31 if len(looks) == 1 else get("walk", looks[1]) * 5,
    ]
    frames = []
    for i in range(FRAMES):
        frame = Image.new("RGBA", (SIZE * len(columns), SIZE), (38, 44, 58, 255))
        for x, column in enumerate(columns):
            frame.alpha_composite(column[i % len(column)], (x * SIZE, 0))
        frames.append(frame.resize((frame.width * 2, frame.height * 2), Image.Resampling.NEAREST).convert("P", palette=Image.Palette.ADAPTIVE, colors=128))
    frames[0].save(ROOT / "docs" / f"{character}.gif", save_all=True, append_images=frames[1:], duration=100, loop=0)


for name, looks in CHARACTERS.items():
    draw(name, looks)
