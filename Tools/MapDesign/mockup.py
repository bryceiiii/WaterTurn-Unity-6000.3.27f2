"""Prototype the WaterTurnHub central-hall board layout and preview it with the real cave art.

x -> right, y -> down, (0,0) top-left.
'#' rock wall  '.' dry floor  'o' water (spring, never slides)  'P' player  'E' door
"""
from PIL import Image, ImageDraw, ImageFilter
import os, re

W = H = 17
ART = r"D:\UnityProjects\WaterTurn-Unity-6000.3.27f2\Assets\Resources\Art"
OUT = r"D:\UnityProjects\WaterTurn-Unity-6000.3.27f2\Assets\Screenshots\cave_preview"

grid = [['#'] * W for _ in range(H)]


def fill(x0, y0, x1, y1, ch):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            grid[y][x] = ch


ROOMS = {
    'NW': (1, 1, 4, 4),
    'N':  (6, 1, 10, 4),
    'NE': (12, 1, 15, 4),
    'SW': (1, 12, 4, 15),
    'S':  (6, 12, 10, 15),
    'SE': (12, 12, 15, 15),
}
for box in ROOMS.values():
    fill(*box, '.')

fill(1, 6, 4, 10, 'o')       # west grotto
fill(12, 6, 15, 10, 'o')     # east grotto
fill(6, 6, 10, 10, 'o')      # central chamber
fill(5, 8, 5, 8, 'o')        # west neck
fill(11, 8, 11, 8, 'o')      # east neck
fill(7, 5, 9, 5, 'o')        # north channel
fill(7, 11, 9, 11, 'o')      # south channel
fill(7, 4, 9, 4, 'o')        # north room pool
fill(7, 12, 9, 12, 'o')      # south room pool
for x, y in ((2, 5), (2, 11), (14, 5), (14, 11)):
    grid[y][x] = 'o'         # corner room inlets

DOORS = {'NW': (2, 3), 'NE': (14, 3), 'SW': (2, 13), 'SE': (14, 13), 'N': (8, 2), 'S': (8, 14)}
TRIG = {'NW': (2, 5), 'NE': (14, 5), 'SW': (2, 11), 'SE': (14, 11), 'N': (8, 4), 'S': (8, 12)}
for x, y in DOORS.values():
    grid[y][x] = 'E'
grid[8][8] = 'P'

# ------------------------------------------------------------------ art
def cave(name):
    return Image.open(os.path.join(ART, 'Cave', name + '.png')).convert('RGBA')


TEX = {
    'rock_bg': cave('rock_bg'),
    'stone_ground': cave('stone_ground'),
    'wallpng': cave('wall'),
    'wood': Image.open(os.path.join(ART, 'Water', 'wood.png')).convert('RGBA'),
    'water': Image.open(os.path.join(ART, 'Water', 'water_0.png')).convert('RGBA'),
}

_cache = {}


def sprite(name, idx):
    key = (name, idx)
    if key in _cache:
        return _cache[key]
    img = cave(name)
    meta = open(os.path.join(ART, 'Cave', name + '.png.meta'), encoding='utf-8').read()
    m = re.search(r'name: %s_%d\r?\n\s+rect:\r?\n\s+serializedVersion: 2\r?\n\s+x: ([-0-9.]+)\r?\n\s+y: ([-0-9.]+)\r?\n\s+width: ([-0-9.]+)\r?\n\s+height: ([-0-9.]+)' % (name, idx), meta)
    x, y, w, h = (float(v) for v in m.groups())
    top = img.height - int(y) - int(h)
    out = img.crop((int(x), top, int(x) + int(w), top + int(h)))
    _cache[key] = out
    return out


CELL = 44


def tiled(tex, w, h, ox=0, oy=0):
    """a w*h patch of a repeating texture, offset by (ox,oy) source pixels"""
    out = Image.new('RGBA', (w, h))
    tw, th = tex.size
    sx = -(ox % tw)
    sy = -(oy % th)
    for yy in range(sy, h, th):
        for xx in range(sx, w, tw):
            out.paste(tex, (xx, yy))
    return out


board = Image.new('RGBA', (W * CELL, H * CELL), (10, 8, 10, 255))
# whole-board rock bed
board.paste(tiled(TEX['rock_bg'], W * CELL, H * CELL), (0, 0))


