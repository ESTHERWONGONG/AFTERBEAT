using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    // Insert floor modules; translate existing rooms and props without scaling meshes or UVs.
    public static class ClockyardRouteGeometry
    {
        public const int NorthInsertCells=16, EastInsertCells=33, TurnNorthCells=5;
        public const float NorthCutCell=5.5f, EastCutCell=8.5f;
        public const float StairStartCell=33.5f, StairEndCell=41.5f, LowerDrop=3.6f;
        public const int StairSteps=32;
        public static Vector3 StairCheckpointWorld=>FreeRhythmCombatController.ClockyardOrigin+new Vector3(32.75f*1.2f,0,31*1.2f);
        public static Bounds StairCheckpointBounds=>new Bounds(StairCheckpointWorld,new Vector3(1.2f,2,2.6f));
        public static readonly Cell BossCell=new Cell(16,10), ExitCell=new Cell(19,14);
        public static float FloorHeight(float expandedLocalX,float size=1.2f)
        {
            float x=expandedLocalX/size;
            if(x<StairStartCell)return 0;
            if(x>=StairEndCell)return -LowerDrop;
            int step=Mathf.Clamp(Mathf.FloorToInt((x-StairStartCell)/(StairEndCell-StairStartCell)*StairSteps),0,StairSteps-1);
            return -(step+1)*(LowerDrop/StairSteps);
        }
        public static Vector3 PlaceExpanded(Vector3 p,float size=1.2f){p.y+=FloorHeight(p.x,size);return p;}
        public static bool IsStairCell(Cell c)=>c.X>=34&&c.X<=41&&c.Z>=30&&c.Z<=32;
        public static Cell Expand(Cell c)=>new Cell(c.X+(c.X>EastCutCell?EastInsertCells:0),c.Z+(c.Z>NorthCutCell||c.X>EastCutCell?NorthInsertCells:0)+(c.X>EastCutCell?TurnNorthCells:0));
        public static Vector3 ExpandLocal(Vector3 p,float cellSize=1.2f)
        {
            bool lowerRoom=p.x>EastCutCell*cellSize;
            if(p.x>EastCutCell*cellSize)p.x+=EastInsertCells*cellSize;
            if(p.z>NorthCutCell*cellSize||lowerRoom)p.z+=NorthInsertCells*cellSize;
            if(lowerRoom)p.z+=TurnNorthCells*cellSize;
            return PlaceExpanded(p,cellSize);
        }
        public static Vector3 OriginalCell(Vector3 expandedLocal,float cellSize=1.2f)
        {
            var p=expandedLocal/cellSize;
            bool lower=p.x>EastCutCell+EastInsertCells;
            p.x=lower?p.x-EastInsertCells:Mathf.Min(p.x,EastCutCell);
            p.z=lower?p.z-NorthInsertCells-TurnNorthCells:p.z>NorthCutCell+NorthInsertCells?p.z-NorthInsertCells:Mathf.Min(p.z,NorthCutCell);
            return p;
        }
        public static LevelDefinition Expand(LevelDefinition source)
        {
            var floor=new HashSet<Cell>(source.FootprintCells.Select(Expand));
            for(int x=11;x<=20;x++)for(int z=5;z<=14;z++)floor.Add(Expand(new Cell(x,z)));
            foreach(var c in source.FootprintCells)
            {
                // Continue only existing open three-cell passage edges, not arbitrary bounding rectangles.
                if(c.Z==5&&source.IsInsideFootprint(c+new Cell(0,1)))
                    for(int i=1;i<=NorthInsertCells;i++)floor.Add(new Cell(Expand(c).X,c.Z+i));
                if(c.X==8&&source.IsInsideFootprint(c+new Cell(1,0)))
                {
                    for(int x=9;x<=28;x++)floor.Add(new Cell(x,Expand(c).Z));
                    for(int x=29;x<=41;x++)floor.Add(new Cell(x,Expand(c).Z+TurnNorthCells));
                }
            }
            // Widen the existing 24m gallery to five original 1.2m tiles (6m); recessed cover remains true floor.
            for(int x=9;x<=28;x++)for(int z=24;z<=28;z++)floor.Add(new Cell(x,z));
            for(int x=14;x<=15;x++)floor.Add(new Cell(x,23));
            for(int x=20;x<=21;x++)floor.Add(new Cell(x,29));
            for(int x=26;x<=28;x++)for(int z=28;z<=32;z++)floor.Add(new Cell(x,z));
            // Logical footprint of the new square. Real E slabs/gaps are built by ClockyardBeatStairRoute.
            for(int x=25;x<=33;x++)for(int z=24;z<=32;z++)floor.Add(new Cell(x,z));
            var walls=new List<CellEdge>();
            foreach(var edge in source.Barriers)
            {
                var a=Expand(edge.From);var b=Expand(edge.To);
                if(a.ManhattanDistance(b)!=1)throw new InvalidOperationException("A route insert crosses an authored solid barrier; review that layout first.");
                walls.Add(new CellEdge(a,b));
            }
            return new LevelDefinition(floor,source.Obstacles.Select(Expand),Expand(source.Start),Expand(ExitCell),
                source.EnemySpawns.Select(s=>new EnemySpawn(Expand(s.Cell.X>=11?BossCell:s.Cell),s.Kind)),walls);
        }
    }
}
