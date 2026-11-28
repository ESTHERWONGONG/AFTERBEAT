using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Visual-only replacement from the user's two Rodin lamp sets.</summary>
    public static class ClockyardRodinLanterns
    {
        const string Root = "Clockyard/RodinLanternsV44/Prefabs/";
        public static void ReplaceHanging(Transform pivot)
        {
            if (!pivot || pivot.Find("Rodin_Hanging")) return;
            var prefab = Resources.Load<GameObject>(Root + "Hanging");
            if (!prefab) return; // Keep the original lamp if the optional art is absent.
            var go = Object.Instantiate(prefab, pivot, false);
            go.name = "Rodin_Hanging";
            go.transform.localPosition = new Vector3(0, -.74f, 0);
            // Keep the original chain, Light and BeatRig targets. Hide only old visual shells.
            foreach (Transform child in pivot)
                if (child.name == "Cap" || child.name == "Base" || child.name == "Cage" || child.name == "LightCore")
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
        public static void PlaceTable(Transform table, Vector3 dimensions)
        {
            if (!table || table.Find("Rodin_Table")) return;
            var prefab = Resources.Load<GameObject>(Root + "Table");
            if (!prefab) return;
            var go = Object.Instantiate(prefab, table, false);
            go.name = "Rodin_Table";
            go.transform.localPosition = new Vector3(dimensions.x * .32f, dimensions.y + .012f, dimensions.z * .24f);
            go.transform.localRotation = Quaternion.Euler(0, -12, 0);
            // The table's existing candles provide nearby light. No additional shadow maps.
        }
    }
}
