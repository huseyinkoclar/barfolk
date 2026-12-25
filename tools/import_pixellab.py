"""Turns the PixelLab "ZIP (all frames)" exports in art/ into the sprite strips Barfolk uses.

Usage: python tools/import_pixellab.py [character...]      (all of them when none is given)

Only the west-facing frames are used; the app mirrors them for east.
PixelLab centres its canvases, so centring keeps every animation of a character aligned.
"""
import io
import re
import sys
import zipfile
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).parent.parent
CANVAS = 96

# Frame 0 of a described animation is the plain standing pose, so loops leave it out.
LOOP, ONCE, TEMPLATE, LONG = range(1, 9), range(0, 9), range(0, 8), range(0, 13)

# exports: files in art/
# states:  PixelLab state -> look folder; animations of any other character in the exports are shared by all looks
# strips:  start of the PixelLab animation name -> (strip name, frames to use)
# glide:   which frame of the "fly" strip has the wings held out
CHARACTERS = {
    "odin": {
        "exports": ["odin", "raven"],
        "states": {"Idle": "wizard-hat", "replace_the_wizard_h": "horned-helmet"},
        "strips": {
            "standing_idle": ("idle", LOOP),
            "walking_calmly": ("walk", LOOP),
            "running_fast": ("run", LOOP),
            "talking_and": ("talk", LOOP),
            "sitting_down_on_the_ground_and_staying": ("sit", ONCE),
            "sitting_down_on_the_ground_and_falling": ("sleep", ONCE),
            "startled": ("surprised", LOOP),
            "angry": ("angry", LOOP),
            "laughing": ("happy", LOOP),
            "hanging": ("held", LOOP),
            "magical_shapeshift": ("transform", LONG),
            "flying_forward": ("fly", [5, 6, 7, 8, 1, 2, 3, 4]),  # starts where "transform" ends
        },
        "glide": 1,
    },
    "ninja": {
        "exports": ["ninja", "bat"],
        "strips": {
            "standing_idle": ("idle", LOOP),
            "Walking": ("walk", TEMPLATE),
            "Running": ("run", TEMPLATE),
            "talking": ("talk", LOOP),
            "sitting_down_cross-legged": ("sit", ONCE),
            "sitting_down_on_the_ground_and_falling": ("sleep", ONCE),
            "startled": ("surprised", LOOP),
            "angry": ("angry", LOOP),
            "chuckling": ("happy", LOOP),
            "hanging": ("held", LOOP),
            "throws_a_smoke_bomb": ("transform", LONG),
            "flying_forward": ("fly", range(3, 9)),
        },
        "glide": 1,
    },
    "baby-dragon": {
        "exports": ["baby-dragon"],
        "strips": {
            "standing_idle": ("idle", LOOP),
            "Walking": ("walk", TEMPLATE),
            "Running": ("run", TEMPLATE),
            "talking": ("talk", LOOP),
            "baby_dragon_slowly_bends": ("sit", ONCE),
            "sleepy_baby_dragon": ("sleep", ONCE),
            "startled": ("surprised", LOOP),
            "throwing_a_little_tantrum": ("angry", LOOP),
            "giggling": ("happy", LOOP),
            "hanging": ("held", LOOP),
            "baby_dragon_crouches": ("transform", LONG),
            "flying_forward": ("fly", LOOP),
        },
        "glide": 0,
    },
}


def lighten(im):
    """Feathers become blue-grey; the black outline and the bright sparks stay as they are."""
    im.putdata([
        (min(255, int(r * 1.75)), min(255, int(g * 1.85)), min(255, int(b * 1.9)), a) if 20 < max(r, g, b) < 130 else (r, g, b, a)
        for r, g, b, a in im.getdata()
    ])
    return im


def without_sparks(im):
    """Drops the light blue pixels, then everything that isn't connected to the biggest shape."""
    im.putdata([(0, 0, 0, 0) if g > 150 and b > 180 and r < g - 25 else (r, g, b, a) for r, g, b, a in im.getdata()])
    px, seen, best = im.load(), set(), []
    for start in ((x, y) for y in range(im.height) for x in range(im.width)):
        if start in seen or not px[start][3]:
            continue
        piece, todo = [], [start]
        seen.add(start)
        while todo:
            x, y = todo.pop()
            piece.append((x, y))
            for near in ((x + i, y + j) for i in (-1, 0, 1) for j in (-1, 0, 1)):
                if 0 <= near[0] < im.width and 0 <= near[1] < im.height and near not in seen and px[near][3]:
                    seen.add(near)
                    todo.append(near)
        best = max(best, piece, key=len)
    out = Image.new("RGBA", im.size)
    for p in best:
        out.putpixel(p, px[p])
    return out


# (character, strip) -> (frames, fix)
FIXES = {
    # the raven as drawn is too dark to see on a dark desktop
    ("odin", "fly"): (range(1, 9), lighten),
    ("odin", "transform"): (range(10, 13), lighten),
    # PixelLab gave the bat blue sparks
    ("ninja", "fly"): (range(3, 9), without_sparks),
}


def centred(im):
    out = Image.new("RGBA", (CANVAS, CANVAS))
    out.paste(im, ((CANVAS - im.width) // 2, (CANVAS - im.height) // 2))
    return out


def convert(character):
    config = CHARACTERS[character]
    out = ROOT / "src/Barfolk/assets/characters" / character / "sprites"
    for export in config["exports"]:
        with zipfile.ZipFile(ROOT / "art" / f"{export}-pixellab.zip") as z:
            groups = {}
            for name in z.namelist():
                m = re.search(r"(?:([^/]+)/)?animations/([^/]+)/west/[^/]*?(\d+)\.png$", name)
                if m:
                    groups.setdefault((m[1], m[2]), {})[int(m[3])] = name
            for (state, animation), files in sorted(groups.items(), key=str):
                match = next((v for k, v in config["strips"].items() if animation.startswith(k)), None)
                if not match:
                    print("skipped, not in strips:", character, state, animation)
                    continue
                strip_name, frames = match
                folder = out if strip_name == "fly" else out / config.get("states", {}).get(state, "")
                folder.mkdir(parents=True, exist_ok=True)
                ordered = [files[i] for i in sorted(files)]
                to_fix, fix = FIXES.get((character, strip_name), ((), None))
                strip = Image.new("RGBA", (CANVAS * len(frames), CANVAS))
                for i, f in enumerate(frames):
                    im = Image.open(io.BytesIO(z.read(ordered[f]))).convert("RGBA")
                    strip.paste(centred(fix(im) if f in to_fix else im), (i * CANVAS, 0))
                strip.save(folder / f"{strip_name}_west.png", optimize=True)
                print(character, folder.name, strip_name, len(frames), "frames")
                if strip_name == "fly":  # the same art, held, is the glide
                    x = config["glide"] * CANVAS
                    strip.crop((x, 0, x + CANVAS, CANVAS)).save(out / "glide_west.png", optimize=True)


if __name__ == "__main__":
    for name in sys.argv[1:] or CHARACTERS:
        convert(name)
