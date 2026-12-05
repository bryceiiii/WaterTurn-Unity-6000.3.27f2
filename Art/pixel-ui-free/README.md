# Pixel UI / 32 — Free Pack v1.0

A minimalist dark-blue pixel interface kit for personal and commercial games.
11 transparent PNG sprites, one atlas, eight colors. No font or embedded text
is included in the reusable sprites. Labels in the preview are examples only.

## Inventory

| PNG in `png/` | Width × height | Purpose |
| --- | --- | --- |
| `button_normal.png` | 96 × 32 | Default button |
| `button_hover.png` | 96 × 32 | Pointer hover / focus |
| `button_pressed.png` | 96 × 32 | Active press |
| `button_disabled.png` | 96 × 32 | Unavailable action |
| `panel.png` | 96 × 96 | Plain resizable panel |
| `window.png` | 160 × 128 | Resizable window with a blank header |
| `progress_frame.png` | 128 × 32 | Progress border; center transparent |
| `progress_fill.png` | 112 × 16 | Independent progress fill |
| `slot_normal.png` | 32 × 32 | Empty inventory slot |
| `slot_selected.png` | 32 × 32 | Selected slot with blue corner markers |
| `cursor_pointer.png` | 32 × 32 | Pointer; hotspot at **(2, 2)** |

## Import

Use individual PNGs or `spritesheet.png` with `spritesheet.json`. Coordinates
start at the top-left; `x` grows right, `y` grows down. All values are pixels.
Atlas regions are unrotated and untrimmed. There are at least two fully
transparent pixels between regions. JSON is an engine-independent manifest,
not a guaranteed native importer format for any particular engine.

Set texture filtering to **nearest / point**, disable mipmaps, and use integer
positions and integer display scales (1×, 2×, 3×, 4×). Native asset dimensions
are listed above. Do not enable automatic trimming or rotation when repacking.
Use the same import settings on both normal and selected states.

Add text as separate engine labels. Suggested safe button area: x=10, y=8,
width=76, height=16. Use bright text and dim it for disabled actions. A label
may move down by 1 pixel when pressed. Supply your own properly licensed font.

## 9-slice

Only `panel.png` and `window.png` have documented resizing support:

| Sprite | Left | Top | Right | Bottom | Minimum size |
| --- | --- | --- | --- | --- | --- |
| Panel | 8 | 8 | 8 | 8 | 32 × 32 |
| Window | 8 | 32 | 8 | 8 | 64 × 64 |

Preserve corner regions. Stretch edge regions along their long axis and stretch
the center, using nearest-neighbor. Keep the window's top 32 native pixels
fixed in height. Layout your contents separately; slots and labels do not
resize with the window. Avoid sizes below the listed minimums.

Buttons and slots are supplied at fixed sizes; their atlas entries intentionally
do not contain 9-slice metadata.

## Progress bar

Position `progress_frame.png` at your bar origin. The usable area begins at
**(8, 8)** and measures **112 × 16** pixels. Draw the fill at that offset,
behind the frame. Crop from the left; do not scale the fill horizontally.
For progress `p` between 0 and 1, clamp it and use `floor(112 * p)` visible
pixels. At 0%, hide the fill; at 50%, show 56 px; at 100%, show 112 px.
The preview supplies a dark background behind the transparent center; your
game should supply its own background if desired.

## Cursor

The pointer's native hotspot is **x=2, y=2**, measured from the top-left.
Set it in your engine/OS cursor API. If enlarging the actual cursor bitmap by
an integer factor, multiply both hotspot coordinates by the same factor.

## Palette

`#111827` outline; `#1E293B` background; `#334155` surface;
`#475569` elevated surface; `#CBD5E1` light detail; `#3B82F6` blue accent;
`#93C5FD` light blue; `#1D4ED8` dark blue. `palette.png` contains these
colors as eight adjacent 32 × 32 swatches in that order.

## License

See `LICENSE.txt` for full terms. Use and modify in free or commercial games,
including client projects; attribution is optional. You may distribute the
assets incorporated into a game. You may not resell or redistribute these
assets, including modified versions, as standalone assets or asset packs.

The full usable free pack is included here. A paid expansion is planned;
it is not required to use this pack and is not included in this download.
