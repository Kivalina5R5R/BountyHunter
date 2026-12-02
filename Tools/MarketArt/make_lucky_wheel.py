# Draws the lucky wheel with its three results (Balance Note v3 took MORE THIEVES! off it) in the look
# of the four-result one: flat segments with a darker facet by the hub, rough dark dividers, a brass
# hub, and each result's own icon (Assets/ART/Market/LuckyIcon*.png) reaching past the rim, upright when
# its segment is at the top. Clockwise from the top: the police cars moving, stun guns, more hiding spots
# (LuckyWheel's segments).
# Usage: python make_lucky_wheel.py <Assets/ART/Market>
import math
import random
import sys
from PIL import Image, ImageDraw

art = sys.argv[1]
SIZE = 768
BIG = SIZE * 4
CENTRE = BIG / 2
# The disc's rim is this far out (LuckyWheelSpin.RimVsWheel).
RADIUS = CENTRE * 0.89
INK = (31, 15, 3, 255)
# Icon, segment colour, its facet's darker colour, the icon's longest side (against the picture's) and
# how far out its middle sits (against the rim). The sizes are set one by one so the things themselves
# look equally big, at least as big as on the four-result wheel: the car's arrows stick out beside
# it, so one longest side for all would leave the car small.
SEGMENTS = [
    ("LuckyIconCarsMove", (87, 236, 179, 255), (5, 195, 122, 255), 0.52, 0.68),
    ("LuckyIconStunGuns", (248, 90, 111, 255), (213, 56, 77, 255), 0.455, 0.65),
    ("LuckyIconMoreHiding", (194, 179, 73, 255), (164, 150, 53, 255), 0.395, 0.66),
]


def at(degrees, reach):
    # Degrees clockwise from the top.
    angle = math.radians(degrees)
    return CENTRE + math.sin(angle) * reach, CENTRE - math.cos(angle) * reach


random.seed(7)
wheel = Image.new("RGBA", (BIG, BIG), (0, 0, 0, 0))
draw = ImageDraw.Draw(wheel)
step = 360 / len(SEGMENTS)
draw.ellipse((CENTRE - RADIUS, CENTRE - RADIUS, CENTRE + RADIUS, CENTRE + RADIUS), fill=INK)
face = RADIUS - BIG * 0.009
for i, (_, colour, facet, _, _) in enumerate(SEGMENTS):
    middle = i * step
    draw.pieslice((CENTRE - face, CENTRE - face, CENTRE + face, CENTRE + face), middle - step / 2 - 90, middle + step / 2 - 90, fill=colour)
    # A jagged darker patch fanning out from the hub.
    points = [(CENTRE, CENTRE)]
    for k, reach in enumerate((0.60, 0.40, 0.47, 0.36, 0.45, 0.38, 0.63)):
        points.append(at(middle - step / 2 + step * k / 6, RADIUS * reach))
    draw.polygon(points, fill=facet)

for i in range(len(SEGMENTS)):
    edge = i * step + step / 2
    # The divider, uneven in width along its length.
    left, right = [], []
    for k in range(9):
        reach = RADIUS * k / 8
        angle = math.radians(edge)
        x, y = at(edge, reach)
        across = (math.cos(angle), math.sin(angle))
        for side, sign in ((left, -1), (right, 1)):
            half = BIG * random.uniform(0.0075, 0.0125)
            side.append((x + across[0] * half * sign, y + across[1] * half * sign))
    draw.polygon(left + right[::-1], fill=INK)
    # A chip out of the rim a little further round.
    chip = edge + 22
    draw.polygon([at(chip - 1.6, RADIUS), at(chip + 1.6, RADIUS), at(chip + 0.3, RADIUS * 0.87)], fill=INK)

for reach, colour in ((0.196, INK), (0.150, (182, 161, 110, 255))):
    r = RADIUS * reach
    draw.ellipse((CENTRE - r, CENTRE - r, CENTRE + r, CENTRE + r), fill=colour)

for i, (name, _, _, longest, reach) in enumerate(SEGMENTS):
    icon = Image.open(f"{art}/{name}.png").convert("RGBA")
    scale = BIG * longest / max(icon.size)
    icon = icon.resize((round(icon.width * scale), round(icon.height * scale)), Image.LANCZOS).rotate(-i * step, Image.BICUBIC, expand=True)
    x, y = at(i * step, RADIUS * reach)
    wheel.alpha_composite(icon, (round(x - icon.width / 2), round(y - icon.height / 2)))

wheel.resize((SIZE, SIZE), Image.LANCZOS).save(f"{art}/LuckyWheel.png")
