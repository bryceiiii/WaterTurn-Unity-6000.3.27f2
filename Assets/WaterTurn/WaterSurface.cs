using UnityEngine;

namespace WaterTurn
{
    // One room-space mask for the whole surface, including water in motion.
    internal sealed class WaterSurface
    {
        const int SamplesPerCell = 16;
        const string MechanismTiles = "SXsr^>v<DHdGAM12345678URVLE";
        static readonly int WorldToMask = Shader.PropertyToID("_WorldToWaterMask");
        readonly Texture2D mask;
        readonly Matrix4x4 roomToMask;
        public Material Material { get; }

        public WaterSurface(Level level, float cellSize, string shaderPath, bool denseSprings)
        {
            int width = level.Width * SamplesPerCell;
            int height = level.Height * SamplesPerCell;
            roomToMask = Matrix4x4.TRS(new Vector3(.5f, .5f, 0f), Quaternion.identity,
                new Vector3(1f / (level.Width * cellSize), 1f / (level.Height * cellSize), 1f));
            mask = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
            {
                name = "Water opacity",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float gridX = (x + .5f) / SamplesPerCell - .5f;
                    float gridY = level.Height - .5f - (y + .5f) / SamplesPerCell;
                    float distance = 1.12f;
                    int col = Mathf.RoundToInt(gridX);
                    int row = Mathf.RoundToInt(gridY);
                    for (int cy = Mathf.Max(0, row - 1); cy <= Mathf.Min(level.Height - 1, row + 1); cy++)
                    {
                        for (int cx = Mathf.Max(0, col - 1); cx <= Mathf.Min(level.Width - 1, col + 1); cx++)
                        {
                            char tile = level.Tiles[cy * level.Width + cx];
                            if (MechanismTiles.IndexOf(tile) < 0 || (Level.IsSpringTile(tile) && denseSprings)) continue;
                            distance = Mathf.Min(distance, Mathf.Max(Mathf.Abs(gridX - cx), Mathf.Abs(gridY - cy)));
                        }
                    }

                    float fade = Mathf.SmoothStep(.47f, 1f, Mathf.InverseLerp(.40f, 1.12f, distance));
                    pixels[y * width + x] = new Color32((byte)Mathf.RoundToInt(fade * 255f), 0, 0, 255);
                }
            }
            mask.SetPixels32(pixels);
            mask.Apply(false, true);
            Material = new Material(Resources.Load<Shader>(shaderPath)) { name = "Water surface" };
            Material.SetTexture("_WaterMask", mask);
        }

        public void UpdateTransform(Transform room)
        {
            Material.SetMatrix(WorldToMask, roomToMask * room.worldToLocalMatrix);
        }

        public void Destroy()
        {
            Object.Destroy(Material);
            Object.Destroy(mask);
        }
    }
}
