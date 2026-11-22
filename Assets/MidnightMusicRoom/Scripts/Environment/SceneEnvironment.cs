using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMusicRoom
{
    /// <summary>
    /// Temporary, data-independent visual builder. Coordinates match the prototype's L-shaped grid.
    /// Tomorrow's art can replace this entire subtree without changing simulation or camera targets.
    /// </summary>
    public static partial class SceneEnvironment
    {
        public static GameObject Build(float cellSize = 1.2f)
        {
            var root = new GameObject("MusicClassroom_TemporaryEnvironment");
            var floorParent = Group("ContinuousWoodFloor", root.transform);
            var walls = Group("Walls_RealOcclusion", root.transform);
            var props = Group("Props_Replaceable", root.transform);
            var lights = Group("Lighting", root.transform);
            var wallMat = PrimitiveFactory.Material("Plaster_DesaturatedTeal", Palette.Wall);
            var woodMat = PrimitiveFactory.Material("Wood_DarkMatte", Palette.Wood);
            var trimMat = PrimitiveFactory.Material("Baseboard_DeepTeal", Palette.Trim);
            var paperMat = PrimitiveFactory.Material("OldScore_Paper", Palette.Paper);
            var inkMat = PrimitiveFactory.Material("MusicScore_Ink", Palette.Ink);
            var brassMat = PrimitiveFactory.Material("AgedBrass", Palette.WoodLight);
            var coolMat = PrimitiveFactory.Material("Window_ColdGlass", Palette.Cool, .5f);
            var lampMat = PrimitiveFactory.Material("Lamp_WarmGlass", Palette.Accent, 2.3f);

            // The UVs are based on world coordinates, so the board direction and scale continue around the corner.
            var floorMat = PrimitiveFactory.Material("Floor_WoodChecker_InvertsOnBeat", Palette.Floor, .001f);
            Texture2D woodTexture = CreateWoodTexture();
            floorMat.SetTexture("_BaseMap", woodTexture);
            floorMat.mainTexture = woodTexture;
            var floor = CreateFloor(floorParent, cellSize, floorMat);
            root.AddComponent<FloorPulse>().Configure(new[] { floor }, cellSize);
            Box("FloorFoundation_A", floorParent, new Vector3(5.5f * cellSize, -.12f, 1.5f * cellSize),
                new Vector3(12 * cellSize, .22f, 4 * cellSize), woodMat, true);
            Box("FloorFoundation_B", floorParent, new Vector3(9.5f * cellSize, -.12f, 8.5f * cellSize),
                new Vector3(4 * cellSize, .22f, 10 * cellSize), woodMat, true);

            float west = -.5f * cellSize;
            float east = 11.5f * cellSize;
            float south = -.5f * cellSize;
            float innerZ = 3.5f * cellSize;
            float innerX = 7.5f * cellSize;
            float north = 13.5f * cellSize;
            // Main internal walls are tall enough to occlude the exit from the initial high camera.
            Wall("InnerWall_Horizontal", walls, new Vector3((west + innerX) * .5f, 0, innerZ + .13f),
                innerX - west, 5.6f, .26f, wallMat, trimMat);
            Wall("InnerWall_Vertical", walls, new Vector3(innerX - .13f, 0, (innerZ + north) * .5f),
                .26f, 5.6f, north - innerZ, wallMat, trimMat);
            Wall("WestWall", walls, new Vector3(west - .13f, 0, (south + innerZ) * .5f),
                .26f, 3.7f, innerZ - south, wallMat, trimMat);
            Wall("EastWall", walls, new Vector3(east + .13f, 0, (south + north) * .5f),
                .26f, 3.7f, north - south, wallMat, trimMat);
            Wall("NorthWall", walls, new Vector3((innerX + east) * .5f, 0, north + .13f),
                east - innerX, 3.7f, .26f, wallMat, trimMat);
            // The near lens-side boundary is deliberately a floor lip. The playable boundary remains blocked in grid data.
            Box("NearFloorLip", walls, new Vector3((west + east) * .5f, -.02f, south - .08f),
                new Vector3(east - west, .18f, .16f), trimMat);

            Window(props, new Vector3(2.1f * cellSize, 2.7f, innerZ - .17f), new Vector2(2.65f, 2.2f), woodMat, coolMat);
            Window(props, new Vector3(5.7f * cellSize, 2.7f, innerZ - .17f), new Vector2(2.2f, 2.2f), woodMat, coolMat);
            UprightPiano(props, new Vector3(2 * cellSize, 0, 3 * cellSize), woodMat, brassMat, paperMat, inkMat);
            MusicStand(props, new Vector3(5 * cellSize, 0, 3 * cellSize), woodMat, paperMat, inkMat, 0);
            MusicStand(props, new Vector3(11 * cellSize, 0, 9 * cellSize), woodMat, paperMat, inkMat, -80);
            PaperSheets(props, new Vector3(4.1f * cellSize, .025f, 3.15f * cellSize), paperMat, inkMat);
            Lamp(lights, new Vector3(4.3f * cellSize, 2.8f, innerZ - .35f), woodMat, brassMat, lampMat);
            Lamp(lights, new Vector3(east - .30f, 2.6f, 7.0f * cellSize), woodMat, brassMat, lampMat);
            ExitDoor(props, new Vector3(10 * cellSize, 0, north - .18f), woodMat, brassMat, lampMat);
            Lighting(lights);
            return root;
        }

        static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider = false)
        {
            return PrimitiveFactory.Create(name, PrimitiveType.Cube, parent, position, scale, material, collider);
        }

        static void Wall(string name, Transform parent, Vector3 groundCenter, float width, float height, float depth,
            Material plaster, Material baseboard)
        {
            var wall = Group(name, parent);
            bool horizontal = width >= depth;
            float length = horizontal ? width : depth;
            int count = Mathf.Max(1, Mathf.CeilToInt(length / 1.2f));
            float segmentLength = length / count;
            for (int i = 0; i < count; i++)
            {
                float along = -length * .5f + segmentLength * (i + .5f);
                var segment = Group("WallSegment_" + name + "_" + i.ToString("00"), wall);
                segment.localPosition = groundCenter + (horizontal ? Vector3.right : Vector3.forward) * along;
                float w = horizontal ? segmentLength : width;
                float d = horizontal ? depth : segmentLength;
                Box("OpaqueWall", segment, Vector3.up * (height * .5f), new Vector3(w, height, d), plaster, true);
                Box("WoodWainscot", segment, Vector3.up * .62f,
                    new Vector3(w + (horizontal ? .006f : .035f), 1.24f, d + (horizontal ? .035f : .006f)), baseboard);
                Box("ChairRail", segment, Vector3.up * 1.27f,
                    new Vector3(w + (horizontal ? .006f : .07f), .085f, d + (horizontal ? .07f : .006f)), baseboard);
                Box("Skirting", segment, Vector3.up * .12f,
                    new Vector3(w + (horizontal ? .006f : .065f), .24f, d + (horizontal ? .065f : .006f)), baseboard);
            }
        }

        static Renderer CreateFloor(Transform parent, float size, Material material)
        {
            var obj = new GameObject("WoodSurface_BeatChecker", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            float x0 = -.5f * size, x1 = 11.5f * size, z0 = -.5f * size, z1 = 3.5f * size;
            float x2 = 7.5f * size, z2 = 13.5f * size;
            Vector3[] vertices = {
                new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0),
                new Vector3(x2, 0, z1), new Vector3(x2, 0, z2), new Vector3(x1, 0, z2), new Vector3(x1, 0, z1)
            };
            Vector2[] uv = new Vector2[vertices.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(vertices[i].x / 6.4f, vertices[i].z / 6.4f);
            var mesh = new Mesh { name = "ContinuousL_FloorMesh" };
            mesh.vertices = vertices;
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        static Texture2D CreateWoodTexture()
        {
            const int resolution = 512;
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true) {
                name = "ProceduralWood_NoGrid", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            Color[] pixels = new Color[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            {
                int row = y / 16;
                int offset = (row * 53) % 128;
                float boardValue = .89f + Mathf.PerlinNoise(row * 8.9f, 2.4f) * .17f;
                for (int x = 0; x < resolution; x++)
                {
                    bool seam = y % 16 == 0 || (x + offset) % 128 == 0;
                    float grain = Mathf.PerlinNoise(x * .016f, y * .37f) * .08f;
                    float value = seam ? .63f : boardValue + grain;
                    pixels[y * resolution + x] = new Color(value, value * .98f, value * .94f, 1);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        static void Window(Transform parent, Vector3 center, Vector2 dimensions, Material frame, Material glass)
        {
            var window = Group("ColdWindow", parent);
            window.localPosition = center;
            Box("Glass", window, Vector3.zero, new Vector3(dimensions.x, dimensions.y, .04f), glass);
            for (int i = -1; i <= 1; i++)
                Box("VerticalMullion", window, new Vector3(i * dimensions.x * .5f, 0, -.04f), new Vector3(.085f, dimensions.y + .12f, .11f), frame);
            for (int i = -1; i <= 1; i++)
                Box("HorizontalMullion", window, new Vector3(0, i * dimensions.y * .5f, -.04f), new Vector3(dimensions.x + .1f, .075f, .11f), frame);
            Box("Sill", window, new Vector3(0, -dimensions.y * .5f - .08f, -.12f), new Vector3(dimensions.x + .27f, .16f, .35f), frame);
        }

        static void UprightPiano(Transform parent, Vector3 position, Material wood, Material trim, Material paper, Material ink)
        {
            var root = Group("OldUprightPiano", parent);
            root.localPosition = position;
            Box("Cabinet", root, new Vector3(0, 1.15f, .10f), new Vector3(3.35f, 2.3f, .60f), wood, true);
            Box("TopCornice", root, new Vector3(0, 2.35f, .07f), new Vector3(3.55f, .15f, .73f), trim);
            Box("KeyboardBase", root, new Vector3(0, 1.05f, -.30f), new Vector3(3.25f, .16f, .42f), wood);
            Box("FrontPanelInset", root, new Vector3(0, 1.72f, -.215f), new Vector3(2.95f, .87f, .04f), trim);
            Box("FrontPanel", root, new Vector3(0, 1.72f, -.25f), new Vector3(2.78f, .70f, .04f), wood);
            for (int i = 0; i < 22; i++)
            {
                float x = (i - 10.5f) * .139f;
                Box("IvoryKey_" + i, root, new Vector3(x, 1.15f, -.34f), new Vector3(.132f, .055f, .32f), paper);
                if (i % 7 != 2 && i % 7 != 6 && i < 21)
                    Box("BlackKey_" + i, root, new Vector3(x + .07f, 1.20f, -.27f), new Vector3(.075f, .065f, .18f), ink);
            }
            Box("BenchSeat", root, new Vector3(0, .55f, -1.2f), new Vector3(1.10f, .15f, .48f), trim, true);
            for (int i = -1; i <= 1; i += 2)
                Box("BenchLeg", root, new Vector3(i * .43f, .25f, -1.2f), new Vector3(.11f, .5f, .40f), wood);
            var metronome = Group("Metronome", root);
            metronome.localPosition = new Vector3(.85f, 2.48f, 0);
            var body = PrimitiveFactory.Create("TaperedBody", PrimitiveType.Cylinder, metronome,
                new Vector3(0, .25f, 0), new Vector3(.34f, .25f, .26f), trim);
            body.transform.localRotation = Quaternion.Euler(0, 45, 0);
            Box("Pendulum", metronome, new Vector3(0, .27f, -.15f), new Vector3(.025f, .44f, .025f), paper).transform.localRotation = Quaternion.Euler(0, 0, -10);
            Box("Weight", metronome, new Vector3(.025f, .38f, -.17f), new Vector3(.09f, .06f, .025f), ink);
        }

        static void MusicStand(Transform parent, Vector3 position, Material wood, Material paper, Material ink, float yaw)
        {
            var root = Group("MusicStand", parent);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0, yaw, 0);
            PrimitiveFactory.Create("StandBase", PrimitiveType.Cylinder, root, new Vector3(0, .045f, 0), new Vector3(.48f, .045f, .48f), wood);
            Box("Pole", root, new Vector3(0, .85f, 0), new Vector3(.045f, 1.65f, .045f), wood);
            var tray = Group("ScoreTray", root);
            tray.localPosition = new Vector3(0, 1.65f, 0);
            tray.localRotation = Quaternion.Euler(-18, 0, 0);
            Box("Board", tray, Vector3.zero, new Vector3(.90f, .63f, .06f), wood);
            Box("Sheet", tray, new Vector3(0, .02f, -.04f), new Vector3(.73f, .51f, .013f), paper);
            for (int line = 0; line < 5; line++)
                Box("StaffLine", tray, new Vector3(0, -.09f + line * .047f, -.05f), new Vector3(.61f, .008f, .006f), ink);
            for (int note = 0; note < 5; note++)
                Box("Note", tray, new Vector3(-.22f + note * .11f, -.05f + (note % 3) * .047f, -.056f), new Vector3(.034f, .022f, .006f), ink);
        }

        static void PaperSheets(Transform parent, Vector3 position, Material paper, Material ink)
        {
            for (int i = 0; i < 3; i++)
            {
                var sheet = Group("LooseScore", parent);
                sheet.localPosition = position + new Vector3(i * .15f, i * .004f, i * -.06f);
                sheet.localRotation = Quaternion.Euler(0, i * 17 - 12, 0);
                Box("Paper", sheet, Vector3.zero, new Vector3(.38f, .008f, .53f), paper);
                for (int line = 0; line < 5; line++)
                    Box("StaffLine", sheet, new Vector3(0, .006f, -.10f + line * .032f), new Vector3(.30f, .004f, .005f), ink);
            }
        }

        static void Lamp(Transform parent, Vector3 position, Material wood, Material brass, Material glass)
        {
            var root = Group("WarmWallLamp", parent);
            root.localPosition = position;
            Box("Mount", root, new Vector3(0, .10f, .18f), new Vector3(.20f, .40f, .10f), wood);
            Box("Arm", root, new Vector3(0, .18f, 0), new Vector3(.07f, .07f, .44f), brass);
            PrimitiveFactory.Create("GlassBulb", PrimitiveType.Sphere, root, new Vector3(0, -.10f, -.15f), new Vector3(.24f, .34f, .24f), glass);
            PrimitiveFactory.Create("Shade", PrimitiveType.Cylinder, root, new Vector3(0, .12f, -.15f), new Vector3(.40f, .06f, .40f), brass);
            var light = new GameObject("WarmPool").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = new Vector3(0, -.23f, -.30f);
            light.type = LightType.Point;
            light.color = Palette.Accent;
            light.intensity = 2.8f;
            light.range = 5.2f;
            light.shadows = LightShadows.None;
        }

        static void ExitDoor(Transform parent, Vector3 position, Material wood, Material brass, Material glass)
        {
            var door = Group("ExitDoor_VisualOnly", parent);
            door.localPosition = position;
            Box("DoorPanel", door, new Vector3(0, 1.45f, -.03f), new Vector3(1.70f, 2.90f, .15f), wood);
            Box("DoorLeft", door, new Vector3(-.95f, 1.5f, -.15f), new Vector3(.20f, 3f, .30f), brass);
            Box("DoorRight", door, new Vector3(.95f, 1.5f, -.15f), new Vector3(.20f, 3f, .30f), brass);
            Box("DoorLintel", door, new Vector3(0, 3f, -.15f), new Vector3(2.1f, .22f, .30f), brass);
            Box("WarmWindow", door, new Vector3(0, 2.05f, -.12f), new Vector3(.70f, .85f, .035f), glass);
            Box("Handle", door, new Vector3(.55f, 1.22f, -.16f), new Vector3(.06f, .20f, .08f), brass);
            Box("Threshold", door, new Vector3(0, .025f, -.30f), new Vector3(1.8f, .05f, .55f), brass);
        }

        static void Lighting(Transform parent)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;
            RenderSettings.ambientIntensity = .85f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Shadow;
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 43f;
            var light = new GameObject("WarmKeyLight").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.rotation = Quaternion.Euler(43, -25, 0);
            light.type = LightType.Directional;
            light.color = Palette.KeyLight;
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .72f;
            RenderSettings.sun = light;
            var fill = new GameObject("CoolWindowBounce").AddComponent<Light>();
            fill.transform.SetParent(parent, false);
            fill.transform.localPosition = new Vector3(4.0f, 2.5f, 2.8f);
            fill.type = LightType.Point;
            fill.color = Palette.Cool;
            fill.intensity = 2.4f;
            fill.range = 9f;
            fill.shadows = LightShadows.None;

            var volume = new GameObject("GlobalVolume").AddComponent<Volume>();
            volume.transform.SetParent(parent, false);
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "MusicRoom_GrayboxLook";
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(.25f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(.20f);
            var adjustments = profile.Add<ColorAdjustments>(true);
            adjustments.saturation.Override(-4f);
            adjustments.contrast.Override(5f);
            volume.sharedProfile = profile;
        }
    }
}
