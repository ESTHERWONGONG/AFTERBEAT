using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>Replaceable art only. The approved grid and the independent combat arena retain their own rules.</summary>
    public static class ClockyardEnvironment
    {
        public static readonly Color Stone = Palette.Hex("596575"), Wall = Palette.Hex("364350"), Edge = Palette.Hex("73808A");
        public static readonly Color Linen = Palette.Hex("BAAE96"), Iron = Palette.Hex("282F33"), Brass = Palette.Hex("9A7651");
        public static readonly Color Shadow = Palette.Hex("1B2B3E"), Gold = Palette.Hex("F9BC6C"), Moon = Palette.Hex("9AB8D5");

        public static GameObject BuildLevel(LevelDefinition level, float cellSize) => BuildLevel(level, cellSize, false);

        public static GameObject BuildLevel(LevelDefinition level, float cellSize, bool connected)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if(connected)level=ClockyardRouteGeometry.Expand(level);
            Vector3 P(Vector3 p)=>connected?ClockyardRouteGeometry.ExpandLocal(p,cellSize):p;
            var routeExit=connected?ClockyardRouteGeometry.Expand(ClockyardRouteGeometry.ExitCell):new Cell(15,12);
            var b = new Builder(connected ? "Clockyard_SixRegions" : "Clockyard_ApprovedGrid_Art", cellSize);
            b.Floor(level.FootprintCells);
            foreach (var c in level.FootprintCells)
            {
                foreach (var d in new[] { new Cell(1, 0), new Cell(-1, 0), new Cell(0, 1), new Cell(0, -1) })
                    if (!level.IsInsideFootprint(c + d))
                    {
                        if (connected && ((c.Z == -2 && d.Z < 0 && c.X >= 2 && c.X <= 4) ||
                            (c.Z == routeExit.Z && c.X == routeExit.X && d.Z > 0))) continue;
                        if(connected&&(ClockyardBeatStairRoute.ReplacedCell(c)||ClockyardBossHallLayout.OldHallCell(c.X)))continue;
                        var p = new Vector3((c.X + d.X * .5f) * cellSize, connected?ClockyardRouteGeometry.FloorHeight((c.X+.4999f)*cellSize,cellSize):0, (c.Z + d.Z * .5f) * cellSize);
                        bool extendedWall=connected&&((c.X==2&&d.X<0&&c.Z>=6&&c.Z<=21)||(c.Z==27&&d.Z>0&&c.X>=9&&c.X<=28));
                        bool turnWall=connected&&((c.X>=26&&c.X<=33&&c.Z>=28&&c.Z<=32)||(c.X==28&&d.X>0&&c.Z>=25&&c.Z<=27));
                        bool mechanismWall=connected&&c.X>=9&&c.X<=28&&c.Z>=23&&c.Z<=29;
                        bool tall = mechanismWall || turnWall || extendedWall || c.X == 0 && d.X < 0 && c.Z >= -2 && c.Z <= 4 || c.X == 6 && d.X > 0 && c.Z >= 1 && c.Z <= 4;
                        b.Boundary(p, d.X != 0 ? 90 : 0, cellSize, connected&&c.X>=34?6.2f:tall ? 5.8f : 1.05f);
                    }
            }
            // The reveal partition remains genuinely opaque and collidable on the existing barrier edges.
            b.WallPanel("WallSegment_RevealPartition", P(new Vector3(4.5f * cellSize, 0, 7.5f * cellSize)), new Vector3(.3f, 4.4f, 4 * cellSize));
            b.Arch("01_EntranceArch", P(new Vector3(3 * cellSize, 0, 4.65f * cellSize)), 0, .89f);
            b.CoveredMarker("BC1_01_TallShroudedShrine", P(new Vector3(0, 0, 1.7f * cellSize)), -90, new Vector3(3.8f, 4.3f, .98f));
            b.Table("BC1_01_OfferingTable", P(new Vector3(cellSize, 0, 2.5f * cellSize)), -90, new Vector3(2.15f, .8f, 1.02f));
            b.Table("BC1_02_PrayerCabinet", P(new Vector3(2 * cellSize, 0, 11 * cellSize)), 0, new Vector3(5.7f, .8f, 1.02f));
            b.Table("BC1_03_ReliquaryTable", P(new Vector3(6.5f * cellSize, 0, 6.5f * cellSize)), 0, new Vector3(4.55f, .8f, 2.15f));
            if(!connected)b.CoveredMarker("BC1_06_SmallMarker", P(new Vector3(16 * cellSize, 0, 7 * cellSize)), 0, new Vector3(.95f, 2.6f, .95f));
            b.Arch("04_ChurchThreshold", P(new Vector3(10.5f * cellSize, 0, 10 * cellSize)), 90, .89f);
            b.Facade(P(new Vector3((connected?18:14) * cellSize, 0, (connected?14.55f:12.55f) * cellSize))+(connected?ClockyardBossHallLayout.ExitShift:Vector3.zero), 0, 7.2f, 10.8f);
            if (connected)
            {
                // The threshold arch has a 3.2m opening and a 4.27m inner crown.
                var middleGate=b.Exit(P(new Vector3(10.5f*cellSize,0,10*cellSize)),90,3.18f,4.24f,.10f);
                middleGate.transform.parent.name="04_ThresholdDoors";
            }
            var sideGate=b.Exit(P(new Vector3((connected?19:15) * cellSize, 0, (connected?14.38f:12.38f) * cellSize))+(connected?ClockyardBossHallLayout.ExitShift:Vector3.zero), 0);
            if (connected) sideGate.transform.parent.name="06_SideDoors";
            if (!connected)
            {
                b.Symbol(P(new Vector3(3 * cellSize, .018f, 1.2f * cellSize)), new Vector3(90, 0, 0), 1.45f, b.inlay);
                b.Symbol(P(new Vector3(7.2f * cellSize, .018f, 9 * cellSize)), new Vector3(90, 0, 0), 1.55f, b.inlay);
                b.Symbol(P(new Vector3(14.3f * cellSize, .018f, 9.1f * cellSize)), new Vector3(90, 0, 0), 1.75f, b.inlay);
            }
            b.Banner(P(new Vector3(.3f, 4.2f, 3.6f)), -90, 1.0f, 2.5f);
            b.Banner(P(new Vector3(1.3f, 4.0f, 13.6f)), 0, .9f, 2.5f);
            b.Banner(P(new Vector3(connected?20.2f:15.4f, connected?6.0f:6.3f, connected?17.4f:15.0f)), 0, 1.1f, 3.1f);
            b.Lantern(P(new Vector3(1.3f, 3.4f, 4.5f)));
            b.Lantern(P(new Vector3(11.6f, 3.8f, 12.2f)));
            b.Louver(P(new Vector3(5.3f, 3.5f, 9.9f)), 90);
            b.Shaft(P(new Vector3(10.1f, .04f, 11.1f)), new Vector3(-4.5f, 8, -2.0f), 3.1f, Gold, .10f);
            if (connected) { b.ConnectedRoomLights(); b.ExtendedPassageDetails(); b.DownstairsHall(); }
            else
            {
                b.Lighting(new Vector3(9.0f, 7.8f, 10.0f), new Vector3(9.2f, 0, 11.2f));
                b.Backgrounds(new Vector3(2.7f, 0, 46));
            }
            if (connected) { ClockyardSurfaceFinish.Attach(b.root); ClockyardMusicalAccents.Attach(b.root); ClockyardDetailPass.Attach(b.root); ClockyardBossHallExpansion.Build(b.root); }
            return b.root;
        }

        public static GameObject BuildFree(out Renderer exitPanel)
        {
            var b = new Builder("Clockyard_FreeCombat_Art", 1.2f);
            var cells = new List<Cell>();
            for (int x = ClockyardCourtyardLayout.MinCellX; x < ClockyardCourtyardLayout.MaxCellXExclusive; x++)
                for (int z = ClockyardCourtyardLayout.MinCellZ; z < ClockyardCourtyardLayout.MaxCellZExclusive; z++) cells.Add(new Cell(x, z));
            // Whole original 1.2m tiles extend the teaching approach; the north door/route stay fixed.
            b.floorOffset = new Vector3(.6f, 0, .6f); b.Floor(cells); b.floorOffset = Vector3.zero;
            b.WallPanel("WallSegment_FreeSouth", new Vector3(0, 0, -18.15f), new Vector3(17.1f, 1.05f, .3f));
            b.WallPanel("WallSegment_FreeWest", new Vector3(-8.55f, 0, -3), new Vector3(.3f, 5.8f, 30.3f));
            for (int i = 0; i < 25; i++) b.Boundary(new Vector3(8.53f, 0, -17.4f + i * 1.2f), 90, 1.2f, 1.05f);
            b.WallPanel("WallSegment_FreeNorthLeft", new Vector3(-4.8f, 0, 12.15f), new Vector3(7.2f, 6.2f, .3f));
            b.WallPanel("WallSegment_FreeNorthRight", new Vector3(4.8f, 0, 12.15f), new Vector3(7.2f, 6.2f, .3f));
            b.WallPanel("FreeNorthBoundary", new Vector3(0, 0, 12.15f), new Vector3(2.4f, 4.8f, .3f));
            b.CoveredMarker("BC1_FreePianoReplacement", new Vector3(-7.2f, 0, 3.2f), -90, new Vector3(3.4f, 4.3f, 1.55f));
            b.Table("BC1_FreeBenchReplacement", new Vector3(-7.2f, 0, -.9f), -90, new Vector3(1.45f, .7f, 1.02f));
            b.Table("BC1_FreeCabinetReplacement", new Vector3(7.5f, 0, 6.3f), 90, new Vector3(3.0f, 1.3f, 1.14f));
            b.Arch("01_FreeEntryArch", new Vector3(0, 0, 1.6f), 0, 1.0f);
            b.Facade(new Vector3(0, 0, 12.27f), 0, 12.2f, 12.6f);
            exitPanel = b.Exit(new Vector3(0, 0, 11.94f), 0);
            b.Symbol(new Vector3(0, .018f, -.6f), new Vector3(90, 0, 0), 1.6f, b.inlay);
            b.Symbol(new Vector3(0, .018f, 7.3f), new Vector3(90, 0, 0), 2.4f, b.inlay);
            b.Banner(new Vector3(-8.34f, 4.6f, -.6f), -90, 1.05f, 2.9f);
            b.Banner(new Vector3(-8.34f, 4.6f, 7.8f), -90, 1.05f, 2.9f);
            b.Banner(new Vector3(-3.5f, 6.6f, 11.93f), 0, 1.25f, 3.7f);
            b.Banner(new Vector3(3.5f, 6.6f, 11.93f), 0, 1.25f, 3.7f);
            b.Lantern(new Vector3(-3.7f, 3.8f, 1.6f));
            b.Lantern(new Vector3(3.7f, 3.8f, 1.6f));
            b.Lantern(new Vector3(-4.0f, 4.4f, 9.2f));
            b.Louver(new Vector3(-8.25f, 3.2f, 6.2f), 90);
            b.Shaft(new Vector3(-1.5f, .04f, 5.6f), new Vector3(-6, 9, -2.5f), 3.4f, Gold, .08f);
            b.Lighting(new Vector3(-4.5f, 8.5f, 5.2f), new Vector3(0, 0, 6.2f));
            b.ExtendedTeachingApproach();
            b.Backgrounds(new Vector3(15, 0, 47));
            b.root.AddComponent<ClockyardStageLook>();
            ClockyardSurfaceFinish.Attach(b.root);
            ClockyardMusicalAccents.Attach(b.root);
            ClockyardDetailPass.Attach(b.root);
            return b.root;
        }

        sealed class Builder
        {
            public readonly GameObject root;
            readonly Transform geometry, props, lights, backdrops;
            readonly ClockyardBeatRig beat;
            readonly float size;
            readonly bool tiered;
            readonly Material stone, wall, edge, linen, metal, brass, wax, flame, wood, dark;
            public readonly Material inlay;
            public Vector3 floorOffset;

            public Builder(string name, float cellSize)
            {
                root = new GameObject(name); size = cellSize; tiered=name=="Clockyard_SixRegions";
                geometry = Group("01_StaticArchitecture", root.transform); props = Group("02_ReplaceableProps", root.transform);
                lights = Group("03_Lighting", root.transform); backdrops = Group("04_DistantScenery_NoCollision", root.transform);
                beat = root.AddComponent<ClockyardBeatRig>();
                stone = Mat("CY_FloorStone", Stone); wall = Mat("CY_BlueAshlar", Wall); edge = Mat("CY_WornEdges", Edge);
                linen = Mat("CY_DustyLinen", Linen); metal = Mat("CY_BlackIron", Iron); brass = Mat("CY_AgedBronze", Brass);
                wax = Mat("CY_IvoryWax", Palette.Hex("D6C5A3")); flame = Mat("CY_WarmFlame", Gold, 3.2f);
                wood = Mat("CY_DarkOak", Palette.Hex("3D3430")); dark = Mat("CY_NicheDark", Shadow * .4f);
                inlay = Mat("CY_RitualInlay", Palette.Hex("887D68"), .08f);
                stone.mainTexture = StoneTexture(false); wall.mainTexture = StoneTexture(true); edge.mainTexture = StoneGrainTexture();
                linen.mainTexture = LinenTexture(); stone.EnableKeyword("_EMISSION");
                brass.SetFloat("_Metallic", .62f); brass.SetFloat("_Smoothness", .28f);
                linen.SetFloat("_Cull", 0);
            }

            public void Floor(IReadOnlyCollection<Cell> cells)
            {
                var verts = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
                void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool vertical=false)
                {
                    int n=verts.Count;
                    foreach(var p in new[]{a,b,c,d}){verts.Add(p);uv.Add(vertical?new Vector2(p.z/2.4f,p.y/2.4f):new Vector2(p.x/2.4f,p.z/2.4f));}
                    tris.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                }
                foreach (var c in cells)
                {
                    if(tiered&&(ClockyardBeatStairRoute.ReplacedCell(c)||ClockyardBossHallLayout.OldHallCell(c.X)))continue;
                    float x=c.X*size+floorOffset.x,z=c.Z*size+floorOffset.z,h=size*.5f;
                    if(tiered&&ClockyardRouteGeometry.IsStairCell(c))
                    {
                        // Four 30cm treads per original floor cell. Real 11.25cm risers stay below existing CC.stepOffset=.12.
                        for(int i=0;i<4;i++)
                        {
                            float a=x-h+i*size*.25f,b=a+size*.25f;
                            float y=ClockyardRouteGeometry.FloorHeight((a+b)*.5f,size);
                            Quad(new Vector3(a,y,z-h),new Vector3(a,y,z+h),new Vector3(b,y,z+h),new Vector3(b,y,z-h));
                            float previous=ClockyardRouteGeometry.FloorHeight(a-.0001f,size);
                            if(previous>y+.00001f)Quad(new Vector3(a,previous,z-h),new Vector3(a,previous,z+h),new Vector3(a,y,z+h),new Vector3(a,y,z-h),true);
                        }
                    }
                    else
                    {
                        float y=tiered?ClockyardRouteGeometry.FloorHeight(x,size):0;
                        Quad(new Vector3(x-h,y,z-h),new Vector3(x-h,y,z+h),new Vector3(x+h,y,z+h),new Vector3(x+h,y,z-h));
                    }
                }
                var mesh = new Mesh { name = "Clockyard_ExactFootprint_StoneFloor" };
                mesh.SetVertices(verts); mesh.SetUVs(0,uv); mesh.SetTriangles(tris,0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                var floor=MeshObject("StoneFloor",geometry,mesh,stone);floor.AddComponent<MeshCollider>().sharedMesh=mesh;
                root.AddComponent<FloorPulse>().ConfigureStone(new[]{floor.GetComponent<Renderer>()},Stone,size);
                foreach(var c in cells)
                {
                    if(tiered&&(ClockyardBeatStairRoute.ReplacedCell(c)||ClockyardBossHallLayout.OldHallCell(c.X)))continue;
                    float y=tiered?ClockyardRouteGeometry.FloorHeight((c.X+.4999f)*size,size):0;
                    Cube("Foundation",geometry,new Vector3(c.X*size,y-.31f,c.Z*size)+floorOffset,new Vector3(size,.60f,size),wall);
                }
                var footprint=new HashSet<Cell>(cells);
                foreach(var c in cells)foreach(var d in new[]{new Cell(1,0),new Cell(-1,0),new Cell(0,1),new Cell(0,-1)})if(!footprint.Contains(c+d))
                {
                    if(tiered&&(ClockyardBeatStairRoute.ReplacedCell(c)||ClockyardBossHallLayout.OldHallCell(c.X)))continue;
                    float y=tiered?ClockyardRouteGeometry.FloorHeight((c.X+.4999f)*size,size):0;
                    Cube("Substructure_IntoFog",geometry,new Vector3((c.X+d.X*.5f)*size,y-2.8f,(c.Z+d.Z*.5f)*size)+floorOffset,d.X==0?new Vector3(size,5.2f,.35f):new Vector3(.35f,5.2f,size),wall);
                }
            }

            public void WallPanel(string name, Vector3 position, Vector3 dimensions)
            {
                bool acrossX = dimensions.x > dimensions.z;
                int count = Mathf.Max(1, Mathf.CeilToInt((acrossX ? dimensions.x : dimensions.z) / 1.2f));
                float length = (acrossX ? dimensions.x : dimensions.z) / count;
                var group = Group(name + "_Run", geometry);
                for (int i = 0; i < count; i++)
                {
                    var segment = Group("WallSegment_"+name+"_"+i, group);
                    segment.localPosition = position + (acrossX ? Vector3.right : Vector3.forward) * (length*(i+.5f-count*.5f));
                    var scale = new Vector3(acrossX ? length : dimensions.x, dimensions.y, acrossX ? dimensions.z : length);
                    Cube("Ashlar", segment, Vector3.up * dimensions.y * .5f, scale, wall, true);
                    Cube("Coping", segment, Vector3.up * (dimensions.y+.045f), scale + new Vector3(.08f,.09f-dimensions.y,.08f), edge);
                    Cube("Footing", segment, Vector3.up*.13f, new Vector3(scale.x+.07f,.26f,scale.z+.07f), edge);
                }
            }

            public void Boundary(Vector3 position, float yaw, float length, float height)
            {
                if (height > 2) { WallPanel("Outer", position, yaw == 0 ? new Vector3(length,height,.32f) : new Vector3(.32f,height,length)); return; }
                var g = Group("WallSegment_StoneBalustrade", geometry); g.localPosition = position; g.localRotation = Quaternion.Euler(0,yaw,0);
                Cube("Base", g, new Vector3(0,.12f,0), new Vector3(length,.24f,.34f), wall, true);
                Cube("TopRail", g, new Vector3(0,.92f,0), new Vector3(length+.02f,.18f,.36f), edge);
                for (int i = -1; i <= 1; i+=2) Cube("Post", g, new Vector3(i*(length*.5f-.12f),.56f,0), new Vector3(.26f,1.12f,.35f), wall);
                int bars = Mathf.Max(1, Mathf.FloorToInt(length/.55f));
                for (int i=0;i<bars;i++) Cube("Baluster",g,new Vector3((i+.5f-bars*.5f)*length/bars,.56f,0),new Vector3(.11f,.74f,.17f),edge);
                // A simple hidden physical rail gives the same boundary as the visible open balustrade.
                var col=g.gameObject.AddComponent<BoxCollider>(); col.center=Vector3.up*.55f;col.size=new Vector3(length,1.1f,.32f);
            }

            public void Arch(string name, Vector3 position, float yaw, float scale)
            {
                var g=Group(name,geometry);g.localPosition=position;g.localRotation=Quaternion.Euler(0,yaw,0);g.localScale=Vector3.one*scale;
                if (Model("M01_arch",g,new Vector3(4.8f,5.4f,.6f)) == null)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        Cube("Pier",g,new Vector3(side*2.1f,1.5f,0),new Vector3(.6f,3,.6f),wall);
                        Cube("Capital",g,new Vector3(side*2.1f,2.98f,0),new Vector3(.76f,.18f,.76f),edge);
                        Cube("Plinth",g,new Vector3(side*2.1f,.16f,0),new Vector3(.78f,.32f,.78f),edge);
                    }
                    for(int i=0;i<15;i++)
                    {
                        float a=i*Mathf.PI/15+.006f,b=(i+1)*Mathf.PI/15-.006f;
                        var polygon=new[]{new Vector2(Mathf.Cos(a)*1.8f,3+Mathf.Sin(a)*1.8f),new Vector2(Mathf.Cos(a)*2.4f,3+Mathf.Sin(a)*2.4f),new Vector2(Mathf.Cos(b)*2.4f,3+Mathf.Sin(b)*2.4f),new Vector2(Mathf.Cos(b)*1.8f,3+Mathf.Sin(b)*1.8f)};
                        MeshObject("Voussoir_"+i,g,Extrude(polygon,.6f),i%4==0?edge:wall);
                    }
                }
                // Always use simple pier colliders, never a convex collider over the arch opening.
                for(int s=-1;s<=1;s+=2) {var col=g.gameObject.AddComponent<BoxCollider>();col.center=new Vector3(s*2.1f,1.5f,0);col.size=new Vector3(.6f,3,.6f);}
            }

            public void CoveredMarker(string name, Vector3 pos, float yaw, Vector3 dims)
            {
                var g=Group(name,props);g.localPosition=pos;g.localRotation=Quaternion.Euler(0,yaw,0);
                var marker=Model("M04_covered_marker",g,new Vector3(Mathf.Min(dims.x,dims.y*.38f),dims.y-.3f,dims.z*.92f));
                if(marker==null)
                {
                    Cube("StoneBase",g,new Vector3(0,.12f,0),new Vector3(dims.x,.24f,dims.z),wall);
                    MeshObject("SingleShroud_BroadFolds",g,Drape(dims),linen);
                    Symbol(pos+Quaternion.Euler(0,yaw,0)*new Vector3(0,dims.y*.52f,-dims.z*.38f),new Vector3(0,yaw,0),Mathf.Min(dims.x*.25f,.4f),inlay);
                }
                else
                {
                    // Preserve the original furniture footprint with a visible plinth, while the
                    // tall cloth figure keeps its narrow silhouette instead of being stretched.
                    Cube("BroadShrinePlinth",g,new Vector3(0,.15f,0),new Vector3(dims.x,.3f,dims.z),edge);
                    marker.localPosition+=Vector3.up*.3f;
                }
                var collider=g.gameObject.AddComponent<BoxCollider>();collider.center=new Vector3(0,dims.y*.48f,0);collider.size=new Vector3(dims.x,dims.y*.96f,dims.z);
                CandleCluster(pos+Quaternion.Euler(0,yaw,0)*new Vector3(dims.x*.26f,marker==null?.245f:.305f,-dims.z*.23f),3);
            }

            public void Table(string name, Vector3 pos, float yaw, Vector3 dims)
            {
                var g=Group(name,props);g.localPosition=pos;g.localRotation=Quaternion.Euler(0,yaw,0);
                if(Model("M05_reliquary_table",g,dims)==null)
                {
                    Cube("StoneBody",g,new Vector3(0,dims.y*.45f,0),new Vector3(dims.x*.96f,dims.y*.9f,dims.z*.94f),wall);
                    Cube("Slab",g,new Vector3(0,dims.y*.97f,0),new Vector3(dims.x,.09f,dims.z),edge);
                    var cloth=Group("StaticTableDrape",g);cloth.localPosition=new Vector3(0,dims.y+.02f,-dims.z*.49f);
                    FlatCloth(cloth,dims.x*.5f,dims.y*.85f,linen,false);
                }
                var collider=g.gameObject.AddComponent<BoxCollider>();collider.center=Vector3.up*dims.y*.5f;collider.size=dims;
                ClockyardRodinLanterns.PlaceTable(g,dims);
                CandleCluster(pos+Quaternion.Euler(0,yaw,0)*new Vector3(-dims.x*.28f,dims.y+.02f,0),3);
                var letter=Cube("SealedLetter",g,new Vector3(dims.x*.20f,dims.y+.09f,-dims.z*.10f),new Vector3(.42f,.025f,.29f),wax);
                letter.transform.localRotation=Quaternion.Euler(0,18,0);
                PrimitiveFactory.Create("WaxSeal",PrimitiveType.Cylinder,letter.transform,new Vector3(.08f,1.1f,0),new Vector3(.14f,.6f,.2f),Mat("CY_Seal",Palette.Hex("7A4036")));
            }

            public void Banner(Vector3 top, float yaw, float width, float height)
            {
                var g=Group("Banner_TopPinned_ThreeBones",props);g.localPosition=top;g.localRotation=Quaternion.Euler(0,yaw,0);
                Cube("SupportRod",g,new Vector3(0,.03f,0),new Vector3(width+.25f,.055f,.06f),brass);
                var printed=new Material(linen){name="CY_RitualBanner_WeightedPrint"};printed.mainTexture=BannerTexture(height/width);
                FlatCloth(g,width,height,printed,true);
            }

            void FlatCloth(Transform parent,float width,float height,Material mat,bool animate)
            {
                const int cols=8,rows=18;var v=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();var weights=new List<BoneWeight>();
                var bones=new Transform[3];for(int i=0;i<3;i++){bones[i]=Group("ClothBone_"+i,i==0?parent:bones[i-1]);bones[i].localPosition=i==0?Vector3.zero:Vector3.down*height*.5f;}
                for(int r=0;r<=rows;r++)for(int c=0;c<=cols;c++)
                {
                    float t=(float)r/rows,u=(float)c/cols;v.Add(new Vector3((u-.5f)*width,-t*height+Mathf.Sin(u*13)*.025f*t*t,Mathf.Sin(u*Mathf.PI*6)*.045f));uv.Add(new Vector2(u,t));
                    float k=t*2;int lo=Mathf.Min(1,Mathf.FloorToInt(k));weights.Add(new BoneWeight{boneIndex0=lo,boneIndex1=lo+1,weight0=1-(k-lo),weight1=k-lo});
                    if(r<rows&&c<cols){int n=r*(cols+1)+c;triangles.AddRange(new[]{n,n+cols+1,n+1,n+1,n+cols+1,n+cols+2});}
                }
                var mesh=new Mesh{name="Clockyard_WeightedLinen"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.boneWeights=weights.ToArray();
                var binds=new Matrix4x4[3];for(int i=0;i<3;i++)binds[i]=bones[i].worldToLocalMatrix*parent.localToWorldMatrix;mesh.bindposes=binds;mesh.RecalculateNormals();mesh.RecalculateBounds();
                var go=new GameObject("LinenMesh",typeof(SkinnedMeshRenderer));go.transform.SetParent(parent,false);var skin=go.GetComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mat;skin.localBounds=new Bounds(new Vector3(0,-height*.5f,0),new Vector3(width+1,height+1,1));
                if(animate){beat.Sway(bones[1],Vector3.forward,2.1f,4);beat.Sway(bones[2],Vector3.forward,3.1f,4,.10f);}
            }

            public void Lantern(Vector3 top)
            {
                var g=Group("Lantern_HangingPivot",props);g.localPosition=top;
                Cube("Chain",g,new Vector3(0,-.37f,0),new Vector3(.025f,.74f,.025f),metal);
                Cube("Cap",g,new Vector3(0,-.78f,0),new Vector3(.34f,.08f,.34f),brass);
                Cube("Base",g,new Vector3(0,-1.25f,0),new Vector3(.35f,.1f,.35f),brass);
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Cube("Cage",g,new Vector3(x*.13f,-1.0f,z*.13f),new Vector3(.022f,.45f,.022f),metal);
                var f=PrimitiveFactory.Create("LightCore",PrimitiveType.Sphere,g,new Vector3(0,-1.02f,0),new Vector3(.11f,.23f,.11f),flame);
                var light=Point("LanternLight",g,new Vector3(0,-1.02f,0),Gold,2.2f,5.2f);
                beat.Sway(g,Vector3.forward,4f,2);beat.Flame(f.transform,light);
                ClockyardRodinLanterns.ReplaceHanging(g);
            }

            public void CandleCluster(Vector3 pos,int count)
            {
                for(int i=0;i<count;i++)
                {
                    var g=Group("Votive_StaticBody",props);g.localPosition=pos+new Vector3((i-(count-1)*.5f)*.19f,0,(i%2)*.14f);
                    float h=.22f+(i%3)*.105f;
                    PrimitiveFactory.Create("Wax",PrimitiveType.Cylinder,g,new Vector3(0,h*.5f,0),new Vector3(.10f,h*.5f,.10f),wax);
                    var f=PrimitiveFactory.Create("Flame_Separate",PrimitiveType.Sphere,g,new Vector3(0,h+.055f,0),new Vector3(.035f,.095f,.035f),flame);
                    beat.Flame(f.transform);
                }
                Point("VotiveWarmPool",lights,pos+Vector3.up*.5f,Gold,2.3f,3.4f);
            }

            public Renderer Exit(Vector3 pos,float yaw,float width=2.2f,float height=3.3f,float leafAllowance=0)
            {
                var g=Group("06_WarmExit",props);g.localPosition=pos;g.localRotation=Quaternion.Euler(0,yaw,0);
                if(Resources.Load<GameObject>("Clockyard/Models/M03_door_left")!=null)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        var hinge=Group(side<0?"DoorLeft_HingePivot":"DoorRight_HingePivot",g);hinge.localPosition=Vector3.right*side*(width*.5f);
                        var leaf=Group("Leaf_NormalizedCenter",hinge);leaf.localPosition=Vector3.right*-side*(width*.25f);
                        if(side>0)leaf.localScale=new Vector3(-1,1,1);
                        // Seat the timber edge behind the jamb; decorative hinges extend the mesh bounds.
                        Model("M03_door_left",leaf,new Vector3(width*.5f+leafAllowance,height,.16f));
                    }
                }
                else
                {
                    Cube("DoorBody",g,new Vector3(0,height*.5f,.07f),new Vector3(width,height,.12f),wood);
                    for(int i=-1;i<=1;i++)Cube("DoorBoards",g,new Vector3(i*.62f*(width/2.2f),1.6f*(height/3.3f),-.02f),new Vector3(.045f,height-.2f,.05f),metal);
                }
                var panel=Cube("FreeExit_WarmGoal",g,new Vector3(0,height*.5f,-.09f),new Vector3(.035f,height,.035f),Mat("CY_ExitReactivePanel",Gold,1.1f)).GetComponent<Renderer>();
                Point("ExitWarmPool",lights,pos+new Vector3(.6f,1.6f,-.5f),Gold,5,4.5f);
                CandleCluster(pos+new Vector3(-1.3f,.08f,-.3f),3);return panel;
            }

            public void Facade(Vector3 pos,float yaw,float width,float height)
            {
                var g=Group("CathedralFacade_Modular",geometry);g.localPosition=pos;g.localRotation=Quaternion.Euler(0,yaw,0);
                Cube("UpperFacade",g,new Vector3(0,(height+5.2f)*.5f,.5f),new Vector3(width,height-5.2f,1.0f),wall);
                for(int s=-1;s<=1;s+=2)
                {
                    Cube("Buttress",g,new Vector3(s*(width*.5f-.35f),height*.47f,.12f),new Vector3(.68f,height*.94f,1.3f),wall);
                    Cube("ButtressCoping",g,new Vector3(s*(width*.5f-.35f),height*.94f,.12f),new Vector3(.88f,.20f,1.5f),edge);
                }
                Arch("CathedralInnerArch",pos+new Vector3(0,0,-.12f),yaw,1.05f);
                Symbol(pos+new Vector3(0,height*.72f,-.02f),new Vector3(0,yaw,0),1.05f,inlay);
            }

            public void Louver(Vector3 pos,float yaw)
            {
                var g=Group("03_Louver_LightSource",geometry);g.localPosition=pos;g.localRotation=Quaternion.Euler(0,yaw,0);
                for(int i=0;i<5;i++)Cube("StoneLouver",g,new Vector3(0,i*.46f,0),new Vector3(3.2f,.14f,.26f),edge).transform.localRotation=Quaternion.Euler(-18,0,0);
                for(int s=-1;s<=1;s+=2)Cube("Frame",g,new Vector3(s*1.65f,1,0),new Vector3(.24f,2.5f,.4f),wall);
            }

            public void Lighting(Vector3 shaftSource,Vector3 shaftTarget)
            {
                var key=new GameObject("Clockyard_MoonKey",typeof(Light));key.transform.SetParent(lights,false);key.transform.rotation=Quaternion.Euler(38,-32,0);
                var moon=key.GetComponent<Light>();moon.type=LightType.Directional;moon.color=Moon;moon.intensity=.95f;moon.shadows=LightShadows.Soft;moon.shadowStrength=.8f;RenderSettings.sun=moon;
                var shaft=new GameObject("03_GoldenLouverKey",typeof(Light));shaft.transform.SetParent(lights,false);shaft.transform.position=shaftSource;shaft.transform.rotation=Quaternion.LookRotation(shaftTarget-shaftSource);
                var warm=shaft.GetComponent<Light>();warm.type=LightType.Spot;warm.color=Gold;warm.intensity=35;warm.range=18;warm.spotAngle=55;warm.innerSpotAngle=32;warm.shadows=LightShadows.Soft;
                RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=Palette.Hex("6C809C")*.8f;RenderSettings.ambientEquatorColor=Palette.Hex("56667D")*.7f;RenderSettings.ambientGroundColor=Palette.Hex("3A393B")*.55f;
                Point("SoftBlueCharacterFill",lights,new Vector3(2,3,-1),Moon,4.5f,13);
                RenderSettings.skybox=null;RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogColor=Shadow;RenderSettings.fogDensity=.012f;
                var vol=new GameObject("Clockyard_GlobalLook",typeof(Volume)).GetComponent<Volume>();vol.transform.SetParent(lights,false);vol.isGlobal=true;
                var profile=ScriptableObject.CreateInstance<VolumeProfile>();profile.name="Clockyard_DeepBlue_WarmVotive";
                profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
                var bloom=profile.Add<Bloom>(true);bloom.threshold.Override(1.1f);bloom.intensity.Override(.32f);bloom.scatter.Override(.65f);
                var vignette=profile.Add<Vignette>(true);vignette.intensity.Override(.23f);vignette.smoothness.Override(.65f);
                var color=profile.Add<ColorAdjustments>(true);color.saturation.Override(-12);color.contrast.Override(12);color.postExposure.Override(.15f);vol.sharedProfile=profile;
            }

            public void ExtendedTeachingApproach()
            {
                // Reuse complete side-facing arch modules at their original scale, kept at the edges.
                // Nothing is added to the central six-metre movement teaching strip.
                for(int side=-1;side<=1;side+=2)
                {
                    Arch("V18_EntrySideArch_"+side,new Vector3(side*8.10f,0,-10.8f),90,1);
                    Lantern(new Vector3(side*7.75f,5.25f,-10.8f));
                    CandleCluster(new Vector3(side*7.55f,.08f,-15.0f),2);
                }
                // The old character fill at z=2 cannot reach the new southern spawn.
                Point("V18_ApproachMoonBounce",lights,new Vector3(1.5f,3.2f,-10),Moon,3.4f,12);
            }

            public void ExtendedPassageDetails()
            {
                // Same Tripo arch and lantern modules, original dimensions. All feet/pier colliders remain off the centre line.
                foreach(int z in new[]{9,15,20})
                {
                    Arch("V17_NorthPassageArch_"+z,new Vector3(3*size,0,z*size),0,.89f);
                    Lantern(new Vector3((z%2==0?4.05f:1.95f)*size,4.10f,z*size));
                }
                // E and its diagonal arena own their new collision boundaries; old L-turn piers are intentionally omitted.
            }

            public void DownstairsHall()
            {
                // A small suspended clock canopy retains the existing 6m fall aperture below the tall outer vault.
                float minX=49*size-2.4f,maxX=49*size+2.4f,minZ=31*size-2.4f,maxZ=31*size+2.4f;
                float roof=6.2f-ClockyardRouteGeometry.LowerDrop;
                float hatchX=49*size,hatchZ=31*size,half=1.8f;
                void Slab(float x0,float x1,float z0,float z1)
                {Cube("V19_LowerHallOpaqueRoof",geometry,new Vector3((x0+x1)*.5f,roof+.13f,(z0+z1)*.5f),new Vector3(x1-x0,.26f,z1-z0),wall,true);}
                // Four opaque roof pieces form an intentional drop shaft rather than an invisible roof-crossing spawn.
                Slab(minX,hatchX-half,minZ,maxZ);Slab(hatchX+half,maxX,minZ,maxZ);
                Slab(hatchX-half,hatchX+half,minZ,hatchZ-half);Slab(hatchX-half,hatchX+half,hatchZ+half,maxZ);
                for(int side=-1;side<=1;side+=2)
                {
                    Cube("V19_BrassDropShaftRim",geometry,new Vector3(hatchX+side*half,roof-.02f,hatchZ),new Vector3(.07f,.08f,3.6f),brass);
                    Cube("V19_BrassDropShaftRim",geometry,new Vector3(hatchX,roof-.02f,hatchZ+side*half),new Vector3(3.6f,.08f,.07f),brass);
                    for(int step=0;step<8;step++)
                    {
                        float x=(34+step)*size,y=-(x/size-ClockyardRouteGeometry.StairStartCell)*ClockyardRouteGeometry.LowerDrop/8;
                        var rail=Cube("V19_StairBrassHandrail",geometry,new Vector3(x,y+1.02f,(31+side*1.5f)*size),new Vector3(Mathf.Sqrt(size*size+.45f*.45f)+.025f,.045f,.055f),brass);
                        rail.transform.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(.45f,size)*Mathf.Rad2Deg);
                    }
                }
                foreach(float x in new[]{36f,40f})
                    Lantern(ClockyardRouteGeometry.PlaceExpanded(new Vector3(x*size,4.15f,32.05f*size),size));
                // Lower side niches are replaced by the measured full-length Boss arcades.
                Lantern(ClockyardRouteGeometry.ExpandLocal(new Vector3(12.1f*size,4.7f,6.2f*size),size));
                Lantern(ClockyardRouteGeometry.ExpandLocal(new Vector3(19.7f*size,4.7f,12.7f*size),size));
                Point("V19_LowerHallSoftMoon",lights,ClockyardRouteGeometry.ExpandLocal(new Vector3(15.5f*size,4.2f,9.5f*size),size),Moon,5.5f,10);
            }

            public void ConnectedRoomLights()
            {
                // The entrance yard already owns the moon, sky, fog and global colour grading.
                var shaft=new GameObject("03_LocalGoldenLouver",typeof(Light)).GetComponent<Light>();
                shaft.transform.SetParent(lights,false); shaft.transform.localPosition=ClockyardRouteGeometry.ExpandLocal(new Vector3(8.2f,6.5f,10.6f),size);
                shaft.transform.localRotation=Quaternion.LookRotation(new Vector3(-.3f,-5.8f,1.4f));
                shaft.type=LightType.Spot;shaft.color=Gold;shaft.intensity=49;shaft.range=13;shaft.spotAngle=49;
                Point("05_ChoirMoon",lights,ClockyardRouteGeometry.ExpandLocal(new Vector3(16.7f,3.6f,11.1f),size),Moon,11,6.7f);
                var bell=Resources.Load<Texture2D>("Clockyard/Backgrounds/BG02_bell_tower_cutout");
                if(bell)Card("02_FarBellTower_NorthOfCloister",backdrops,ClockyardRouteGeometry.ExpandLocal(new Vector3(3.0f,5.5f,47),size),new Vector2(10,20),0,Backdrop("CY_ChoirBell",bell,true));
                var renderer=geometry.Find("StoneFloor").GetComponent<MeshRenderer>();
                var plate=Resources.Load<Material>("Clockyard/Stone/ConcertSlate");
                if(plate)
                {
                    renderer.GetComponent<MeshFilter>().sharedMesh.RecalculateTangents();
                    renderer.sharedMaterial=new Material(plate){name="CY_ChoirSlate",mainTexture=stone.mainTexture};
                }
            }

            public void Backgrounds(Vector3 bellPosition)
            {
                var texture=Resources.Load<Texture2D>("Clockyard/Backgrounds/BG01_city_sky");
                if(texture!=null)
                {
                    var mat=Backdrop("CY_DistantCity_Unlit",texture,false);
                    // A continuous curved backdrop covers both approved camera headings. The
                    // reference is directional art, so it is not tiled into four mismatched walls.
                    const int sections=64;var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
                    for(int i=0;i<=sections;i++)
                    {
                        float u=(float)i/sections,a=Mathf.Lerp(-100,170,u)*Mathf.Deg2Rad;
                        var radial=new Vector3(10+Mathf.Sin(a)*110,0,5+Mathf.Cos(a)*110);
                        vertices.Add(radial+Vector3.up*(-45.5f));vertices.Add(radial+Vector3.up*89.5f);uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,1));
                        if(i<sections){int n=i*2;indices.AddRange(new[]{n,n+1,n+3,n,n+3,n+2});}
                    }
                    var mesh=new Mesh{name="Clockyard_ContinuousDirectionalCityArc"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                    var city=MeshObject("FarCity_ContinuousArc",backdrops,mesh,mat);city.layer=2;city.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;city.GetComponent<Renderer>().receiveShadows=false;
                }
                var haze=new Texture2D(256,256,TextureFormat.RGBA32,true){name="Clockyard_CloudSea",wrapMode=TextureWrapMode.Repeat};var p=new Color[256*256];
                for(int y=0;y<256;y++)for(int x=0;x<256;x++){float v=.78f+Mathf.PerlinNoise(x*.024f,y*.024f)*.35f+Mathf.PerlinNoise(x*.075f,y*.075f)*.07f;p[y*256+x]=Palette.Hex("283F56")*v;}
                haze.SetPixels(p);haze.Apply();var mist=Backdrop("CY_CloudSea",haze,false);mist.SetTextureScale("_BaseMap",new Vector2(6,6));
                var sea=PrimitiveFactory.Create("CloudSea_BelowPlayablePlatform",PrimitiveType.Quad,backdrops,new Vector3(10,-5.5f,5),new Vector3(500,500,1),mist);sea.transform.localRotation=Quaternion.Euler(90,0,0);sea.layer=2;sea.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                var bellTex=Resources.Load<Texture2D>("Clockyard/Backgrounds/BG02_bell_tower_cutout");
                if(bellTex!=null)Card("02_FarBellTower_FixedWorld",backdrops,bellPosition+Vector3.up*2.5f,new Vector2(11,22),0,Backdrop("CY_FarBell_Alpha",bellTex,true));
            }

            public void Symbol(Vector3 position,Vector3 angles,float radius,Material material)
            {
                var g=Group("BrokenCircle_ThreeCuts",props);g.position=position;g.rotation=Quaternion.Euler(angles);
                var line=g.gameObject.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=material;line.widthMultiplier=radius*.055f;line.positionCount=58;
                for(int i=0;i<58;i++){float a=(20+i*5.4f)*Mathf.Deg2Rad;line.SetPosition(i,new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,-.004f));}
                for(int i=0;i<3;i++)Cube("Cut",g,new Vector3((i-1)*radius*.21f,-radius*1.24f,-.008f),new Vector3(radius*.055f,radius*.28f,.012f),material);
            }

            public void Shaft(Vector3 floor,Vector3 direction,float width,Color color,float alpha)
            {
                var texture=new Texture2D(64,64,TextureFormat.RGBA32,false){name="Clockyard_SoftBeamFalloff",wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color[64*64];for(int y=0;y<64;y++)for(int x=0;x<64;x++){float u=(x+.5f)/64,vv=(y+.5f)/64;float a=Mathf.Pow(Mathf.Sin(u*Mathf.PI),3)*Mathf.Sin(vv*Mathf.PI);pixels[y*64+x]=new Color(1,1,1,a);}texture.SetPixels(pixels);texture.Apply();
                // Use a dedicated transparent pass: the build must not strip a surface variant
                // that was only enabled by a runtime-created URP material.
                var shader=Resources.Load<Shader>("Clockyard/ClockyardSoftBeam");
                if(shader==null)throw new InvalidOperationException("Clockyard beam shader is missing.");
                var mat=new Material(shader){name="CY_DustLightShaft"};mat.SetTexture("_BaseMap",texture);mat.SetColor("_BaseColor",new Color(color.r,color.g,color.b,alpha*.45f));
                var go=new GameObject("03_AtmosphericLightShaft",typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(lights,false);
                var mesh=new Mesh{name="DustShaftCross"};var v=new List<Vector3>();var t=new List<int>();var uv=new List<Vector2>();
                foreach(var axis in new[]{Vector3.right,Vector3.forward}){int n=v.Count;v.Add(floor-axis*width*.5f);v.Add(floor+direction-axis*.3f);v.Add(floor+direction+axis*.3f);v.Add(floor+axis*width*.5f);uv.AddRange(new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
                mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
            }

            Transform Model(string id,Transform parent,Vector3 targetSize)
            {
                var prefab=Resources.Load<GameObject>("Clockyard/Models/"+id);if(prefab==null)return null;
                // FBX roots can retain an axis-conversion rotation. Scale an unrotated mount
                // in scene axes, so height and depth never trade places on those imports.
                var mount=Group(id+"_Tripo",parent);
                var obj=UnityEngine.Object.Instantiate(prefab,mount,false);obj.name=id+"_ImportedMesh";
                foreach(var col in obj.GetComponentsInChildren<Collider>())col.enabled=false;
                var renderers=obj.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return mount;
                var bounds=LocalBounds(renderers,mount);var s=bounds.size;
                mount.localScale=new Vector3(targetSize.x/Mathf.Max(s.x,.001f),targetSize.y/Mathf.Max(s.y,.001f),targetSize.z/Mathf.Max(s.z,.001f));
                bounds=LocalBounds(renderers,parent);mount.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);return mount;
            }

            static Bounds LocalBounds(Renderer[] renderers,Transform parent)
            {
                bool first=true;var bounds=new Bounds();
                foreach(var r in renderers){var b=r.localBounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){var p=parent.InverseTransformPoint(r.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}}
                return bounds;
            }

            static Transform Group(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
            static GameObject Cube(string name,Transform parent,Vector3 pos,Vector3 scale,Material mat,bool solid=false){return PrimitiveFactory.Create(name,PrimitiveType.Cube,parent,pos,scale,mat,solid);}
            static Material Mat(string name,Color color,float emission=0){return PrimitiveFactory.Material(name,color,emission);}
            static Light Point(string name,Transform parent,Vector3 p,Color color,float intensity,float range){var go=new GameObject(name,typeof(Light));go.transform.SetParent(parent,false);go.transform.localPosition=p;var l=go.GetComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;return l;}
            static GameObject MeshObject(string name,Transform parent,Mesh mesh,Material mat){var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=mat;return go;}
            static void Card(string name,Transform parent,Vector3 pos,Vector2 size,float yaw,Material material){var obj=PrimitiveFactory.Create(name,PrimitiveType.Quad,parent,pos,new Vector3(size.x,size.y,1),material);obj.transform.localRotation=Quaternion.Euler(0,yaw,0);obj.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;obj.GetComponent<Renderer>().receiveShadows=false;obj.layer=2;}
            static Material Unlit(string name,Texture texture,bool alpha){var source=Resources.Load<Material>("PrototypeShaders/Unlit");var mat=source!=null?new Material(source):new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.name=name;mat.SetColor("_BaseColor",Palette.Hex("FFFFFF"));mat.SetFloat("_Cull",0);if(texture!=null)mat.SetTexture("_BaseMap",texture);if(alpha){mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.18f);mat.EnableKeyword("_ALPHATEST_ON");}return mat;}
            static Material Backdrop(string name,Texture texture,bool alpha){var shader=Resources.Load<Shader>("Clockyard/ClockyardBackdrop");if(shader==null)throw new InvalidOperationException("Clockyard backdrop shader is missing.");var mat=new Material(shader){name=name};mat.SetTexture("_BaseMap",texture);mat.SetColor("_BaseColor",Palette.Hex("FFFFFF"));mat.SetFloat("_Cutoff",alpha?.18f:0);return mat;}
            static void Transparent(Material mat){mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;mat.SetOverrideTag("RenderType","Transparent");}

            static Mesh Extrude(Vector2[] polygon,float depth)
            {
                var vertices=new List<Vector3>();var indices=new List<int>();int n=polygon.Length;
                for(int s=0;s<2;s++)foreach(var p in polygon)vertices.Add(new Vector3(p.x,p.y,(s==0?-1:1)*depth*.5f));
                for(int i=1;i<n-1;i++){indices.AddRange(new[]{0,i+1,i,n,n+i,n+i+1});}
                for(int i=0;i<n;i++){int j=(i+1)%n;indices.AddRange(new[]{i,j,j+n,i,j+n,i+n});}
                var mesh=new Mesh{name="Clockyard_ExtrudedArchStone"};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
            }

            static Mesh Drape(Vector3 dims)
            {
                const int rings=20,segments=40;var v=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
                for(int r=0;r<=rings;r++)for(int s=0;s<=segments;s++)
                {
                    float t=(float)r/rings,a=(float)s/segments*Mathf.PI*2;
                    float profile=.28f+.68f*Mathf.Pow(t,.45f);if(t<.12f)profile=Mathf.Sin(t/.12f*Mathf.PI*.5f)*.52f;
                    float fold=1+Mathf.Sin(a*7+.2f)*.055f*t+Mathf.Sin(a*3)*.035f;
                    v.Add(new Vector3(Mathf.Cos(a)*dims.x*.49f*profile*fold,dims.y*(1-t)*.94f+.17f,Mathf.Sin(a)*dims.z*.49f*profile*fold));uv.Add(new Vector2((float)s/segments,t));
                    if(r<rings&&s<segments){int i=r*(segments+1)+s;triangles.AddRange(new[]{i,i+1,i+segments+1,i+1,i+segments+2,i+segments+1});}
                }
                var mesh=new Mesh{name="Clockyard_ShroudBroadFolds"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
            }

            static Texture2D StoneTexture(bool ashlar)
            {
                const int n=512;var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name=ashlar?"Clockyard_Ashlar_Repeat":"Clockyard_Paving_Repeat",wrapMode=TextureWrapMode.Repeat,anisoLevel=8};var pixels=new Color[n*n];
                int rowHeight=ashlar?64:128;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    int row=y/rowHeight,offset=(row%2)*96,bx=(x+offset)%256,by=y%rowHeight;
                    float grain=Mathf.PerlinNoise(x*.13f,y*.13f)*.11f+Mathf.PerlinNoise(x*.024f,y*.024f)*.10f;
                    bool seam=bx<3||by<3;float tile=.72f+Mathf.PerlinNoise(((x+offset)/256)*6.7f,row*8.3f)*.24f;
                    float value=seam?.36f:tile+grain;if(bx>=3&&bx<5||by>=3&&by<5)value+=.08f;
                    pixels[y*n+x]=new Color(value*.96f,value*.98f,value,1);
                }
                texture.SetPixels(pixels);texture.Apply(true,false);return texture;
            }

            static Texture2D StoneGrainTexture()
            {
                const int n=128;var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Clockyard_CopingFineGrain",wrapMode=TextureWrapMode.Repeat};var pixels=new Color[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){float v=.83f+Mathf.PerlinNoise(x*.17f,y*.17f)*.12f+Mathf.PerlinNoise(x*.045f,y*.045f)*.07f;pixels[y*n+x]=new Color(v*.97f,v*.99f,v,1);}
                tex.SetPixels(pixels);tex.Apply();return tex;
            }

            static Texture2D LinenTexture()
            {
                const int n=128;var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Clockyard_LinenWeave",wrapMode=TextureWrapMode.Repeat};var pixels=new Color[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){float k=.88f+Mathf.PerlinNoise(x*.2f,y*.2f)*.12f+((x+y)%2)*.025f;pixels[y*n+x]=new Color(k,k*.985f,k*.95f,1);}
                texture.SetPixels(pixels);texture.Apply();return texture;
            }

            static Texture2D BannerTexture(float aspect)
            {
                const int width=128,height=256;var tex=new Texture2D(width,height,TextureFormat.RGBA32,true){name="Clockyard_Banner_RingAndCuts",wrapMode=TextureWrapMode.Clamp};var p=new Color[width*height];
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                {
                    float u=(x+.5f)/width-.5f,v=(y+.5f)/height,dy=(v-.43f)*aspect,r=Mathf.Sqrt(u*u+dy*dy),a=Mathf.Atan2(dy,u);
                    bool circle=r>.25f&&r<.285f&&!(a>.75f&&a<1.2f);
                    bool cuts=false;for(int i=-1;i<=1;i++)cuts|=Mathf.Abs(u-i*.095f)<.018f&&v>.43f+.34f/aspect&&v<.43f+.51f/aspect;
                    float k=circle||cuts?.36f:.88f+Mathf.PerlinNoise(x*.23f,y*.23f)*.1f;p[y*width+x]=new Color(k,k*.98f,k*.94f,1);
                }
                tex.SetPixels(p);tex.Apply();return tex;
            }
        }
    }
}
