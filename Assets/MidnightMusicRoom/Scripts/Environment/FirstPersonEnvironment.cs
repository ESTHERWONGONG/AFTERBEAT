using System;
using System.Collections.Generic;
using UnityEngine;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    public static partial class SceneEnvironment
    {
        /// <summary>
        /// BC1 first-person graybox. The floor follows the supplied level, while the deliberately
        /// grouped classroom props and the reveal wall match the approved BC1-FP layout.
        /// The whole subtree can be replaced by art without touching route or combat roots.
        /// </summary>
        public static GameObject BuildFirstPerson(LevelDefinition level, float cellSize = 1.2f)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0f)
                throw new ArgumentOutOfRangeException(nameof(cellSize));

            var root = new GameObject("MusicClassroom_BC1_FirstPersonEnvironment");
            var floor = Group("Floor_BeatWood_FromLayout", root.transform);
            var walls = Group("Walls_OpaqueFirstPerson", root.transform);
            var props = Group("Props_Replaceable_BC1", root.transform);
            var lighting = Group("Lighting_BC1", root.transform);
            var guidance = Group("Route_InlaidFootfalls", root.transform);

            var plaster = PrimitiveFactory.Material("FP_Plaster_DesaturatedTeal", Palette.Wall);
            var trim = PrimitiveFactory.Material("FP_WoodWainscot", Palette.Trim);
            var wood = PrimitiveFactory.Material("FP_DarkMatteWood", Palette.Wood);
            var lightWood = PrimitiveFactory.Material("FP_WornWoodEdges", Palette.WoodLight);
            var paper = PrimitiveFactory.Material("FP_OldScorePaper", Palette.Paper);
            var ink = PrimitiveFactory.Material("FP_ScoreInk", Palette.Ink);
            var brass = PrimitiveFactory.Material("FP_AgedBrass", Palette.WoodLight);
            var coldGlass = PrimitiveFactory.Material("FP_ColdWindowGlass", Palette.Cool, .55f);
            var warmGlass = PrimitiveFactory.Material("FP_WarmLampGlass", Palette.Accent, 1.8f);
            var route = PrimitiveFactory.Material("FP_InlaidRouteMarks", Palette.WoodLight, .24f);
            var woodFloor = PrimitiveFactory.Material("FP_WoodChecker_InvertsOnBeat", Palette.Floor, .001f);
            var ceilingMaterial = PrimitiveFactory.Material("FP_Ceiling_MattePlaster", Palette.Hex("455258"));
            var woodTexture = CreateWoodTexture();
            woodFloor.SetTexture("_BaseMap", woodTexture);
            woodFloor.mainTexture = woodTexture;
            Renderer surface = CreateGenericFloor(floor, level.FootprintCells, cellSize, woodFloor);
            root.AddComponent<FloorPulse>().Configure(new[] { surface }, cellSize);

            foreach (Cell cell in level.FootprintCells)
                Box("FloorFoundation_" + cell.X + "_" + cell.Z, floor,
                    new Vector3(cell.X * cellSize, -.12f, cell.Z * cellSize),
                    new Vector3(cellSize, .22f, cellSize), wood, true);

            // Unlike the old oblique stage, every outer boundary must be opaque at child eye height.
            BuildFirstPersonBoundaries(level, walls, cellSize, plaster, trim);
            FirstPersonCeiling(root.transform, level.FootprintCells, cellSize, ceilingMaterial);
            Wall("BC1_ShortRevealPartition", walls,
                new Vector3(4.5f * cellSize, 0, 7.5f * cellSize),
                .22f, 3.9f, 4f * cellSize, plaster, trim);

            // Each prop has a named root and stays within its blocked grid footprint.
            FirstPersonPiano(props, cellSize, wood, lightWood, paper, ink, brass);
            FirstPersonBench(props, cellSize, wood, lightWood);
            FirstPersonCabinet(props, cellSize, wood, lightWood, brass);
            FirstPersonInstrumentCase(props, cellSize, wood, lightWood, brass);
            MusicStand(props, new Vector3(16f * cellSize, 0, 7f * cellSize), wood, paper, ink, -65);
            PaperSheets(props, new Vector3(1.8f * cellSize, .025f, 3.7f * cellSize), paper, ink);

            // Pane geometry sits just inside the corresponding opaque boundary, never in a route cell.
            FirstPersonWindow(props, new Vector3(-.5f * cellSize + .035f, 2.65f, 2.6f * cellSize),
                new Vector2(2.2f, 1.9f), -90, wood, coldGlass);
            FirstPersonWindow(props, new Vector3(2.0f * cellSize, 2.65f, 11.5f * cellSize - .035f),
                new Vector2(2.5f, 1.9f), 0, wood, coldGlass);
            FirstPersonWindow(props, new Vector3(16.5f * cellSize - .035f, 2.55f, 9.2f * cellSize),
                new Vector2(2.3f, 1.8f), 90, wood, coldGlass);

            FirstPersonLamp(lighting, new Vector3(5.8f * cellSize, 2.35f, 4.5f * cellSize - .06f),
                0, wood, brass, warmGlass);
            FirstPersonLamp(lighting, new Vector3(4.5f * cellSize - .13f, 2.35f, 9.0f * cellSize),
                90, wood, brass, warmGlass);
            FirstPersonLamp(lighting, new Vector3(8.5f * cellSize - .06f, 2.35f, 8.7f * cellSize),
                90, wood, brass, warmGlass);
            FirstPersonLamp(lighting, new Vector3(12.8f * cellSize, 2.35f, 12.5f * cellSize - .06f),
                0, wood, brass, warmGlass);

            Vector3 exitPosition = new Vector3(level.Exit.X * cellSize, 0, (level.Exit.Z + .5f) * cellSize - .08f);
            ExitDoor(props, exitPosition, wood, lightWood, warmGlass);
            Box("ExitThreshold_WarmLanding", props,
                new Vector3(level.Exit.X * cellSize, .018f, level.Exit.Z * cellSize),
                new Vector3(cellSize * .78f, .025f, cellSize * .78f), route);

            // A restrained line of inlaid dots explains the guided route without becoming a second grid.
            for (int z = 1; z <= 10; z++) FirstPersonFootfall(guidance, new Cell(3, z), cellSize, route);
            for (int x = 4; x <= 15; x++) FirstPersonFootfall(guidance, new Cell(x, 10), cellSize, route);
            for (int z = 11; z <= 12; z++) FirstPersonFootfall(guidance, new Cell(15, z), cellSize, route);

            Lighting(lighting);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 36f;
            FirstPersonFill(lighting, "Entrance_BlueWindowBounce", new Vector3(1.2f, 2.35f, 2.4f), Palette.Cool, 3.3f, 8.5f);
            FirstPersonFill(lighting, "Rehearsal_ReadableWarmFill", new Vector3(6.5f * cellSize, 2.4f, 9.2f * cellSize), Palette.KeyLight, 3.8f, 8f);
            FirstPersonFill(lighting, "FinalHall_ColdWindowBounce", new Vector3(15.7f * cellSize, 2.2f, 9.1f * cellSize), Palette.Cool, 3.1f, 7.5f);
            FirstPersonFill(lighting, "Exit_WarmPool", exitPosition + new Vector3(0, 1.8f, -.6f), Palette.Accent, 4.2f, 6f);
            return root;
        }

        static void FirstPersonCeiling(Transform parent, IReadOnlyCollection<Cell> cells, float size, Material material)
        {
            // A single opaque mesh closes the exact footprint. Separate top/bottom vertices keep
            // the underside normals downward, while the top can correctly block the overhead key.
            var vertices = new List<Vector3>(cells.Count * 8);
            var indices = new List<int>(cells.Count * 12);
            float half = size * .5f;
            foreach (Cell cell in cells)
            {
                float x = cell.X * size, z = cell.Z * size;
                int first = vertices.Count;
                vertices.Add(new Vector3(x - half, 3.9f, z - half));
                vertices.Add(new Vector3(x + half, 3.9f, z - half));
                vertices.Add(new Vector3(x + half, 3.9f, z + half));
                vertices.Add(new Vector3(x - half, 3.9f, z + half));
                vertices.Add(new Vector3(x - half, 4.02f, z - half));
                vertices.Add(new Vector3(x - half, 4.02f, z + half));
                vertices.Add(new Vector3(x + half, 4.02f, z + half));
                vertices.Add(new Vector3(x + half, 4.02f, z - half));
                for (int side = 0; side < 2; side++)
                {
                    int p = first + side * 4;
                    indices.Add(p); indices.Add(p + 1); indices.Add(p + 2);
                    indices.Add(p); indices.Add(p + 2); indices.Add(p + 3);
                }
            }
            var mesh = new Mesh { name = "BC1_Ceiling_ClosedFootprint" };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var ceiling = new GameObject("Ceiling_OpaqueMatte_3p9m", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            ceiling.transform.SetParent(parent, false);
            ceiling.GetComponent<MeshFilter>().sharedMesh = mesh;
            ceiling.GetComponent<MeshRenderer>().sharedMaterial = material;
            ceiling.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void BuildFirstPersonBoundaries(LevelDefinition level, Transform parent, float size, Material wall, Material trim)
        {
            var north = new Dictionary<int, List<int>>();
            var south = new Dictionary<int, List<int>>();
            var east = new Dictionary<int, List<int>>();
            var west = new Dictionary<int, List<int>>();
            foreach (Cell cell in level.FootprintCells)
            {
                if (!level.IsInsideFootprint(cell + new Cell(0, 1))) AddBoundary(north, cell.Z * 2 + 1, cell.X);
                if (!level.IsInsideFootprint(cell + new Cell(0, -1))) AddBoundary(south, cell.Z * 2 - 1, cell.X);
                if (!level.IsInsideFootprint(cell + new Cell(1, 0))) AddBoundary(east, cell.X * 2 + 1, cell.Z);
                if (!level.IsInsideFootprint(cell + new Cell(-1, 0))) AddBoundary(west, cell.X * 2 - 1, cell.Z);
            }
            MakeRuns(north, parent, size, true, 1, 3.9f, "FP_North", wall, trim);
            MakeRuns(south, parent, size, true, -1, 3.9f, "FP_South", wall, trim);
            MakeRuns(east, parent, size, false, 1, 3.9f, "FP_East", wall, trim);
            MakeRuns(west, parent, size, false, -1, 3.9f, "FP_West", wall, trim);
        }

        static void FirstPersonPiano(Transform parent, float size, Material wood, Material edge,
            Material paper, Material ink, Material brass)
        {
            var piano = Group("BC1_Piano_Replaceable_1x4_Height3p2", parent);
            piano.localPosition = new Vector3(0, 0, 1.5f * size);
            piano.localRotation = Quaternion.Euler(0, -90, 0);
            float width = size * 3.8f;
            Box("Cabinet", piano, new Vector3(0, 1.55f, .03f), new Vector3(width, 3.1f, size * .70f), wood, true);
            Box("TopCornice", piano, new Vector3(0, 3.14f, .03f), new Vector3(width + .10f, .12f, size * .77f), edge);
            Box("UpperInsetFrame", piano, new Vector3(0, 2.17f, -size * .34f), new Vector3(width * .91f, 1.13f, .055f), edge);
            Box("UpperInset", piano, new Vector3(0, 2.17f, -size * .37f), new Vector3(width * .86f, .99f, .035f), wood);
            Box("KeyBed", piano, new Vector3(0, 1.15f, -size * .34f), new Vector3(width * .97f, .17f, size * .34f), edge);
            for (int i = 0; i < 26; i++)
            {
                float x = (i - 12.5f) * width * .0355f;
                Box("IvoryKey_" + i, piano, new Vector3(x, 1.27f, -size * .34f),
                    new Vector3(width * .032f, .06f, size * .31f), paper);
                if (i < 25 && i % 7 != 2 && i % 7 != 6)
                    Box("BlackKey_" + i, piano, new Vector3(x + width * .017f, 1.32f, -size * .27f),
                        new Vector3(width * .019f, .055f, size * .16f), ink);
            }
            for (int i = -1; i <= 1; i += 2)
                Box("Pedal_" + i, piano, new Vector3(i * .16f, .14f, -size * .39f),
                    new Vector3(.09f, .07f, .20f), brass);
            var score = Group("PianoScore", piano);
            score.localPosition = new Vector3(-.25f, 1.80f, -size * .39f);
            score.localRotation = Quaternion.Euler(-12, 0, 0);
            Box("ScoreSheet", score, Vector3.zero, new Vector3(.88f, .62f, .018f), paper);
            for (int row = 0; row < 5; row++)
                Box("Staff_" + row, score, new Vector3(0, -.08f + row * .052f, -.015f), new Vector3(.72f, .008f, .006f), ink);
            var metronome = Group("PianoTop_Metronome_StaticPlaceholder", piano);
            metronome.localPosition = new Vector3(width * .32f, 3.22f, 0);
            Box("Foot", metronome, Vector3.zero, new Vector3(.34f, .06f, .25f), edge);
            var body = PrimitiveFactory.Create("WoodBody", PrimitiveType.Cylinder, metronome,
                new Vector3(0, .24f, 0), new Vector3(.26f, .22f, .21f), wood);
            body.transform.localRotation = Quaternion.Euler(0, 45, 0);
            Box("Pendulum", metronome, new Vector3(0, .28f, -.13f), new Vector3(.022f, .38f, .022f), brass)
                .transform.localRotation = Quaternion.Euler(0, 0, -12);
        }

        static void FirstPersonBench(Transform parent, float size, Material wood, Material edge)
        {
            var bench = Group("BC1_PianoBench_Replaceable_1x2_Height1", parent);
            bench.localPosition = new Vector3(size, 0, size * 2.5f);
            Box("Seat", bench, new Vector3(0, .91f, 0), new Vector3(size * .86f, .18f, size * 1.86f), edge, true);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Box("Leg", bench, new Vector3(x * size * .32f, .43f, z * size * .75f),
                        new Vector3(.13f, .86f, .13f), wood, true);
        }

        static void FirstPersonCabinet(Transform parent, float size, Material wood, Material edge, Material brass)
        {
            var cabinet = Group("BC1_LowPianoCabinet_Replaceable_5x1_Height0p8", parent);
            cabinet.localPosition = new Vector3(size * 2f, 0, size * 11f);
            float width = size * 4.94f, depth = size * .94f;
            Box("Body", cabinet, new Vector3(0, .38f, 0), new Vector3(width, .76f, depth), wood, true);
            Box("Top", cabinet, new Vector3(0, .78f, 0), new Vector3(width, .04f, depth), edge);
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * size * .98f;
                Box("Panel_" + i, cabinet, new Vector3(x, .42f, -depth * .505f),
                    new Vector3(size * .84f, .54f, .025f), edge);
                Box("Handle_" + i, cabinet, new Vector3(x + size * .29f, .43f, -depth * .535f),
                    new Vector3(.045f, .12f, .035f), brass);
            }
        }

        static void FirstPersonInstrumentCase(Transform parent, float size, Material wood, Material edge, Material brass)
        {
            var instrumentCase = Group("BC1_InstrumentCase_Replaceable_4x2_Height0p8", parent);
            instrumentCase.localPosition = new Vector3(size * 6.5f, 0, size * 6.5f);
            // Leave a small physical gap beside the new partition at x=4.5 grid units.
            float width = size * 3.78f, depth = size * 1.92f;
            Box("CaseBody", instrumentCase, new Vector3(0, .37f, 0), new Vector3(width, .72f, depth), wood, true);
            Box("CaseLid", instrumentCase, new Vector3(0, .76f, 0), new Vector3(width, .08f, depth), edge);
            for (int x = -1; x <= 1; x += 2)
            {
                Box("ReinforcedBand", instrumentCase, new Vector3(x * width * .33f, .41f, 0),
                    new Vector3(.12f, .79f, depth + .015f), edge);
                Box("Latch", instrumentCase, new Vector3(x * width * .32f, .48f, depth * .51f),
                    new Vector3(.15f, .19f, .045f), brass);
            }
            Box("CarryingHandle", instrumentCase, new Vector3(0, .39f, depth * .525f),
                new Vector3(.48f, .08f, .06f), brass);
        }

        static void FirstPersonWindow(Transform parent, Vector3 position, Vector2 dimensions,
            float yaw, Material wood, Material glass)
        {
            var mount = Group("BC1_WindowMount", parent);
            mount.localPosition = position;
            mount.localRotation = Quaternion.Euler(0, yaw, 0);
            Window(mount, Vector3.zero, dimensions, wood, glass);
        }

        static void FirstPersonLamp(Transform parent, Vector3 position, float yaw,
            Material wood, Material brass, Material glass)
        {
            var mount = Group("BC1_LampMount", parent);
            mount.localPosition = position;
            mount.localRotation = Quaternion.Euler(0, yaw, 0);
            Lamp(mount, Vector3.zero, wood, brass, glass);
        }

        static void FirstPersonFootfall(Transform parent, Cell cell, float size, Material material)
        {
            var mark = PrimitiveFactory.Create("RouteLanding_" + cell.X + "_" + cell.Z,
                PrimitiveType.Cylinder, parent, new Vector3(cell.X * size, .009f, cell.Z * size),
                new Vector3(.105f, .007f, .105f), material);
            mark.transform.localRotation = Quaternion.identity;
        }

        static void FirstPersonFill(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
