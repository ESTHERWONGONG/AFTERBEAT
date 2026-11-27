using UnityEngine;
namespace MidnightMusicRoom
{
    // Keep original crops as fallback; HD transparent redraws use straight-alpha luminous ink.
    internal static class ReferenceUIArt
    {
        public static Sprite Load(string name) => Resources.Load<Sprite>("MidnightHUD/ReferenceV14/HD_"+name)
            ?? Resources.Load<Sprite>("MidnightHUD/ReferenceV12/"+name);
        public static bool IsHD(Sprite sprite) => sprite && sprite.texture.name.StartsWith("HD_");
        public static Material MaterialFor(Sprite sprite) => IsHD(sprite)
            ? Resources.Load<Material>("MidnightHUD/ReferenceV14/TransparentGold") : GoldMaterial;
        public static Material GoldMaterial => Resources.Load<Material>("MidnightHUD/ReferenceV12/ReferenceGold");
        public static Material HealthFrameMaterial => Resources.Load<Material>("MidnightHUD/ReferenceV12/HealthFrame");
    }
}
