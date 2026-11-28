"""Design + validate the WaterTurnHub central-hall map (17x17, narrow channels).

Prints the ASCII rows for HubRooms.Central.Rows, validates every tideheart is
reachable without turning the room, and paints a flat preview of the shape.
"""
from PIL import Image, ImageDraw
import collections, os

W = H = 17
g = [['#'] * W for _ in range(H)]


def fill(x0, y0, x1, y1, ch):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            g[y][x] = ch


ROOMS = {
    'NW': (1, 1, 4, 4), 'N': (6, 1, 10, 4), 'NE': (12, 1, 15, 4),
    'SW': (1, 12, 4, 15), 'S': (6, 12, 10, 15), 'SE': (12, 12, 15, 15),
}
for box in ROOMS.values():
    fill(*box, '.')

# central pool: 5x5 with the corners cut away
fill(6, 6, 10, 10, 'o')
for x, y in ((6, 6), (10, 6), (6, 10), (10, 10)):
    g[y][x] = '#'
# west + east canals, with the link back into the pool
for y in range(5, 12):
    g[y][2] = 'o'
    g[y][14] = 'o'
for x in range(3, 6):
    g[8][x] = 'o'
for x in range(11, 14):
    g[8][x] = 'o'
# north + south channels into the two chapter rooms
g[4][8] = 'o'
g[5][8] = 'o'
g[11][8] = 'o'
g[12][8] = 'o'

DOORS = {'NW': (2, 3), 'NE': (14, 3), 'SW': (2, 13), 'SE': (14, 13), 'N': (8, 2), 'S': (8, 14)}
TRIG = {'NW': (2, 5), 'NE': (14, 5), 'SW': (2, 11), 'SE': (14, 11), 'N': (8, 4), 'S': (8, 12)}
for x, y in DOORS.values():
    g[y][x] = 'E'
g[8][8] = 'P'

rows = [''.join(r) for r in g]
assert all(len(r) == W for r in rows), "row width"
print('\n'.join(rows))

water = {(x, y) for y in range(H) for x in range(W) if g[y][x] in 'oP'}
print('water', len(water), 'floor', sum(r.count('.') for r in rows),
      'wall', sum(r.count('#') for r in rows))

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
for name, cell in TRIG.items():
    print(f'trigger {name} {cell}: water={cell in water} reachable={cell in seen}')
print('unreachable water cells:', sorted(water - seen))

# ---- flat preview
CELL = 40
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
            d.rectangle([x * CELL + 12, y * CELL + 6, x * CELL + 28, y * CELL + 34], fill=(180, 140, 90))
        if ch == 'P':
            d.ellipse([x * CELL + 12, y * CELL + 12, x * CELL + 28, y * CELL + 28], fill=(255, 150, 90))
for name, (x, y) in TRIG.items():
    d.ellipse([x * CELL + 10, y * CELL + 10, x * CELL + 30, y * CELL + 30], outline=(255, 220, 140), width=3)
out = r"D:\UnityProjects\WaterTurn-Unity-6000.3.27f2\Assets\Screenshots\cave_preview\map3.png"
img.save(out)
print('saved', out)
