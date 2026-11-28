using UnityEngine;

namespace MidnightMusicRoom
{
    // Replaces only the altar artwork; the accepted platform collision and lighting remain.
    public static class ClockyardBossMadonna
    {
        public static void ReplaceAltar(Transform dressing)
        {
            if (!dressing || dressing.Find("Boss_Madonna_GrandAltar")) return;
            var source = Resources.Load<GameObject>("Clockyard/BossMadonnaV46/Prefabs/Madonna");
            if (!source) return;
            var instance = Object.Instantiate(source, dressing, false);
            instance.name = "Boss_Madonna_GrandAltar";
            instance.transform.localPosition = ClockyardBossHallLayout.Local(new Vector3(73.37f, ClockyardBossHallLayout.FloorY + .04f, 53.4f));
            instance.transform.localRotation = Quaternion.Euler(0, 90, 0);
            foreach (Transform child in dressing)
            {
                bool oldAltar = child.name == "M04_covered_marker" || child.name == "AltarLowerDais" || child.name == "AltarUpperDais" || child.name == "AltarTable";
                var p = child.position;
                bool oldAltarCandle = (child.name == "Wax" || child.name == "Flame") && p.x > 72.8f && p.x < 73.7f && p.z > 50.3f && p.z < 56.5f && p.y > ClockyardBossHallLayout.FloorY + 1.5f && p.y < ClockyardBossHallLayout.FloorY + 2.3f;
                if (oldAltar || oldAltarCandle)
                    foreach (var renderer in child.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            }
        }
    }
}