def is_wall(x, y):
    return not (0 <= x < W and 0 <= y < H) or grid[y][x] == '#'


# ---- room floors (one patch per room, so no per-cell patchwork)
FLOOR_TEX = {'NW': 'wood', 'NE': 'wood', 'SW': 'wood', 'SE': 'wood',
             'N': 'stone_ground', 'S': 'stone_ground'}
for name, box in ROOMS.items():
    x0, y0, x1, y1 = box
    pw, ph = (x1 - x0 + 1) * CELL, (y1 - y0 + 1) * CELL
    patch = tiled(TEX[FLOOR_TEX[name]], pw, ph, ox=x0 * 19, oy=y0 * 23)
    board.paste(patch, (x0 * CELL, y0 * CELL))

# ---- water: one seamless patch per connected block, then clip to water cells
water = Image.new('RGBA', board.size, (0, 0, 0, 0))
water_mask = Image.new('L', board.size, 0)
wm = ImageDraw.Draw(water_mask)
for y in range(H):
    for x in range(W):
        if grid[y][x] in 'oP':
            wm.rectangle([x * CELL, y * CELL, x * CELL + CELL - 1, y * CELL + CELL - 1], fill=255)
water.paste(tiled(TEX['water'], W * CELL, H * CELL), (0, 0))
water.putalpha(water_mask)

