using System.Collections.Generic;
using UnityEngine;
using MidnightMusicRoom.Core;
namespace MidnightMusicRoom
{
    [CreateAssetMenu(menuName="Midnight Music Room/Level Layout")]
    public class LevelLayout : ScriptableObject
    {
        public bool usePrototypeDecor=true;
        public RectInt[] floorRegions={new RectInt(0,0,12,4),new RectInt(8,4,4,10)};
        public Vector2Int[] blockedCells={new Vector2Int(1,3),new Vector2Int(2,3),new Vector2Int(3,3),new Vector2Int(2,2),new Vector2Int(5,3),new Vector2Int(11,9)};
        public Vector2Int start=new Vector2Int(1,1), exit=new Vector2Int(10,12);
        public Vector2Int approachSpawn=new Vector2Int(6,1), sweeperSpawn=new Vector2Int(10,7);
        public LevelDefinition CreateDefinition()
        {
            var floor=new HashSet<Cell>();
            foreach(var rect in floorRegions) for(int x=rect.xMin;x<rect.xMax;x++) for(int z=rect.yMin;z<rect.yMax;z++) floor.Add(new Cell(x,z));
            var blocked=new List<Cell>(); foreach(var p in blockedCells) blocked.Add(new Cell(p.x,p.y));
            return new LevelDefinition(floor,blocked,new Cell(start.x,start.y),new Cell(exit.x,exit.y),
                new[]{new EnemySpawn(new Cell(approachSpawn.x,approachSpawn.y),EnemyKind.Approach),new EnemySpawn(new Cell(sweeperSpawn.x,sweeperSpawn.y),EnemyKind.Sweeper)});
        }
    }
}
