using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>
    /// Beat-clock driven wooden checker floor. Each logical cell alternates light/dark; each beat
    /// INVERTS that pattern and holds it until the next beat. No independent timer or global flash.
    /// </summary>
    public sealed class FloorPulse : MonoBehaviour
    {
        [SerializeField] Renderer[] floorRenderers;
        [SerializeField, Range(.05f, 1f)] float decaySeconds = .28f;
        MaterialPropertyBlock properties;
        float envelope;
        Texture2D checkerA;
        Texture2D checkerB;
        float cellSize = 1.2f;
        int parity;
        bool stoneSurface;
        Color stoneColor;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        public float Strength { get { return envelope; } }
        public float CellSize { get { return cellSize; } }
        public int Parity { get { return parity; } }
        public bool StoneSurface => stoneSurface;

        public void ConfigureStone(Renderer[] renderers, Color color, float logicalCellSize)
        {
            ReleaseTextures();
            floorRenderers = renderers; cellSize = logicalCellSize; stoneSurface = true;
            stoneColor = color; parity = 0; envelope = 0; properties = new MaterialPropertyBlock(); Apply();
        }

        public void Configure(params Renderer[] renderers)
        {
            Configure(renderers, 1.2f);
        }

        public void Configure(Renderer[] renderers, float logicalCellSize)
        {
            if (float.IsNaN(logicalCellSize) || float.IsInfinity(logicalCellSize) || logicalCellSize <= 0f)
                throw new System.ArgumentOutOfRangeException(nameof(logicalCellSize));
            ReleaseTextures();
            stoneSurface = false;
            floorRenderers = renderers;
            cellSize = logicalCellSize;
            parity = 0;
            properties = new MaterialPropertyBlock();
            Texture2D wood = null;
            if (renderers != null && renderers.Length > 0 && renderers[0] != null && renderers[0].sharedMaterial != null)
                wood = renderers[0].sharedMaterial.GetTexture(BaseMap) as Texture2D;
            checkerA = CreateCheckerWood(wood, false);
            checkerB = CreateCheckerWood(wood, true);
            Apply();
        }

        public void Pulse(float strength = 1f, bool downbeat = false)
        {
            envelope = Mathf.Clamp01(strength);
            parity ^= 1;
            Apply();
        }

        public void SetBeatPulse(float strength, bool downbeat) { Pulse(strength, downbeat); }

        /// <summary>Idempotent parity for a known beat number. Beat zero inverts the initial pattern.</summary>
        public void SetBeat(int beat, float strength = 1f, bool downbeat = false)
        {
            envelope = Mathf.Clamp01(strength);
            parity = (beat + 1) & 1;
            Apply();
        }

        public void ResetPattern()
        {
            parity = 0;
            envelope = 0f;
            Apply();
        }

        void Update()
        {
            if (envelope <= 0f) return;
            envelope = Mathf.Max(0f, envelope - Time.unscaledDeltaTime / Mathf.Max(.05f, decaySeconds));
            if (stoneSurface) Apply();
        }

        void Apply()
        {
            if (floorRenderers == null) return;
            if (properties == null) properties = new MaterialPropertyBlock();
            if (stoneSurface)
            {
                properties.SetColor(BaseColor, stoneColor);
                properties.SetColor(EmissionColor, Palette.Accent * (envelope * .014f));
                foreach (var surface in floorRenderers) if (surface != null) surface.SetPropertyBlock(properties);
                return;
            }
            properties.SetColor(BaseColor, Palette.Floor);
            properties.SetColor(EmissionColor, Palette.Accent * 0f);
            properties.SetTexture(BaseMap, parity == 0 ? checkerA : checkerB);
            // Floor meshes use worldXZ/6.4 UVs. A 2x2 checker repeats every two logical cells.
            // +.25 offset puts each integer Cell center at the CENTER of its square, not a seam.
            float tiling = 6.4f / (cellSize * 2f);
            properties.SetVector(BaseMapST, new Vector4(tiling, tiling, .25f, .25f));
            foreach (var renderer in floorRenderers)
                if (renderer != null) renderer.SetPropertyBlock(properties);
        }

        static Texture2D CreateCheckerWood(Texture2D wood, bool invert)
        {
            const int resolution = 512;
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true) {
                name = invert ? "BeatWoodChecker_B" : "BeatWoodChecker_A",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            var pixels = new Color[resolution * resolution];
            bool readWood = wood != null && wood.isReadable;
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    bool light = ((x / 256 + y / 256) & 1) == 0;
                    if (invert) light = !light;
                    float shade = light ? 1f : .46f;
                    Color grain;
                    if (readWood)
                        grain = wood.GetPixelBilinear((x + .5f) / resolution, (y + .5f) / resolution);
                    else
                    {
                        float value = .87f + Mathf.PerlinNoise(x * .016f, y * .37f) * .11f;
                        grain = new Color(value, value * .98f, value * .94f, 1);
                    }
                    pixels[y * resolution + x] = new Color(grain.r * shade, grain.g * shade, grain.b * shade, 1);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        void OnDestroy() { ReleaseTextures(); }

        void ReleaseTextures()
        {
            if (checkerA != null)
            {
                if (Application.isPlaying) Destroy(checkerA); else DestroyImmediate(checkerA);
            }
            if (checkerB != null)
            {
                if (Application.isPlaying) Destroy(checkerB); else DestroyImmediate(checkerB);
            }
            checkerA = null;
            checkerB = null;
        }
    }
}