# glow around the centre + shallow rim light
glow = Image.new('RGBA', board.size, (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([8 * CELL - 120, 8 * CELL - 120, 8 * CELL + 120, 8 * CELL + 120], fill=(130, 250, 255, 70))
glow = glow.filter(ImageFilter.GaussianBlur(24))
water = Image.alpha_composite(water, Image.composite(glow, Image.new('RGBA', board.size, (0, 0, 0, 0)), water_mask))
board = Image.alpha_composite(board, water)

d = ImageDraw.Draw(board)
# ---- 2.5D rock edges over everything
for y in range(H):
    for x in range(W):
        if grid[y][x] != '#':
            continue
        px, py = x * CELL, y * CELL
        if not is_wall(x, y - 1):
            d.rectangle([px, py, px + CELL - 1, py + 7], fill=(126, 66, 48, 255))
            d.rectangle([px, py + 8, px + CELL - 1, py + 11], fill=(56, 24, 18, 210))
        if not is_wall(x, y + 1):
            d.rectangle([px, py + CELL - 11, px + CELL - 1, py + CELL - 1], fill=(18, 7, 7, 255))
            d.rectangle([px, py + CELL - 14, px + CELL - 1, py + CELL - 12], fill=(50, 21, 17, 235))
        if not is_wall(x - 1, y):
            d.rectangle([px, py, px + 5, py + CELL - 1], fill=(44, 19, 15, 180))
        if not is_wall(x + 1, y):
            d.rectangle([px + CELL - 6, py, px + CELL - 1, py + CELL - 1], fill=(44, 19, 15, 180))

# contact shadow inside rooms along walls
for name, box in ROOMS.items():
    for y in range(box[1], box[3] + 1):
        for x in range(box[0], box[2] + 1):
            if grid[y][x] != '.':
                continue
            px, py = x * CELL, y * CELL
            if is_wall(x, y - 1):
                d.rectangle([px, py, px + CELL - 1, py + 6], fill=(0, 0, 0, 80))
            if is_wall(x, y + 1):
                d.rectangle([px, py + CELL - 7, px + CELL - 1, py + CELL - 1], fill=(0, 0, 0, 95))
            if is_wall(x - 1, y):
                d.rectangle([px, py, px + 5, py + CELL - 1], fill=(0, 0, 0, 80))
            if is_wall(x + 1, y):
                d.rectangle([px + CELL - 6, py, px + CELL - 1, py + CELL - 1], fill=(0, 0, 0, 80))


def stamp(key, cells, cx, cy, flip=False, alpha=255):
    img = sprite(*key)
    if flip:
        img = img.transpose(Image.FLIP_LEFT_RIGHT)
    s = cells * CELL / max(img.width, img.height) * 1.35
    im = img.resize((max(1, int(img.width * s)), max(1, int(img.height * s))), Image.NEAREST)
    if alpha < 255:
        im.putalpha(im.split()[3].point(lambda v: v * alpha // 255))
    board.paste(im, (int(cx - im.width / 2), int(cy - im.height / 2)), im)


def cc(x, y):
    return (x + 0.5) * CELL, (y + 0.5) * CELL


# ---- decoration
DECOR = [
    ('props', 2, 1.0, (1, 1), 0, 0, False),
    ('props', 25, 0.62, (3, 1), 0, 0.1, False),
    ('props', 52, 0.5, (1, 3), 0.1, 0.25, True),
    ('props', 1, 0.85, (13, 1), 0, 0, False),
    ('props', 31, 0.62, (15, 2), 0, 0.15, False),
    ('props', 50, 0.5, (12, 3), 0, 0.25, False),
    ('props', 27, 0.95, (1, 13), 0.1, 0, False),
    ('props', 26, 0.55, (3, 15), 0, 0.1, False),
    ('props', 46, 0.5, (4, 14), 0, 0.25, False),
    ('props', 2, 0.95, (15, 14), 0, 0, True),
    ('props', 30, 0.6, (12, 13), 0, 0.15, False),
    ('props', 51, 0.5, (13, 15), 0, 0.25, False),
    ('props', 7, 1.3, (7, 1), 0, 0.1, False),
    ('props', 42, 0.8, (10, 3), 0, 0, False),
    ('props', 8, 1.25, (7, 14), 0, 0.1, False),
    ('props', 28, 0.8, (10, 13), 0, 0.1, False),
    # shore decoration: crystals + mushrooms on the rock around the water
    ('crystals', 2, 1.0, (0, 8), 0.45, 0, False),
    ('crystals', 1, 0.95, (16, 8), -0.45, 0, True),
    ('crystals', 2, 0.9, (6, 0), 0.1, 0.5, False),
    ('crystals', 1, 0.9, (10, 16), 0, -0.5, False),
    ('plants', 4, 0.7, (5, 6), 0.35, 0.2, False),
    ('plants', 5, 0.7, (11, 10), -0.35, -0.2, False),
    ('plants', 7, 0.75, (0, 6), 0.4, 0.2, False),
    ('plants', 8, 0.75, (16, 10), -0.4, -0.2, False),
    ('plants', 6, 0.7, (4, 5), 0.5, 0.3, False),
    ('props', 45, 0.4, (11, 6), 0, 0, False),
    ('props', 48, 0.4, (5, 10), 0, 0, False),
    ('props', 47, 0.42, (6, 11), 0, 0, False),
]
for name, idx, cells, cell, dx, dy, flip in DECOR:
    cx, cy = cc(*cell)
    stamp((name, idx), cells, cx + dx * CELL, cy + dy * CELL, flip)

# central shrine: round platform + glowing orb
stamp(('props', 37), 3.2, *cc(8, 8))
glow2 = Image.new('RGBA', board.size, (0, 0, 0, 0))
g2 = ImageDraw.Draw(glow2)
cx, cy = cc(8, 8)
g2.ellipse([cx - 30, cy - 30, cx + 30, cy + 30], fill=(200, 255, 255, 215))
glow2 = glow2.filter(ImageFilter.GaussianBlur(10))
board = Image.alpha_composite(board, glow2)

# doors + hearts
for name, (x, y) in DOORS.items():
    cx, cy = cc(x, y)
    stamp(('props', 9), 1.0, cx, cy + CELL * 0.42)
d = ImageDraw.Draw(board)
for name, (x, y) in DOORS.items():
    tx, ty = TRIG[name]
    hx = (x + 0.5) * CELL * 0.44 + (tx + 0.5) * CELL * 0.56
    hy = (y + 0.5) * CELL * 0.44 + (ty + 0.5) * CELL * 0.56
    d.ellipse([hx - 12, hy - 12, hx + 12, hy + 12], outline=(255, 212, 138, 235), width=3)
    d.ellipse([hx - 5, hy - 5, hx + 5, hy + 5], fill=(255, 226, 170, 200))
px, py = cc(8, 8)
d.ellipse([px - 10, py - 10, px + 10, py + 10], fill=(255, 150, 90, 255), outline=(255, 255, 255, 220))

board.save(os.path.join(OUT, 'map_mockup.png'))
for row in grid:
    print(''.join(row))
print('water', sum(r.count('o') + r.count('P') for r in grid),
      'floor', sum(r.count('.') for r in grid),
      'wall', sum(r.count('#') for r in grid))
