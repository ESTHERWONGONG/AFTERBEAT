using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    // User-supplied complete pier-and-arch modules; existing physical piers stay in place.
    public static class ClockyardBossPillarArches
    {
        public static void Replace(Transform dressing, Transform upper)
        {
            if (!dressing || !upper) return;
            var source = Resources.Load<GameObject>("Clockyard/BossPillarsV50/Prefabs/BossPillarArch");
            if (!source) return;
            ReplaceRow(dressing, "ArchCrown_Detail", "Lower", source);
            ReplaceRow(upper, "ArchModule_Detail", "Upper", source);
            foreach (Transform child in dressing)
            {
                if (child.name == "Tripo_Pillar_ThreeLevels") child.gameObject.SetActive(false);
                else if (child.name == "PierCollar")
                    foreach (var renderer in child.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            }
        }

        static void ReplaceRow(Transform parent, string oldName, string tier, GameObject source)
        {
            var originals = new List<Transform>();
            foreach (Transform child in parent) if (child.name == oldName) originals.Add(child);
            for (int i = 0; i < originals.Count; i++)
            {
                var old = originals[i];
                string name = "BossPillarArchV50_" + tier + "_" + i;
                if (!parent.Find(name))
                {
                    var next = Object.Instantiate(source, parent, false);
                    next.name = name;
                    next.transform.localPosition = old.localPosition;
                    next.transform.localRotation = old.localRotation;
                    next.transform.localScale = old.localScale;
                    // Imported meshes have a foot pivot; seat the upper tier on its existing ledge.
                    if (tier == "Upper")
                    {
                        var ledge = parent.Find("FalseGalleryLedge");
                        if (ledge)
                        {
                            float top = ledge.GetComponent<Renderer>().bounds.max.y;
                            float foot = next.GetComponent<LODGroup>().GetLODs()[0].renderers[0].bounds.min.y;
                            next.transform.position += Vector3.up * (top - foot);
                        }
                    }
                }
                old.gameObject.SetActive(false);
            }
        }
    }
}
