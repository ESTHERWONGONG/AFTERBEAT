using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Single palette for the placeholder art. Replace models without changing gameplay roots.</summary>
    public static class Palette
    {
        public static readonly Color Floor = Hex("675044");
        public static readonly Color Wood = Hex("352D2A");
        public static readonly Color WoodLight = Hex("866747");
        public static readonly Color Wall = Hex("374B50");
        public static readonly Color Trim = Hex("253438");
        public static readonly Color Girl = Hex("B18259");
        public static readonly Color Skin = Hex("E5C2A0");
        public static readonly Color Hair = Hex("302622");
        public static readonly Color Cloth = Hex("B9A78B");
        public static readonly Color Sweeper = Hex("927789");
        public static readonly Color Shadow = Hex("111D29");
        public static readonly Color Paper = Hex("C7BA97");
        public static readonly Color Ink = Hex("423C34");
        public static readonly Color Accent = Hex("F7BA60");
        public static readonly Color Warning = Hex("F16F62");
        public static readonly Color Cool = Hex("77B2D5");
        public static readonly Color Success = Hex("93D7AB");
        public static readonly Color Text = Hex("F2DEC0");
        public static readonly Color AmbientSky = Hex("697E99");
        public static readonly Color AmbientEquator = Hex("58606B");
        public static readonly Color AmbientGround = Hex("302D32");
        public static readonly Color KeyLight = Hex("FFE8CA");

        public static Color Hex(string value)
        {
            Color result;
            ColorUtility.TryParseHtmlString("#" + value, out result);
            return result;
        }
    }

    public static class PrimitiveFactory
    {
        public static Material Material(string name, Color color, float emission = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new System.InvalidOperationException("The Music Room environment requires URP/Lit. Install/enable the Universal Render Pipeline before building the placeholder scene.");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.color = color;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.16f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            return material;
        }

        public static GameObject Create(string name, PrimitiveType primitive, Transform parent,
            Vector3 localPosition, Vector3 localScale, Material material, bool collider = false)
        {
            var obj = GameObject.CreatePrimitive(primitive);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPosition;
            obj.transform.localScale = localScale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            var col = obj.GetComponent<Collider>();
            if (!collider && col != null)
            {
                col.enabled = false;
                if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col);
            }
            return obj;
        }
    }
}
