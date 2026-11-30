using UnityEngine;

namespace MidnightMusicRoom
{
    // Seven user-authored modules, composed only in the lower Boss hall.
    // Physical shell, pier colliders, exit fixtures, clocks and lights remain owned by existing systems.
    public static class ClockyardBossKitV53
    {
        const string Path = "Clockyard/BossKitV53/";
        static readonly string[] Names = { "Chandelier", "PointedArch", "WallNiche", "Column", "Cornice", "Banner", "Balustrade" };
        public static void FinishLighting(Transform hall)
        {
            if (!hall || !hall.Find("BossHall_ModularArtV53")) return;
            // Rebalance existing Boss-only diffuse fill for the supplied dark stone; no additional lights or shadows.
            foreach (var light in hall.GetComponentsInChildren<Light>())
            {
                if (light.name == "BossSideGalleryBounce")
                {
                    light.intensity = 76;
                    light.color = new Color(.83f, .85f, .90f);
                }
                else if (light.name == "UpperGalleryCoolRim") light.intensity = 54;
            }
        }
        public static bool Build(Transform hall, Transform dressing, Transform upper)
        {
            if (!hall || !dressing || !upper) return false;
            if (hall.Find("BossHall_ModularArtV53")) return true;
            var sources = new GameObject[Names.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = Resources.Load<GameObject>(Path + Names[i] + "/Prefabs/" + Names[i]);
                if (!sources[i]) return false;
            }
            var root = new GameObject("BossHall_ModularArtV53").transform;
            root.SetParent(hall, false);
            Transform Group(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(root, false);
                return t;
            }
            var arcade = Group("Arcades"); var niches = Group("WallNiches"); var gallery = Group("UpperGallery"); var lamps = Group("HangingLamps"); var flags = Group("Banners");
            GameObject Put(int source, Transform parent, string name, Vector3 world, Vector3 scale, float yaw = 0)
            {
                var go = Object.Instantiate(sources[source], parent, false);
                go.name = name;
                go.transform.localPosition = ClockyardBossHallLayout.Local(world);
                go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                go.transform.localScale = scale;
                return go;
            }
            const float floor = ClockyardBossHallLayout.FloorY;
            float[] bays = { 53.4f, 58.2f, 63f, 67.8f, 72.6f };
            float[] piers = { 51.3f, 55.5f, 56.1f, 60.3f, 60.9f, 65.1f, 65.7f, 69.9f, 70.5f, 74.7f };
            for (int side = 0; side < 2; side++)
            {
                bool south = side == 0;
                string tag = south ? "South" : "North";
                float lowerZ = south ? 45.2f : 61.6f;
                float upperZ = south ? 44.2f : 62.6f;
                float facing = south ? 180 : 0;
                for (int bay = 0; bay < bays.Length; bay++)
                {
                    float x = bays[bay];
                    Put(1, arcade, tag + "_LowerCrown_" + bay, new Vector3(x, floor, lowerZ), Vector3.one, facing);
                    Put(1, gallery, tag + "_UpperCrown_" + bay, new Vector3(x, floor + 5.645f, upperZ), new Vector3(1, .85f, .72f), facing);
                    // The second north bay contains the working victory door. Do not cover it.
                    if (south || bay != 1)
                        Put(2, niches, tag + "_LowerNiche_" + bay, new Vector3(x, floor + .08f, south ? 43.66f : 63.14f), Vector3.one, facing);
                    Put(2, niches, tag + "_UpperNiche_" + bay, new Vector3(x, floor + 5.8f, south ? 43.68f : 63.12f), new Vector3(1, .82f, 1), facing);
                    Put(4, gallery, tag + "_Cornice_" + bay, new Vector3(x, floor + 4.885f, south ? 44.3f : 62.5f), new Vector3(1, 1, 1.44f), facing);
                    Put(6, gallery, tag + "_Rail_" + bay, new Vector3(x, floor + 5.645f, south ? 45.1f : 61.7f), Vector3.one, facing);
                    if (bay % 2 == 0)
                        Put(5, flags, tag + "_UpperBanner_" + bay, new Vector3(x, floor + 6.1f, south ? 44.58f : 62.22f), Vector3.one, facing);
                }
                for (int pier = 0; pier < piers.Length; pier++)
                {
                    Put(3, arcade, tag + "_LowerColumn_" + pier, new Vector3(piers[pier], floor, lowerZ), new Vector3(.9375f, 1, 1), facing);
                    Put(3, gallery, tag + "_UpperColumn_" + pier, new Vector3(piers[pier], floor + 5.645f, upperZ), new Vector3(.9375f, .85f, .72f), facing);
                }
                for (int i = 0; i < 3; i++)
                {
                    // Deliberately outside the Boss descent column and the central three-bell fixture.
                    Put(0, lamps, tag + "_CandleChandelier_" + i, new Vector3(new[] { 54f, 63f, 72f }[i], floor + 6.15f, south ? 47.8f : 59f), Vector3.one);
                }
            }
            var anchors = upper.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter anchor = null;
            foreach (var candidate in anchors)
                if (candidate.name == "CeilingAnchor_NoCollision") { anchor = candidate; break; }
            if (anchor)
            {
                foreach (Transform lamp in lamps)
                {
                    float bottom = floor + 9.15f, top = floor + 12.98f;
                    var rod = new GameObject("CeilingDropRod", typeof(MeshFilter), typeof(MeshRenderer));
                    rod.transform.SetParent(lamp, true);
                    var position = lamp.position; position.y = (bottom + top) * .5f;
                    rod.transform.position = position;
                    rod.transform.rotation = Quaternion.identity;
                    rod.transform.localScale = new Vector3(.026f, (top - bottom) * .5f, .026f);
                    rod.GetComponent<MeshFilter>().sharedMesh = anchor.sharedMesh;
                    rod.GetComponent<MeshRenderer>().sharedMaterial = anchor.GetComponent<MeshRenderer>().sharedMaterial;
                }
            }
            Put(5, flags, "EntryBanner_South", new Vector3(48.83f, floor + 2.5f, 48.8f), Vector3.one, -90);
            Put(5, flags, "EntryBanner_North", new Vector3(48.83f, floor + 2.5f, 58f), Vector3.one, -90);
            // Superseded visuals only. The existing collision piers and doorway hierarchy remain active.
            foreach (Transform child in dressing)
            {
                if (child.name == "ArchCrown_Detail" || child.name == "Tripo_Pillar_ThreeLevels" || child.name.StartsWith("BossPillarArchV50_")) child.gameObject.SetActive(false);
                else if (child.name == "PierCollar")
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            foreach (Transform child in upper)
            {
                if (child.name == "ArchModule_Detail" || child.name.StartsWith("BossPillarArchV50_")) child.gameObject.SetActive(false);
                else if (child.name == "GalleryStoneRail" || child.name == "GalleryBaluster")
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            return true;
        }
    }
}
