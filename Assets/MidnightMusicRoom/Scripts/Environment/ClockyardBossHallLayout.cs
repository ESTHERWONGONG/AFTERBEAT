using UnityEngine;
namespace MidnightMusicRoom
{
    // Measured lower hall only; original F stairs, western threshold and boss fall stay in place.
    public static class ClockyardBossHallLayout
    {
        public const float MinX=48.6f,MaxX=76.6f,MinZ=43.4f,MaxZ=63.4f,FloorY=-3.24f,Height=13;
        public const float ExitDeltaZ=4.6f;
        public static Vector3 ExitShift=>Vector3.forward*ExitDeltaZ;
        public static Bounds FightBounds=>new Bounds(new Vector3(60.6f,FloorY,53.4f),new Vector3(19.4f,4,13.4f));
        public static Vector3 Local(Vector3 world)=>world-FreeRhythmCombatController.ClockyardOrigin;
        public static Vector3 Local(float x,float height,float z)=>Local(new Vector3(x,FloorY+height,z));
        public static bool OldHallCell(int x)=>x>=44;
    }
}
