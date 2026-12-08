# Refits the newer character-select cards (tightly cropped, straight, 53-58 px per unit) to the
# original cards' format: a 1024 px square canvas at 100 px per unit, the art scaled so its ID card is
# about as wide as the originals' and the whole card tilted a little, centred. Reads the untouched
# art from originals/ next to this script and writes into Assets/ART/Player (PNG and its
# spritePixelsToUnits), so it can be rerun with other numbers.
# Usage: python refit_cards.py <project root>
import re
import sys
from pathlib import Path

from PIL import Image

CANVAS = 1024
PIXELS_PER_UNIT = 100
# How wide the whole picture ends up on the canvas (the originals' ID cards are about 640 px).
WIDTH = 700
# Tilt in degrees, counter-clockwise positive, picked so neighbouring cards lean differently.
TILTS = {"Wink": -9, "Max": 7, "Nugget": 14, "Dump": 10}


def main():
    root = Path(sys.argv[1])
    originals = Path(__file__).parent / "originals"
    for name, tilt in TILTS.items():
        art = Image.open(originals / f"{name}.png").convert("RGBA")
        scale = WIDTH / art.width
        art = art.resize((round(art.width * scale), round(art.height * scale)), Image.LANCZOS)
        art = art.rotate(tilt, resample=Image.BICUBIC, expand=True)
        canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
        canvas.alpha_composite(art, ((CANVAS - art.width) // 2, (CANVAS - art.height) // 2))
        out = root / "Assets/ART/Player" / f"{name}.png"
        canvas.save(out, optimize=True)

        meta_path = out.with_name(out.name + ".meta")
        meta = (originals / f"{name}.png.meta").read_text(encoding="utf-8")
        meta = re.sub(r"spritePixelsToUnits: [0-9.]+", f"spritePixelsToUnits: {PIXELS_PER_UNIT}", meta)
        meta_path.write_text(meta, encoding="utf-8", newline="\n")
        print(f"{name}: tilt {tilt}, art {art.size} on {CANVAS}px at {PIXELS_PER_UNIT} ppu")


if __name__ == "__main__":
    main()
