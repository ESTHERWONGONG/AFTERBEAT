using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MidnightMusicRoom
{
    /// <summary>Local material finish and small tabletop storytelling; no combat, colliders or global grade.</summary>
    public sealed class ClockyardSurfaceFinish : MonoBehaviour
    {
        readonly Dictionary<Material, Material> finish = new Dictionary<Material, Material>();
        readonly List<Material> ownedMaterials = new List<Material>();
        readonly List<Mesh> ownedMeshes = new List<Mesh>();
        readonly List<SurfaceBinding> bindings = new List<SurfaceBinding>();
        readonly List<LightBinding> lights = new List<LightBinding>();
        readonly List<GameObject> clusters = new List<GameObject>();
        readonly List<MeshBinding> bevels = new List<MeshBinding>();
        struct MeshBinding { public MeshFilter filter; public Mesh original, beveled; }
        public int BeveledStoneCount => bevels.Count;
        Texture2D stoneNormal;
        bool initialized;
        public bool EnabledFinish { get; private set; }
        public int TunedMaterialCount => finish.Count;
        public int PropClusterCount => clusters.Count;
        struct SurfaceBinding { public Renderer renderer; public Material[] before, after; }
        struct LightBinding { public Light light; public LightShadows shadows; public float strength, bias, normalBias; }

        public static ClockyardSurfaceFinish Attach(GameObject environment)
        {
            if (!environment) return null;
            var result = environment.GetComponent<ClockyardSurfaceFinish>();
            if (!result) result = environment.AddComponent<ClockyardSurfaceFinish>();
            result.Initialize();
            return result;
        }

        void Initialize()
        {
            if (initialized) return;
            initialized = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var before = renderer.sharedMaterials;
                var after = (Material[])before.Clone();
                bool changed = false;
                for (int i = 0; i < after.Length; i++)
                {
                    var tuned = FinishMaterial(before[i]);
                    if (tuned != null) { after[i] = tuned; changed = true; }
                }
                if (changed) bindings.Add(new SurfaceBinding { renderer = renderer, before = before, after = after });
            }
            // Keep the same light, location, intensity and warm colour. Only enable its missing local shadows.
            foreach (var light in GetComponentsInChildren<Light>(true))
                if (light.name == "03_LocalGoldenLouver")
                    lights.Add(new LightBinding { light = light, shadows = light.shadows, strength = light.shadowStrength,
                        bias = light.shadowBias, normalBias = light.shadowNormalBias });
            BuildStoneEdgeBevels();
            BuildTableDetails();
            SetFinish(true);
            ClockyardAirAtmosphere.Attach(gameObject);
        }

        Material FinishMaterial(Material original)
        {
            if (!original) return null;
            if (finish.TryGetValue(original, out var cached)) return cached;
            string name = original.name.Replace(" (Instance)", "");
            float metallic = 0, smooth = 0;
            bool stone = false;
            switch (name)
            {
                case "CY_ConcertSlate": case "CY_ChoirSlate": smooth = .80f; break;
                case "CY_BlueAshlar": smooth = .12f; stone = true; break;
                case "CY_WornEdges": smooth = .19f; stone = true; break;
                case "CY_FloorStone": smooth = .24f; stone = true; break;
                case "CY_DustyLinen": case "CY_RitualBanner_WeightedPrint": smooth = .055f; break;
                case "CY_DarkOak": smooth = .21f; break;
                case "CY_BlackIron": metallic = .72f; smooth = .23f; break;
                case "CY_AgedBronze": metallic = .74f; smooth = .34f; break;
                default: return null; // Imported M01–M05 and character materials retain all authored PBR maps.
            }
            var copy = new Material(original) { name = name + "_SurfaceV15" };
            if (copy.HasProperty("_Metallic")) copy.SetFloat("_Metallic", metallic);
            if (copy.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", smooth);
            if (name == "CY_ConcertSlate" || name == "CY_ChoirSlate")
            {
                if (copy.HasProperty("_BumpScale")) copy.SetFloat("_BumpScale", .68f);
            }
            else if (stone && copy.HasProperty("_BumpMap") && copy.GetTexture("_BumpMap") == null)
            {
                if (!stoneNormal) stoneNormal = BuildFineStoneNormal();
                copy.SetTexture("_BumpMap", stoneNormal);
                copy.SetFloat("_BumpScale", name == "CY_WornEdges" ? .16f : .24f);
                copy.EnableKeyword("_NORMALMAP");
            }
            finish.Add(original, copy); ownedMaterials.Add(copy);
            return copy;
        }

        static Texture2D BuildFineStoneNormal()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            { name = "Clockyard_FineStone_TangentNormal", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var pixels = new Color[size * size];
            // Periodic tiny relief: subdued surface normals, without repainting or brightening the stone albedo.
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float u = x * Mathf.PI * 2 / size, v = y * Mathf.PI * 2 / size;
                float dx = .11f * Mathf.Sin(u * 7 + Mathf.Sin(v * 3)) + .045f * Mathf.Cos(u * 17 + v * 11);
                float dy = .10f * Mathf.Cos(v * 9 + Mathf.Sin(u * 4)) + .04f * Mathf.Sin(v * 19 - u * 13);
                var normal = new Vector3(dx, dy, 1).normalized;
                pixels[y * size + x] = new Color(normal.x * .5f + .5f, normal.y * .5f + .5f, normal.z * .5f + .5f, 1);
            }
            texture.SetPixels(pixels); texture.Apply(true, true);
            return texture;
        }

        public void SetFinish(bool enabled)
        {
            foreach (var binding in bindings)
                if (binding.renderer) binding.renderer.sharedMaterials = enabled ? binding.after : binding.before;
            foreach (var binding in lights)
            {
                if (!binding.light) continue;
                binding.light.shadows = enabled ? LightShadows.Soft : binding.shadows;
                binding.light.shadowStrength = enabled ? .78f : binding.strength;
                binding.light.shadowBias = enabled ? .04f : binding.bias;
                binding.light.shadowNormalBias = enabled ? .20f : binding.normalBias;
            }
            foreach (var mesh in bevels) if (mesh.filter) mesh.filter.sharedMesh = enabled ? mesh.beveled : mesh.original;
            foreach (var cluster in clusters) if (cluster) cluster.SetActive(enabled);
            EnabledFinish = enabled;
        }

        // Only the existing box-built architectural trims are chamfered. Imported Tripo arch meshes
        // and every collision boundary stay intact. A centimetre-scale bevel gives warm grazing light
        // a real face to catch instead of painting brighter outlines onto the stone.
        void BuildStoneEdgeBevels()
        {
            var architecture = transform.Find("01_StaticArchitecture");
            if (!architecture) return;
            foreach (var filter in architecture.GetComponentsInChildren<MeshFilter>(true))
            {
                string name = filter.name;
                if (name != "Buttress" && name != "ButtressCoping" && name != "Plinth" &&
                    name != "Capital" && name != "Coping" && name != "Footing") continue;
                var original = filter.sharedMesh;
                if (!original || original.vertexCount != 24 || original.triangles.Length != 36) continue;
                Vector3 scale = filter.transform.lossyScale;
                var bevel = new Vector3(Mathf.Clamp(.018f/Mathf.Max(.001f,Mathf.Abs(scale.x)),.001f,.10f),
                    Mathf.Clamp(.018f/Mathf.Max(.001f,Mathf.Abs(scale.y)),.001f,.10f),
                    Mathf.Clamp(.018f/Mathf.Max(.001f,Mathf.Abs(scale.z)),.001f,.10f));
                var mesh = BeveledBox(bevel);
                bevels.Add(new MeshBinding { filter=filter, original=original, beveled=mesh });
                ownedMeshes.Add(mesh);
            }
        }

        static Mesh BeveledBox(Vector3 bevel)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();var uv=new List<Vector2>();
            System.Action<Vector3[]> face = points =>
            {
                Vector3 centre=Vector3.zero;foreach(var v in points)centre+=v;
                var normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]);
                if(Vector3.Dot(normal,centre)<0) System.Array.Reverse(points);
                int start=vertices.Count;normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
                foreach(var v in points)
                {
                    vertices.Add(v);
                    uv.Add(Mathf.Abs(normal.y)>.7f?new Vector2(v.x+.5f,v.z+.5f):
                        Mathf.Abs(normal.x)>.7f?new Vector2(v.z+.5f,v.y+.5f):new Vector2(v.x+.5f,v.y+.5f));
                }
                for(int i=1;i<points.Length-1;i++){triangles.Add(start);triangles.Add(start+i);triangles.Add(start+i+1);}
            };
            for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2)
            {
                int a=(axis+1)%3,b=(axis+2)%3;var points=new Vector3[4];
                int[] signsA={-1,1,1,-1},signsB={-1,-1,1,1};
                for(int i=0;i<4;i++){points[i][axis]=sign*.5f;points[i][a]=signsA[i]*(.5f-bevel[a]);points[i][b]=signsB[i]*(.5f-bevel[b]);}face(points);
            }
            for(int a=0;a<3;a++)for(int b=a+1;b<3;b++)for(int sa=-1;sa<=1;sa+=2)for(int sb=-1;sb<=1;sb+=2)
            {
                int c=3-a-b;var points=new Vector3[4];
                for(int i=0;i<4;i++)
                {
                    bool onA=i<2;points[i][a]=sa*(onA?.5f:.5f-bevel[a]);points[i][b]=sb*(onA?.5f-bevel[b]:.5f);
                    points[i][c]=(i==0||i==3?-1:1)*(.5f-bevel[c]);
                }face(points);
            }
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                Vector3 sign=new Vector3(x,y,z);var points=new Vector3[3];
                for(int a=0;a<3;a++)for(int d=0;d<3;d++)points[a][d]=sign[d]*(d==a?.5f:.5f-bevel[d]);face(points);
            }
            var mesh=new Mesh{name="Clockyard_Stone_18mmChamfer"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
        }

        Material DetailMaterial(string name, Color colour, float metal, float smoothness)
        {
            var template = Resources.Load<Material>("PrototypeShaders/Lit");
            if (!template) return null;
            var material = new Material(template) { name = name };
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Metallic", metal); material.SetFloat("_Smoothness", smoothness);
            material.SetColor("_EmissionColor", Color.black);
            ownedMaterials.Add(material);
            return material;
        }

        void BuildTableDetails()
        {
            var props = transform.Find("02_ReplaceableProps");
            if (!props) return;
            var paper = DetailMaterial("CY_V15_AgedScorePaper", new Color(.58f, .50f, .37f), 0, .035f);
            var binding = DetailMaterial("CY_V15_BookBinding", new Color(.16f, .125f, .105f), 0, .16f);
            var brass = DetailMaterial("CY_V15_SmallBrass", new Color(.46f, .31f, .12f), .72f, .32f);
            var ink = DetailMaterial("CY_V15_ScoreInk", new Color(.09f, .073f, .053f), 0, .03f);
            if (!paper || !binding || !brass || !ink) return;
            AddBook(props.Find("BC1_FreeBenchReplacement"), new Vector3(-.06f, .714f, .22f), -10, paper, binding, brass, ink, false);
            AddBook(props.Find("BC1_FreeCabinetReplacement"), new Vector3(0, 1.315f, .23f), 11, paper, binding, brass, ink, true);
            AddBook(props.Find("BC1_02_PrayerCabinet"), new Vector3(-.40f, .815f, .22f), -7, paper, binding, brass, ink, false);
        }

        void AddBook(Transform table, Vector3 position, float yaw, Material paper, Material binding, Material brass, Material ink, bool open)
        {
            if (!table) return;
            var cluster = new GameObject(open ? "V15_OpenMusicFolio" : "V15_BoundScoreAndBrassClip").transform;
            cluster.SetParent(table, false); cluster.localPosition = position; cluster.localRotation = Quaternion.Euler(0, yaw, 0);
            var parts = new Dictionary<Material, List<GameObject>>();
            float width = open ? .62f : .46f, depth = .31f;
            Box(parts, cluster, "LowerCover", new Vector3(0,.009f,0), new Vector3(width,.018f,depth), binding);
            Box(parts, cluster, "PageBlock", new Vector3(0,.038f,0), new Vector3(width-.024f,.040f,depth-.018f), paper);
            if (!open)
            {
                Box(parts, cluster, "UpperCover", new Vector3(0,.064f,0), new Vector3(width,.015f,depth), binding);
                Box(parts, cluster, "Spine", new Vector3(-width*.5f+.009f,.037f,0), new Vector3(.020f,.07f,depth), binding);
                Box(parts, cluster, "BrassClasp", new Vector3(width*.31f,.073f,-.015f), new Vector3(.045f,.007f,.095f), brass);
                for (int i=0;i<2;i++) Box(parts, cluster, "SpineBand", new Vector3(-width*.5f+.006f,.075f,(i==0?-.095f:.095f)),new Vector3(.052f,.007f,.014f),brass);
            }
            else
            {
                Box(parts, cluster, "BindingValley", new Vector3(0,.061f,0), new Vector3(.008f,.003f,depth-.024f), binding);
                for (int side=-1;side<=1;side+=2)
                {
                    for (int system=0;system<2;system++)
                    {
                        for (int line=0;line<5;line++)
                            Box(parts, cluster, "Staff", new Vector3(side*.155f,.0605f,-.085f+system*.11f+line*.012f),
                                new Vector3(.235f,.0012f,.0017f), ink);
                        for (int note=0;note<3;note++)
                        {
                            float x=side*.155f-.073f+note*.071f, z=-.073f+system*.11f+(note%2)*.012f;
                            Box(parts, cluster, "NoteHead",new Vector3(x,.062f,z),new Vector3(.013f,.002f,.008f),ink);
                            Box(parts, cluster, "NoteStem",new Vector3(x+.006f,.062f,z+.014f),new Vector3(.0015f,.002f,.027f),ink);
                        }
                    }
                }
                Box(parts, cluster, "PageClip",new Vector3(.254f,.066f,.085f),new Vector3(.020f,.008f,.070f),brass);
            }
            CombineParts(cluster, parts);
            clusters.Add(cluster.gameObject);
        }

        static void Box(Dictionary<Material,List<GameObject>> parts, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);piece.name=name;
            piece.transform.SetParent(parent,false);piece.transform.localPosition=position;piece.transform.localScale=scale;
            var collider=piece.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            piece.GetComponent<Renderer>().sharedMaterial=material;
            if(!parts.TryGetValue(material,out var list))parts[material]=list=new List<GameObject>();
            list.Add(piece);
        }

        void CombineParts(Transform cluster, Dictionary<Material,List<GameObject>> parts)
        {
            foreach(var batch in parts)
            {
                var combines=new CombineInstance[batch.Value.Count];
                for(int i=0;i<combines.Length;i++)
                {
                    var piece=batch.Value[i];
                    combines[i]=new CombineInstance { mesh=piece.GetComponent<MeshFilter>().sharedMesh,
                        transform=cluster.worldToLocalMatrix*piece.transform.localToWorldMatrix };
                    piece.SetActive(false);Destroy(piece);
                }
                var mesh=new Mesh{name="Clockyard_TableDetail_"+batch.Key.name};
                mesh.CombineMeshes(combines,true,true);mesh.RecalculateBounds();ownedMeshes.Add(mesh);
                var part=new GameObject(batch.Key.name,typeof(MeshFilter),typeof(MeshRenderer));part.transform.SetParent(cluster,false);
                part.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=part.GetComponent<MeshRenderer>();renderer.sharedMaterial=batch.Key;
                renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;
            }
        }

        void OnDestroy()
        {
            SetFinish(false);
            foreach(var cluster in clusters)if(cluster)Destroy(cluster);
            foreach(var material in ownedMaterials)if(material)Destroy(material);
            foreach(var mesh in ownedMeshes)if(mesh)Destroy(mesh);
            if(stoneNormal)Destroy(stoneNormal);
        }
    }
}
