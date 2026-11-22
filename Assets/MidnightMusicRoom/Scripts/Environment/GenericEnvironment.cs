using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    public static partial class SceneEnvironment
    {
        /// <summary>
        /// Data-driven fallback for edited LevelLayout assets. Visual footprint, wall boundaries,
        /// blockers and goal all come from the same LevelDefinition as the simulation.
        /// Per-cell quads share world UVs; FloorPulse aligns the alternating wood checker to logical cells.
        /// </summary>
        public static GameObject BuildGeneric(LevelDefinition level, float cellSize = 1.2f)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0f)
                throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be finite and positive.");

            var root = new GameObject("MusicClassroom_DataDrivenTemporaryEnvironment");
            var floorParent = Group("ContinuousWoodFloor_FromLayout", root.transform);
            var walls = Group("BoundaryWalls_FromLayout", root.transform);
            var obstacles = Group("Obstacles_FromLayout", root.transform);
            var lights = Group("Lighting", root.transform);
            var floorMat = PrimitiveFactory.Material("Floor_LayoutContinuousWood", Palette.Floor, .001f);
            Texture2D texture = CreateWoodTexture();
            floorMat.SetTexture("_BaseMap", texture);
            floorMat.mainTexture = texture;
            var wallMat = PrimitiveFactory.Material("LayoutWall_TealPlaster", Palette.Wall);
            var trimMat = PrimitiveFactory.Material("LayoutWall_WoodTrim", Palette.Trim);
            var obstacleMat = PrimitiveFactory.Material("LayoutObstacle_MatteWood", Palette.Wood);
            var obstacleTrim = PrimitiveFactory.Material("LayoutObstacle_Trim", Palette.WoodLight);
            var goalMat = PrimitiveFactory.Material("LayoutGoal_WarmGlow", Palette.Accent, 1.5f);

            Renderer surface = CreateGenericFloor(floorParent, level.FootprintCells, cellSize, floorMat);
            root.AddComponent<FloorPulse>().Configure(new[] { surface }, cellSize);

            foreach (Cell cell in level.FootprintCells)
            {
                Vector3 center = new Vector3(cell.X * cellSize, 0, cell.Z * cellSize);
                // A thin solid slab for every footprint cell; the upper surface is the shared-UV mesh above.
                Box("FloorSlab_" + cell.X + "_" + cell.Z, floorParent, center + Vector3.down * .12f,
                    new Vector3(cellSize, .22f, cellSize), obstacleMat, true);
            }

            // Merge straight edges into wall runs rather than creating a separate wall for every grid cell.
            BuildBoundaryRuns(level, walls, cellSize, wallMat, trimMat);

            foreach (Cell cell in level.Obstacles)
            {
                var obstacle = Group("BlockedCell_" + cell.X + "_" + cell.Z, obstacles);
                obstacle.localPosition = new Vector3(cell.X * cellSize, 0, cell.Z * cellSize);
                float width = cellSize * .83f;
                float height = cellSize * .8f;
                Box("PlaceholderFurniture", obstacle, Vector3.up * height * .5f,
                    new Vector3(width, height, width), obstacleMat, true);
                Box("TopTrim", obstacle, Vector3.up * (height + .025f),
                    new Vector3(width + .04f, .05f, width + .04f), obstacleTrim);
                Box("InsetFront", obstacle, new Vector3(0, height * .56f, -width * .505f),
                    new Vector3(width * .74f, height * .58f, .025f), obstacleTrim);
            }

            var exit = Group("ExitMarker_FromLayout", root.transform);
            exit.localPosition = new Vector3(level.Exit.X * cellSize, 0, level.Exit.Z * cellSize);
            float inset = cellSize * .39f;
            float lineWidth = cellSize * .045f;
            Box("GoalEdge_North", exit, new Vector3(0, .028f, inset), new Vector3(inset * 2, .035f, lineWidth), goalMat);
            Box("GoalEdge_South", exit, new Vector3(0, .028f, -inset), new Vector3(inset * 2, .035f, lineWidth), goalMat);
            Box("GoalEdge_West", exit, new Vector3(-inset, .028f, 0), new Vector3(lineWidth, .035f, inset * 2), goalMat);
            Box("GoalEdge_East", exit, new Vector3(inset, .028f, 0), new Vector3(lineWidth, .035f, inset * 2), goalMat);
            // Rear posts frame the goal without blocking the walkable goal cell.
            for (int side = -1; side <= 1; side += 2)
                Box("GoalPost", exit, new Vector3(side * inset, cellSize * .55f, inset),
                    new Vector3(lineWidth * 1.5f, cellSize * 1.1f, lineWidth * 1.5f), goalMat);
            Box("GoalLintel", exit, new Vector3(0, cellSize * 1.1f, inset),
                new Vector3(inset * 2 + lineWidth, lineWidth * 1.5f, lineWidth * 1.5f), goalMat);

            Lighting(lights);
            return root;
        }

        static Renderer CreateGenericFloor(Transform parent, IReadOnlyCollection<Cell> cells, float size, Material material)
        {
            var vertices = new List<Vector3>(cells.Count * 4);
            var uv = new List<Vector2>(cells.Count * 4);
            var indices = new List<int>(cells.Count * 6);
            float half = size * .5f;
            foreach (Cell cell in cells)
            {
                float x = cell.X * size, z = cell.Z * size;
                int first = vertices.Count;
                Vector3[] quad = {
                    new Vector3(x-half,0,z-half), new Vector3(x-half,0,z+half),
                    new Vector3(x+half,0,z+half), new Vector3(x+half,0,z-half)
                };
                foreach (Vector3 vertex in quad)
                {
                    vertices.Add(vertex);
                    uv.Add(new Vector2(vertex.x / 6.4f, vertex.z / 6.4f));
                }
                indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
            }
            var mesh = new Mesh { name = "EditedLayout_ContinuousFloor" };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var obj = new GameObject("WoodSurface_FromLayout_BeatChecker", typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        static void BuildBoundaryRuns(LevelDefinition level, Transform parent, float size, Material wall, Material trim)
        {
            // Keys describe edge coordinate in half-cell units, and values are along-edge cell centers.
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
            MakeRuns(north, parent, size, true, 1, 5.6f, "North", wall, trim);
            MakeRuns(south, parent, size, true, -1, .20f, "SouthLensLip", wall, trim);
            MakeRuns(east, parent, size, false, 1, 3.7f, "East", wall, trim);
            MakeRuns(west, parent, size, false, -1, 3.7f, "West", wall, trim);
        }

        static void AddBoundary(Dictionary<int, List<int>> groups, int edge, int along)
        {
            List<int> list;
            if (!groups.TryGetValue(edge, out list)) { list = new List<int>(); groups.Add(edge, list); }
            list.Add(along);
        }

        static void MakeRuns(Dictionary<int, List<int>> groups, Transform parent, float size,
            bool horizontal, int outward, float height, string direction, Material wall, Material trim)
        {
            const float thickness = .22f;
            foreach (KeyValuePair<int, List<int>> group in groups)
            {
                group.Value.Sort();
                int start = group.Value[0], last = start;
                for (int i = 1; i <= group.Value.Count; i++)
                {
                    if (i < group.Value.Count && group.Value[i] == last + 1) { last = group.Value[i]; continue; }
                    float length = (last - start + 1) * size;
                    float along = (start + last) * .5f * size;
                    float across = group.Key * .5f * size + outward * thickness * .5f;
                    Vector3 position = horizontal ? new Vector3(along, 0, across) : new Vector3(across, 0, along);
                    string name = direction + "Boundary_" + group.Key + "_" + start;
                    if (height < .5f)
                        Box(name, parent, position + Vector3.up * height * .5f,
                            horizontal ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length), trim, true);
                    else
                        Wall(name, parent, position, horizontal ? length : thickness, height,
                            horizontal ? thickness : length, wall, trim);
                    if (i < group.Value.Count) start = last = group.Value[i];
                }
            }
        }
    }
}
