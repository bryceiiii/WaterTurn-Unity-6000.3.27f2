"""Design + validate the WaterTurnHub central hall: a wide 22x13 cave map.

Rooms: four corner studies, a wide north hall (chapter 5) and a south hall
(the hidden channel). Water is a set of one-cell canals around a small central
pool, so the hall is mostly stone with water running through it.
"""
from PIL import Image, ImageDraw
import collections

W, H = 22, 13
CELL = 40
g = [['#'] * W for _ in range(H)]


def fill(x0, y0, x1, y1, ch):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            g[y][x] = ch


ROOMS = {
    'NW': (1, 1, 5, 3), 'N': (7, 1, 14, 3), 'NE': (16, 1, 20, 3),
    'SW': (1, 9, 5, 11), 'S': (7, 9, 14, 11), 'SE': (16, 9, 20, 11),
}
for box in ROOMS.values():
    fill(*box, '.')

# central pool
fill(10, 5, 12, 7, 'o')
# north / south channels through the wall rows
g[4][11] = 'o'
g[8][11] = 'o'
# west / east canals, each feeding the two rooms on its side
for y in range(4, 9):
    g[y][2] = 'o'
    g[y][19] = 'o'
# links from the canals into the pool
for x in range(3, 10):
    g[6][x] = 'o'
for x in range(13, 19):
    g[6][x] = 'o'

DOORS = {'NW': (2, 2), 'N': (11, 2), 'NE': (19, 2), 'SW': (2, 10), 'S': (11, 10), 'SE': (19, 10)}
TRIG = {'NW': (2, 4), 'N': (11, 4), 'NE': (19, 4), 'SW': (2, 8), 'S': (11, 8), 'SE': (19, 8)}
SPAWN = {'NW': (2, 5), 'N': (11, 5), 'NE': (19, 5), 'SW': (2, 7), 'S': (11, 7), 'SE': (19, 7)}
for x, y in DOORS.values():
    g[y][x] = 'E'
g[6][11] = 'P'

rows = [''.join(r) for r in g]
assert all(len(r) == W for r in rows)
print('\n'.join(rows))
print('rows', len(rows), 'cols', W)
for name in ('NW', 'N', 'NE', 'SW', 'S', 'SE'):
    print(name, 'door', DOORS[name][0] + DOORS[name][1] * W,
          'trigger', TRIG[name][0] + TRIG[name][1] * W,
          'spawn', SPAWN[name][0] + SPAWN[name][1] * W)

water = {(x, y) for y in range(H) for x in range(W) if g[y][x] in 'oP'}
print('water', len(water), 'floor', sum(r.count('.') for r in rows),
      'wall', sum(r.count('#') for r in rows), 'total', W * H)

start = next((x, y) for y in range(H) for x in range(W) if g[y][x] == 'P')
seen = {start}
q = collections.deque([start])
while q:
    x, y = q.popleft()
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        n = (x + dx, y + dy)
        if n in water and n not in seen:
            seen.add(n)
            q.append(n)
missing = [n for n in TRIG.values() if n not in seen]
print('unreachable triggers:', missing, '| unreachable water:', sorted(water - seen))

# preview
img = Image.new('RGB', (W * CELL, H * CELL), (26, 14, 12))
d = ImageDraw.Draw(img)
for y in range(H):
    for x in range(W):
        ch = g[y][x]
        box = [x * CELL, y * CELL, x * CELL + CELL - 1, y * CELL + CELL - 1]
        if ch == '#':
            d.rectangle(box, fill=(74, 36, 28))
        elif ch == '.':
            d.rectangle(box, fill=(120, 92, 66))
        elif ch in 'oP':
            d.rectangle(box, fill=(40, 190, 210))
        elif ch == 'E':
            d.rectangle(box, fill=(120, 92, 66))
            d.rectangle([x * CELL + 12, y * CELL + 4, x * CELL + 28, y * CELL + 34], fill=(180, 140, 90))
        if ch == 'P':
            d.ellipse([x * CELL + 12, y * CELL + 12, x * CELL + 28, y * CELL + 28], fill=(255, 150, 90))
for name, (x, y) in TRIG.items():
    d.ellipse([x * CELL + 10, y * CELL + 10, x * CELL + 30, y * CELL + 30], outline=(255, 220, 140), width=3)
img.save(r"D:\UnityProjects\WaterTurn-Unity-6000.3.27f2\Assets\Screenshots\cave_preview\map_wide.png")
