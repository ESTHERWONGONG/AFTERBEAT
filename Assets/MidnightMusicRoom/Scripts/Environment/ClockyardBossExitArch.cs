using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    // Fit the existing decorative exit arch to its existing door, not the wider arcade bay.
    [DisallowMultipleComponent]
    public sealed class ClockyardBossExitArch : MonoBehaviour
    {
        const float HalfOpening = 1.08f, SpringHeight = 2.55f, Rise = .80f;
        Mesh ownedSpandrels;
        public bool Initialized { get; private set; }
        public static void Attach(GameObject root)
        {
            if (root && !root.GetComponent<ClockyardBossExitArch>()) root.AddComponent<ClockyardBossExitArch>();
        }
        IEnumerator Start()
        {
            var detail = GetComponent<ClockyardDetailPass>();
            while (detail && !detail.Initialized && string.IsNullOrEmpty(detail.Failure)) yield return null;
            var tripo = GetComponent<ClockyardTripoArchitecturePass>();
            while (tripo && !tripo.Initialized && string.IsNullOrEmpty(tripo.Failure)) yield return null;
            if (!tripo || !tripo.Initialized) yield break;
            Fit();
        }
        public void Fit()
        {
            if (Initialized) return;
            var architecture = transform.Find("01_StaticArchitecture");
            var door = transform.Find("02_ReplaceableProps/06_SideDoors");
            var arch = architecture ? architecture.Find("CathedralInnerArch") : null;
            var crown = arch ? arch.Find("Tripo_ArchPierSet/ArchCrown_Detail") : null;
            var lintel = transform.Find("BossHall_20x28_PhysicalShell/NorthExitLintel");
            if (!door || !arch || !crown || !lintel) throw new InvalidOperationException("Boss exit arch mounts missing.");

            var position = arch.position;
            position.x = door.position.x;
            arch.position = position;
            // Retain the original two simple pier colliders, now aligned with their visible jambs.
            arch.localScale = new Vector3(HalfOpening / 1.8f, SpringHeight / 3f, 1.05f);
            float crownY = (Rise / 1.8f) / arch.localScale.y;
            crown.localScale = new Vector3(1, crownY, 1);
            crown.localPosition = new Vector3(0, 3f * (1f - crownY), 0);

            var patch = new GameObject("BossExit_ArchedWallInfill", typeof(MeshFilter), typeof(MeshRenderer));
            patch.transform.SetParent(transform, false);
            patch.transform.SetPositionAndRotation(door.position, door.rotation);
            ownedSpandrels = BuildSpandrels(door);
            patch.GetComponent<MeshFilter>().sharedMesh = ownedSpandrels;
            patch.GetComponent<MeshRenderer>().sharedMaterial = lintel.GetComponent<Renderer>().sharedMaterial;
            // Keep the existing candle group beside the newly aligned left jamb.
            var props = transform.Find("02_ReplaceableProps");
            Vector3 candleSeat = door.position + new Vector3(-1.3f, .08f, -.3f);
            foreach (Transform child in props)
                if (child.name == "Votive_StaticBody" && Mathf.Abs(child.position.x - candleSeat.x) < .25f &&
                    Mathf.Abs(child.position.y - candleSeat.y) < .02f && Mathf.Abs(child.position.z - candleSeat.z) < .16f)
                    child.position += Vector3.left * .4f;
            foreach (var light in GetComponentsInChildren<Light>())
                if (light.name == "VotiveWarmPool" && Vector3.Distance(light.transform.position, candleSeat + Vector3.up * .5f) < .02f)
                    light.transform.position += Vector3.left * .4f;
            Initialized = true;
        }
        Mesh BuildSpandrels(Transform door)
        {
            var vertices = new List<Vector3>();var uv = new List<Vector2>();var triangles = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int n = vertices.Count;
                var normal = Vector3.Cross(b - a, c - a).normalized;
                foreach (var v in new[] { a, b, c, d })
                {
                    vertices.Add(v);var p = door.TransformPoint(v);
                    uv.Add(Mathf.Abs(normal.y) > .5f ? new Vector2(p.x, p.z) / 3.5f : new Vector2(p.x, p.y) / 3.5f);
                }
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            float Bottom(float x) => SpringHeight + Rise * Mathf.Sqrt(Mathf.Max(0, 1 - x * x / (HalfOpening * HalfOpening)));
            const float front = .14f, back = .46f, top = 3.5f;
            for (int i = 0; i < 64; i++)
            {
                float x0 = -1.2f + 2.4f * i / 64f, x1 = -1.2f + 2.4f * (i + 1) / 64f;
                float y0 = Bottom(x0), y1 = Bottom(x1);
                Face(new Vector3(x0,y0,front),new Vector3(x0,top,front),new Vector3(x1,top,front),new Vector3(x1,y1,front));
                Face(new Vector3(x1,y1,back),new Vector3(x1,top,back),new Vector3(x0,top,back),new Vector3(x0,y0,back));
                Face(new Vector3(x0,y0,back),new Vector3(x0,y0,front),new Vector3(x1,y1,front),new Vector3(x1,y1,back));
                if (i == 0) Face(new Vector3(x0,y0,back),new Vector3(x0,top,back),new Vector3(x0,top,front),new Vector3(x0,y0,front));
                if (i == 63) Face(new Vector3(x1,y1,front),new Vector3(x1,top,front),new Vector3(x1,top,back),new Vector3(x1,y1,back));
            }
            var mesh = new Mesh { name = "BossExit_DoorMatchedSpandrels" };
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
        }
        void OnDestroy() { if (ownedSpandrels) Destroy(ownedSpandrels); }
    }
}
