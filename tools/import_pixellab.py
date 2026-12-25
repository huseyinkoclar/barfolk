"""Turns PixelLab "ZIP (all frames)" exports into the sprite strips Barfolk uses.

Usage: python tools/import_pixellab.py src/Barfolk/assets/characters/odin/sprites art/odin-pixellab.zip art/raven-pixellab.zip

Only the west-facing frames are used; the app mirrors them for east. Facing west, the spear is
in front of him in every frame, while in the east views it disappears behind his body.
"""
import io
import re
import sys
import zipfile
from pathlib import Path

from PIL import Image

CANVAS = 96

# PixelLab state -> look folder. Animations of characters without these states (the raven) are shared.
LOOKS = {
    "Idle": "wizard-hat",
    "replace_the_wizard_h": "horned-helmet",
}

# start of the PixelLab animation name -> (strip name, frames to use)
# Frame 0 is always the plain standing pose, so loops leave it out.
ANIMATIONS = {
    "standing_idle": ("idle", range(1, 9)),
    "walking_calmly": ("walk", range(1, 9)),
    "running_fast": ("run", range(1, 9)),
    "talking_and": ("talk", range(1, 9)),
    "sitting_down_on_the_ground_and_staying": ("sit", range(0, 9)),
    "sitting_down_on_the_ground_and_falling": ("sleep", range(0, 9)),
    "startled": ("surprised", range(1, 9)),
    "angry": ("angry", range(1, 9)),
    "laughing": ("happy", range(1, 9)),
    "hanging": ("held", range(1, 9)),
    "magical_shapeshift": ("transform", range(0, 13)),
    "flying_forward": ("fly", [5, 6, 7, 8, 1, 2, 3, 4]),  # starts where "transform" ends
}


# frames that show the raven, which is too dark to see on a dark desktop as drawn
RAVEN_FRAMES = {"fly": range(1, 9), "transform": range(10, 13)}


def lighten(im):
    """Feathers become blue-grey; the black outline and the bright sparks stay as they are."""
    im.putdata([
        (min(255, int(r * 1.75)), min(255, int(g * 1.85)), min(255, int(b * 1.9)), a) if 20 < max(r, g, b) < 130 else (r, g, b, a)
        for r, g, b, a in im.getdata()
    ])
    return im


def main():
    out = Path(sys.argv[1])
    for export in sys.argv[2:]:
        with zipfile.ZipFile(export) as z:
            groups = {}
            for name in z.namelist():
                m = re.search(r"(?:([^/]+)/)?animations/([^/]+)/west/[^/]*?(\d+)\.png$", name)
                if m:
                    groups.setdefault((m[1], m[2]), {})[int(m[3])] = name
            for (state, animation), files in sorted(groups.items(), key=str):
                match = next((v for k, v in ANIMATIONS.items() if animation.startswith(k)), None)
                if not match:
                    print("skipped, not in ANIMATIONS:", state, animation)
                    continue
                strip_name, frames = match
                folder = out if strip_name == "fly" else out / LOOKS[state]
                folder.mkdir(exist_ok=True)
                ordered = [files[i] for i in sorted(files)]
                strip = Image.new("RGBA", (CANVAS * len(frames), CANVAS))
                for i, f in enumerate(frames):
                    im = Image.open(io.BytesIO(z.read(ordered[f]))).convert("RGBA")
                    if f in RAVEN_FRAMES.get(strip_name, ()):
                        im = lighten(im)
                    # PixelLab centres its canvases, so centring keeps every animation aligned.
                    strip.alpha_composite(im, (i * CANVAS + (CANVAS - im.width) // 2, (CANVAS - im.height) // 2))
                strip.save(folder / f"{strip_name}_west.png", optimize=True)
                print(folder.name, strip_name, len(frames), "frames")
                if strip_name == "fly":  # wings level: the same art, held, is the glide
                    strip.crop((CANVAS, 0, 2 * CANVAS, CANVAS)).save(out / "glide_west.png", optimize=True)


if __name__ == "__main__":
    main()
