using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using WaterTurn;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// The cave skin for a hub board. Rock, floors, bevels and contact shadows are
    /// painted once into a single baked texture, so the board reads as one piece of
    /// carved cave instead of a grid of tinted squares. Props, doors and the shrine
    /// stay separate objects on top of it.
    ///
    /// Art used: 墙壁 rock_bg · 地面 stone_ground / wood · 装饰 props / plants / crystals
    /// </summary>
    public static class CaveBoardSkin
    {
        const string CaveDir = "Assets/Resources/Art/Cave/";
        const string GeneratedDir = "Assets/Resources/Art/Cave/Generated/";

        /// <summary>Baked texture resolution per board cell.</summary>
        const int Px = 56;

        // ------------------------------------------------------------------ public

        /// <summary>Rock frame, baked board and the scenery props. Call before the
        /// water cells are created so everything sits underneath the lake.</summary>
        public static void BuildCentralBase(RectTransform room, Level level, float cell)
        {
            BuildFrame(room, level, cell);
            var board = NewLayer(room, "CaveBoard", Vector2.zero,
                new Vector2(level.Width * cell, level.Height * cell));
            board.SetSiblingIndex(3);
            var raw = board.gameObject.AddComponent<RawImage>();
            raw.texture = Bake(level, cell, true, "hub_central_board");
            raw.color = Color.white;
            raw.raycastTarget = false;

            BuildCentralDecor(room, level, cell);
            BuildDoors(room, level, cell);
        }

        /// <summary>The round tide shrine on the central pool, drawn above the water.</summary>
        public static void BuildCentralShrine(RectTransform room, Level level, float cell)
        {
            int centreX = level.Width / 2, centreY = level.Height / 2;
            var center = Point(centreX + centreY * level.Width, level, cell);
            AddTile(room, "CaveShrineGlow", Glow(), center, cell * 5.2f,
                new Color(.55f, .92f, 1f, .26f));
            AddTile(room, "CaveShrine", Art("props", 37), center, cell * 2.5f, Color.white);
        }

        // ------------------------------------------------------------------ frame

        static void BuildFrame(RectTransform room, Level level, float cell)
        {
            float boardW = level.Width * cell;
            float boardH = level.Height * cell;

            var shadow = NewLayer(room, "CaveWallShadow", Vector2.zero,
                new Vector2(boardW + cell * 1.5f, boardH + cell * 1.5f));
            shadow.SetSiblingIndex(0);
            var shadowImage = shadow.gameObject.AddComponent<Image>();
            shadowImage.color = new Color(.06f, .03f, .025f, .95f);
            shadowImage.raycastTarget = false;

            var frame = NewLayer(room, "CaveWallFrame", Vector2.zero,
                new Vector2(boardW + cell * .9f, boardH + cell * .9f));
            frame.SetSiblingIndex(1);
            var frameRaw = frame.gameObject.AddComponent<RawImage>();
            frameRaw.texture = SheetTexture("rock_bg");
            float repeat = cell * 3f;
            frameRaw.uvRect = new Rect(0f, 0f,
                frame.sizeDelta.x / repeat, frame.sizeDelta.y / repeat);
            frameRaw.color = new Color(.72f, .57f, .52f, 1f);
            frameRaw.raycastTarget = false;

            var lip = NewLayer(room, "CaveWallLip", Vector2.zero,
                new Vector2(boardW + cell * .35f, boardH + cell * .35f));
            lip.SetSiblingIndex(2);
            var lipImage = lip.gameObject.AddComponent<Image>();
            lipImage.color = new Color(.09f, .045f, .035f, 1f);
            lipImage.raycastTarget = false;
        }

        // ------------------------------------------------------------------ bake

        static Texture2D Bake(Level level, float cell, bool central, string assetName)
        {
            int W = level.Width, H = level.Height;
            int tw = W * Px, th = H * Px;
            var px = new Color32[tw * th];

            var rock = Pixels("rock_bg");
            var dirt = Pixels("cave_dirt_16");
            var gravel = Pixels("dirt_gravel_16");
            var floors = FloorRects(level, central);

            // 1. rock everywhere: dark red cave rock at a slow zoom
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    var c = Sample(rock.tex, rock.w, rock.h, x / 2.6f, y / 2.2f);
                    px[y * tw + x] = Shade(c, .95f, .74f, .68f, 1f);
                }
            }

            // 2. dry rooms: one continuous patch per room, so the boards line up
            //    across cells instead of restarting every 56 pixels
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    var area = RoomAt(floors, x / Px, y / Px);
                    if (area == null) continue;
                    var patch = area.Value.wood ? dirt : gravel;
                    // 16px pixel tiles blown up to one cell each, offset per room
                    // so two rooms never show the same lattice
                    int ox = area.Value.x0 * 11 + area.Value.y0 * 7;
                    int oy = area.Value.y0 * 13 + area.Value.x0 * 5;
                    var c = Sample(patch.tex, patch.w, patch.h,
                        (x - ox) * patch.w / (Px * 1.45f), (y - oy) * patch.h / (Px * 1.45f));
                    px[y * tw + x] = area.Value.wood
                        ? Shade(c, 1.16f, .99f, .85f, 1f)
                        : Shade(c, 1.06f, 1.04f, 1.06f, 1f);
                }
            }

            // 3. water bed: the lake gets a cold, dark floor so the soft water
            //    edges fade into water instead of into stone
            for (int p = 0; p < W * H; p++)
            {
                char tile = level.Tiles[p];
                if (tile != '~' && tile != 'o' && tile != 'P') continue;
                int cx = (p % W) * Px;
                int cy = (p / W) * Px;
                for (int y = cy; y < cy + Px; y++)
                {
                    for (int x = cx; x < cx + Px; x++)
                    {
                        var c = Sample(rock.tex, rock.w, rock.h, x / 1.5f + 37f, y / 1.5f + 11f);
                        px[y * tw + x] = Shade(c, .30f, .62f, .68f, 1f);
                    }
                }
            }

            // 4. shading: contact shadow on the room side of every rock edge, a lit
            //    rim and a black lip on the rock side
            for (int p = 0; p < W * H; p++)
            {
                int gx = p % W, gy = p / W;
                bool wall = level.Tiles[p] == '#';
                for (int side = 0; side < 4; side++)
                {
                    int nx = gx + (side == 0 ? -1 : side == 1 ? 1 : 0);
                    int ny = gy + (side == 2 ? -1 : side == 3 ? 1 : 0);
                    bool outer = nx < 0 || ny < 0 || nx >= W || ny >= H;
                    bool neighbourWall = outer || level.Tiles[nx + ny * W] == '#';
                    if (wall == neighbourWall) continue;
                    if (wall) PaintRockEdge(px, tw, th, gx, gy, side);
                    else PaintSoftEdge(px, tw, th, gx, gy, side);
                }
            }

            // 5. vignette: the cave falls away at the board rim
            float centerX = tw * .5f, centerY = th * .5f;
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    float dx = (x - centerX) / centerX, dy = (y - centerY) / centerY;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float k = Mathf.Clamp01(1f - .22f * r * r);
                    var c = px[y * tw + x];
                    px[y * tw + x] = new Color32(
                        (byte) (c.r * k), (byte) (c.g * k), (byte) (c.b * k), 255);
                }
            }

            var texture = new Texture2D(tw, th, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels32(px);
            texture.Apply();
            return SaveTexture(texture, assetName);
        }

        /// <summary>Rock side of a wall/room boundary: a sunlit rim on top, a black
        /// lip underneath, a dark line on the boundary itself.</summary>
        static void PaintRockEdge(Color32[] px, int tw, int th, int gx, int gy, int side)
        {
            int cx = gx * Px, cy = gy * Px;
            int band = Mathf.Max(3, Px / 10);
            int lip = Mathf.Max(3, Px / 9);

            for (int i = 0; i < band; i++)
            {
                float f = 1f - (float) i / band;
                for (int t = 0; t < Px; t++)
                {
                    int x, y;
                    if (side == 2) { x = cx + t; y = cy + i; }
                    else if (side == 3) { x = cx + t; y = cy + Px - 1 - i; }
                    else if (side == 0) { x = cx + i; y = cy + t; }
                    else { x = cx + Px - 1 - i; y = cy + t; }
                    if (x < 0 || y < 0 || x >= tw || y >= th) continue;

                    var c = px[y * tw + x];
                    if (side == 2)
                        c = Mix(c, new Color32(150, 100, 78, 255), .60f * f);
                    else if (side == 3)
                        c = Mix(c, new Color32(8, 3, 3, 255), .90f * f);
                    else
                        c = Mix(c, new Color32(14, 5, 4, 255), .62f * f);

                    if (i < 2) c = Mix(c, new Color32(5, 2, 2, 255), .82f);
                    px[y * tw + x] = c;
                }
            }

            if (side != 2 && side != 3) return;
            for (int i = 0; i < lip; i++)
            {
                float f = 1f - (float) i / lip;
                for (int t = 0; t < Px; t++)
                {
                    int x = cx + t;
                    int y = side == 2 ? cy + band + i : cy + Px - 1 - band - i;
                    if (x < 0 || y < 0 || x >= tw || y >= th) continue;
                    px[y * tw + x] = Mix(px[y * tw + x], new Color32(4, 2, 2, 255), .50f * f);
                }
            }
        }

        /// <summary>Room side of a boundary: soft ambient occlusion fading toward
        /// the middle of the cell.</summary>
        static void PaintSoftEdge(Color32[] px, int tw, int th, int gx, int gy, int side)
        {
            int cx = gx * Px, cy = gy * Px;
            int depth = Mathf.Max(4, (int) (Px * .40f));
            for (int i = 0; i < depth; i++)
            {
                float f = 1f - (float) i / depth;
                float a = .46f * f * f;
                for (int t = 0; t < Px; t++)
                {
                    int x, y;
                    if (side == 2) { x = cx + t; y = cy + i; }
                    else if (side == 3) { x = cx + t; y = cy + Px - 1 - i; }
                    else if (side == 0) { x = cx + i; y = cy + t; }
                    else { x = cx + Px - 1 - i; y = cy + t; }
                    if (x < 0 || y < 0 || x >= tw || y >= th) continue;
                    px[y * tw + x] = Mix(px[y * tw + x], new Color32(2, 6, 10, 255), a);
                }
            }
        }

        struct RectDef
        {
            public int x0, y0, x1, y1;
            public bool wood;
        }

        static readonly RectDef[] CentralRooms =
        {
            new RectDef {x0 = 1, y0 = 1, x1 = 5, y1 = 3, wood = true},
            new RectDef {x0 = 16, y0 = 1, x1 = 20, y1 = 3, wood = true},
            new RectDef {x0 = 1, y0 = 9, x1 = 5, y1 = 11, wood = true},
            new RectDef {x0 = 16, y0 = 9, x1 = 20, y1 = 11, wood = true},
            new RectDef {x0 = 7, y0 = 1, x1 = 14, y1 = 3, wood = false},
            new RectDef {x0 = 7, y0 = 9, x1 = 14, y1 = 11, wood = false},
        };

        static List<RectDef> FloorRects(Level level, bool central)
        {
            if (central) return new List<RectDef>(CentralRooms);

            var list = new List<RectDef>();
            for (int p = 0; p < level.Width * level.Height; p++)
            {
                char tile = level.Tiles[p];
                if (tile == '#' || tile == '~' || tile == 'o' || tile == 'P') continue;
                list.Add(new RectDef
                {
                    x0 = p % level.Width, y0 = p / level.Width,
                    x1 = p % level.Width, y1 = p / level.Width,
                    wood = false,
                });
            }
            return list;
        }

        static RectDef? RoomAt(List<RectDef> rooms, int x, int y)
        {
            foreach (var r in rooms)
                if (x >= r.x0 && x <= r.x1 && y >= r.y0 && y <= r.y1) return r;
            return null;
        }

        // ------------------------------------------------------------------ props

        struct Deco
        {
            public string sheet;
            public int index;
            public int x, y;
            public float cells;
            public float dx, dy;
            public bool flip;
        }

        static Deco D(string sheet, int index, int x, int y, float cells,
            float dx = 0f, float dy = 0f, bool flip = false)
        {
            return new Deco
            {
                sheet = sheet, index = index, x = x, y = y,
                cells = cells, dx = dx, dy = dy, flip = flip,
            };
        }

        static readonly Deco[] CentralDeco =
        {
            // four corner studies: crates, chests, barrels, tombstones
            D("props", 2, 1, 1, .95f), D("props", 25, 4, 1, .62f, 0f, .10f),
            D("props", 52, 4, 3, .50f, .10f, .25f, true), D("props", 31, 5, 2, .50f, 0f, .15f),
            D("props", 1, 17, 1, .80f), D("props", 31, 20, 2, .60f, 0f, .15f),
            D("props", 50, 17, 3, .50f, 0f, .20f), D("props", 25, 16, 2, .55f, 0f, .10f),
            D("props", 27, 1, 9, .95f, .10f), D("props", 26, 4, 11, .55f, 0f, .10f),
            D("props", 46, 5, 10, .50f, 0f, .25f),
            D("props", 2, 20, 10, .95f, 0f, 0f, true), D("props", 30, 16, 11, .60f, 0f, .15f),
            D("props", 51, 17, 9, .50f, 0f, .20f),
            // the two big halls
            D("props", 7, 8, 1, 1.20f, 0f, .10f), D("props", 42, 13, 3, .80f),
            D("props", 1, 7, 3, .70f), D("props", 11, 14, 1, .70f, 0f, .05f),
            D("props", 8, 9, 9, 1.15f, 0f, .10f), D("props", 28, 13, 11, .80f, 0f, .10f),
            D("props", 30, 7, 11, .60f, 0f, .10f), D("props", 27, 14, 9, .80f, 0f, .05f),
            // crystals framing the shrine and lining the canals
            D("crystals", 2, 10, 4, .85f, .10f), D("crystals", 1, 12, 4, .85f, -.10f),
            D("crystals", 2, 10, 8, .80f, .10f, 0f, true), D("crystals", 1, 12, 8, .80f, -.10f, 0f, true),
            D("crystals", 1, 9, 5, .80f, .20f), D("crystals", 2, 13, 7, .80f, -.20f, 0f, true),
            D("crystals", 1, 1, 6, .90f, .30f), D("crystals", 2, 20, 6, .90f, -.30f, 0f, true),
            // mushrooms and rubble along the rock
            D("plants", 4, 3, 5, .70f, .10f, .25f), D("plants", 5, 18, 7, .70f, -.10f, -.25f),
            D("plants", 7, 3, 7, .70f, .10f, -.25f), D("plants", 8, 18, 5, .70f, -.10f, .25f),
            D("plants", 6, 6, 4, .60f, .30f, .20f), D("plants", 9, 15, 8, .55f, -.30f, -.20f),
            D("props", 43, 6, 8, .80f, 0f, 0f), D("props", 43, 15, 4, .80f, 0f, 0f, true),
            D("props", 45, 8, 8, .40f), D("props", 48, 14, 4, .40f),
            D("props", 47, 5, 0, .40f), D("props", 46, 18, 12, .40f),
            D("props", 44, 0, 6, .40f), D("props", 49, 21, 6, .40f),
        };

        static void BuildCentralDecor(RectTransform room, Level level, float cell)
        {
            foreach (var deco in CentralDeco)
            {
                var art = Art(deco.sheet, deco.index);
                if (art.texture == null) continue;
                var position = Point(deco.x + deco.y * level.Width, level, cell);
                position += new Vector2(deco.dx * cell, -deco.dy * cell);
                var image = AddTile(room, "Cave" + deco.sheet + deco.index, art,
                    position, cell * deco.cells * 1.4f, Color.white);
                if (deco.flip) image.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            }
        }

        static void BuildDoors(RectTransform room, Level level, float cell)
        {
            var door = Art("props", 9);
            if (door.texture == null) return;
            for (int p = 0; p < level.Tiles.Length; p++)
            {
                if (level.Tiles[p] != 'E') continue;
                AddTile(room, "CaveDoor " + p, door,
                    Point(p, level, cell) + new Vector2(0f, -cell * .10f),
                    cell * 1.05f, Color.white);
            }
        }

        // ------------------------------------------------------------------ helpers

        static Vector2 Point(int cell, Level level, float size)
        {
            return new Vector2(
                (cell % level.Width - (level.Width - 1) * .5f) * size,
                ((level.Height - 1) * .5f - cell / level.Width) * size);
        }

        static RectTransform NewLayer(RectTransform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform) go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>A rectangle of a sprite sheet: the texture plus the UV window
        /// that isolates one prop. The sheets are imported as plain textures, so a
        /// RawImage with a uvRect is the honest way to address a single prop.</summary>
        struct ArtRef
        {
            public Texture2D texture;
            public Rect uv;
            public Vector2 pixelSize;
        }

        /// <summary><paramref name="longestPx"/> is the size of the art's longer
        /// side, so a wide slab and a tall statue keep the same visual weight.</summary>
        static RawImage AddTile(Transform parent, string name, ArtRef art,
            Vector2 position, float longestPx, Color tint)
        {
            if (art.texture == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var rect = (RectTransform) go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            float longest = Mathf.Max(1f, Mathf.Max(art.pixelSize.x, art.pixelSize.y));
            float scale = longestPx / longest;
            rect.sizeDelta = new Vector2(art.pixelSize.x * scale, art.pixelSize.y * scale);
            var raw = go.GetComponent<RawImage>();
            raw.texture = art.texture;
            raw.uvRect = art.uv;
            raw.color = tint;
            raw.raycastTarget = false;
            return raw;
        }

        /// <summary>One prop of a packed sheet, located through the same rect the
        /// sprite importer would have used (bottom-left origin UVs).</summary>
        static ArtRef Art(string sheet, int index)
        {
            string path = CaveDir + sheet + ".png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var result = new ArtRef { texture = texture };
            if (texture == null) return result;

            string meta = File.ReadAllText(path + ".meta");
            var match = System.Text.RegularExpressions.Regex.Match(meta,
                "name:\\s*" + sheet + "_" + index +
                "\\s*\\r?\\n\\s*rect:\\s*\\r?\\n\\s*serializedVersion: 2\\s*\\r?\\n" +
                "\\s*x:\\s*([-0-9.]+)\\s*\\r?\\n\\s*y:\\s*([-0-9.]+)\\s*\\r?\\n" +
                "\\s*width:\\s*([-0-9.]+)\\s*\\r?\\n\\s*height:\\s*([-0-9.]+)");
            if (!match.Success)
            {
                Debug.LogWarning("CaveBoardSkin: no rect for " + sheet + "_" + index);
                result.texture = null;
                return result;
            }

            float x = float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            float y = float.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            float w = float.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
            float h = float.Parse(match.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture);
            result.pixelSize = new Vector2(w, h);
            result.uv = new Rect(x / texture.width, y / texture.height,
                w / texture.width, h / texture.height);
            return result;
        }

        static Texture2D SheetTexture(string sheet)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CaveDir + sheet + ".png");
        }

        struct PixelSource
        {
            public Color32[] tex;
            public int w, h;
        }

        static PixelSource Pixels(string sheet)
        {
            string path;
            if (sheet == "wood") path = "Assets/Resources/Art/Water/wood.png";
            else if (sheet.EndsWith("_16")) path = "Assets/Resources/Art/Ground/" + sheet + ".png";
            else path = CaveDir + sheet + ".png";
            var bytes = File.ReadAllBytes(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(bytes);
            var source = new PixelSource
            {
                tex = texture.GetPixels32(),
                w = texture.width,
                h = texture.height,
            };
            Object.DestroyImmediate(texture);
            return source;
        }

        static Color32 Sample(Color32[] source, int w, int h, float x, float y)
        {
            int sx = ((int) x % w + w) % w;
            int sy = ((int) y % h + h) % h;
            return source[sy * w + sx];
        }

        static Color32 Shade(Color32 c, float r, float g, float b, float a)
        {
            return new Color32(
                (byte) Mathf.Clamp(c.r * r, 0f, 255f),
                (byte) Mathf.Clamp(c.g * g, 0f, 255f),
                (byte) Mathf.Clamp(c.b * b, 0f, 255f),
                (byte) Mathf.Clamp(c.a * a, 0f, 255f));
        }

        static Color32 Mix(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32(
                (byte) (a.r + (b.r - a.r) * t),
                (byte) (a.g + (b.g - a.g) * t),
                (byte) (a.b + (b.b - a.b) * t),
                (byte) (a.a + (b.a - a.a) * t));
        }

        static Texture2D SaveTexture(Texture2D texture, string assetName)
        {
            Directory.CreateDirectory(GeneratedDir);
            string path = GeneratedDir + assetName + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A soft radial dot, generated once and reused for the shrine glow.</summary>
        static ArtRef Glow()
        {
            string path = GeneratedDir + "cave_glow.png";
            if (!File.Exists(path))
            {
                const int size = 128;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + .5f) / size * 2f - 1f;
                        float dy = (y + .5f) / size * 2f - 1f;
                        float r = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        float a = r * r * r;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte) (a * 255f));
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                Directory.CreateDirectory(GeneratedDir);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }
            var texture2 = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return new ArtRef
            {
                texture = texture2,
                uv = new Rect(0f, 0f, 1f, 1f),
                pixelSize = texture2 != null ? new Vector2(texture2.width, texture2.height) : Vector2.one,
            };
        }
    }
}
