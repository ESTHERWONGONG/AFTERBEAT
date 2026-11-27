using UnityEngine;
namespace MidnightMusicRoom
{
    // Original tile/model sizes. Only the playable courtyard footprint and spawn move south/wider.
    public static class ClockyardCourtyardLayout
    {
        public const int MinCellX=-7,MaxCellXExclusive=7,MinCellZ=-15,MaxCellZExclusive=10;
        public static readonly Vector3 Spawn=new Vector3(0,0,-10.6f);
        public static readonly Bounds FloorBounds=new Bounds(new Vector3(0,0,-3),new Vector3(16.8f,0,30));
        public static readonly Bounds ApproachBounds=new Bounds(new Vector3(0,0,-3),new Vector3(15.6f,8,28.8f));
    }
}
