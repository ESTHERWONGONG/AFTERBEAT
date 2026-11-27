using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Only visual children. Simulation / movement / camera anchors live outside this subtree.</summary>
    public static class ActorFactory
    {
        public static Transform CreateGirl(Transform parent)
        {
            var approved = Resources.Load<GameObject>("Characters/Xiami04/Xiami04");
            if (approved != null) return Object.Instantiate(approved, parent, false).transform;
            var root = new GameObject("GirlVisual_Placeholder").transform;
            root.SetParent(parent, false);
            var coat = PrimitiveFactory.Material("Girl_Coat", Palette.Girl);
            var face = PrimitiveFactory.Material("Girl_Skin", Palette.Skin);
            var hair = PrimitiveFactory.Material("Girl_Hair", Palette.Hair);
            var boot = PrimitiveFactory.Material("Girl_Boots", Palette.Wood);
            var mallet = PrimitiveFactory.Material("Mallet_Wood", Palette.WoodLight);
            var trim = PrimitiveFactory.Material("Girl_Trim", Palette.Paper);

            Part("Coat", PrimitiveType.Capsule, root, new Vector3(0, .47f, 0), new Vector3(.38f, .245f, .32f), coat);
            Part("Collar", PrimitiveType.Sphere, root, new Vector3(0, .68f, .07f), new Vector3(.32f, .09f, .27f), trim);
            Part("Head", PrimitiveType.Sphere, root, new Vector3(0, .88f, .015f), new Vector3(.39f, .43f, .38f), face);
            Part("HairCap", PrimitiveType.Sphere, root, new Vector3(0, .96f, -.025f), new Vector3(.43f, .33f, .41f), hair);
            Part("HairBack", PrimitiveType.Sphere, root, new Vector3(0, .84f, -.12f), new Vector3(.42f, .31f, .21f), hair);
            var left = Part("LeftFoot", PrimitiveType.Cube, root, new Vector3(-.115f, .09f, .045f), new Vector3(.15f, .18f, .24f), boot);
            left.transform.localRotation = Quaternion.Euler(0, -8, 0);
            var right = Part("RightFoot", PrimitiveType.Cube, root, new Vector3(.115f, .09f, .045f), new Vector3(.15f, .18f, .24f), boot);
            right.transform.localRotation = Quaternion.Euler(0, 8, 0);
            Part("LeftArm", PrimitiveType.Capsule, root, new Vector3(-.245f, .49f, .01f), new Vector3(.12f, .17f, .12f), coat).transform.localRotation = Quaternion.Euler(-15, 0, 18);
            Part("RightArm", PrimitiveType.Capsule, root, new Vector3(.24f, .50f, .05f), new Vector3(.12f, .17f, .12f), coat).transform.localRotation = Quaternion.Euler(-25, 0, -18);
            Part("LeftHand", PrimitiveType.Sphere, root, new Vector3(-.28f, .34f, .07f), new Vector3(.105f, .10f, .10f), face);
            Part("RightHand", PrimitiveType.Sphere, root, new Vector3(.28f, .36f, .12f), new Vector3(.105f, .10f, .10f), face);
            var pivot = new GameObject("HammerPivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(.29f, .39f, .14f);
            Part("Handle", PrimitiveType.Cylinder, pivot, new Vector3(0, .13f, .05f), new Vector3(.055f, .19f, .055f), boot).transform.localRotation = Quaternion.Euler(20, 0, 0);
            Part("Mallet", PrimitiveType.Cube, pivot, new Vector3(0, .33f, .12f), new Vector3(.31f, .17f, .17f), mallet);
            // Small bow reads as a girl silhouette without a finished character model.
            Part("BowLeft", PrimitiveType.Sphere, root, new Vector3(-.15f, .88f, -.20f), new Vector3(.15f, .095f, .07f), coat).transform.localRotation = Quaternion.Euler(0, 0, 25);
            Part("BowRight", PrimitiveType.Sphere, root, new Vector3(-.03f, .88f, -.20f), new Vector3(.15f, .095f, .07f), coat).transform.localRotation = Quaternion.Euler(0, 0, -25);
            return root;
        }

        public static Transform CreatePuppetTroupe(Transform parent, int design)
        {
            string[] names = { "EN01_CymbalAttendant", "EN02_SnareDeacon", "EN03_FinaleConductor" };
            var prefab = Resources.Load<GameObject>("Enemies/PuppetTroupe/" + names[Mathf.Clamp(design, 0, 2)]);
            return prefab != null ? Object.Instantiate(prefab, parent, false).transform : CreateDoll(parent, false);
        }

        public static Transform CreateDoll(Transform parent, bool sweeper)
        {
            var root = new GameObject(sweeper ? "SweeperVisual_Placeholder" : "DollVisual_Placeholder").transform;
            root.SetParent(parent, false);
            var cloth = PrimitiveFactory.Material(sweeper ? "Doll_PlumCloth" : "Doll_Linen", sweeper ? Palette.Sweeper : Palette.Cloth);
            var seam = PrimitiveFactory.Material("Doll_Seams", Palette.Wood);
            var ribbon = PrimitiveFactory.Material("Doll_Ribbon", sweeper ? Palette.Warning : Palette.Girl);
            Part("Body", PrimitiveType.Capsule, root, new Vector3(0, .43f, 0), new Vector3(.43f, .25f, .30f), cloth);
            Part("Head", PrimitiveType.Sphere, root, new Vector3(0, .85f, .015f), new Vector3(.48f, .44f, .40f), cloth);
            for (int i = -1; i <= 1; i += 2)
            {
                Part(i < 0 ? "LeftArm" : "RightArm", PrimitiveType.Capsule, root,
                    new Vector3(i * .29f, .45f, .015f), new Vector3(.15f, .18f, .15f), cloth).transform.localRotation = Quaternion.Euler(0, 0, i * 30);
                Part(i < 0 ? "LeftFoot" : "RightFoot", PrimitiveType.Sphere, root,
                    new Vector3(i * .14f, .10f, .065f), new Vector3(.21f, .21f, .25f), cloth);
                Part(i < 0 ? "LeftEar" : "RightEar", PrimitiveType.Capsule, root,
                    new Vector3(i * .26f, 1.00f, 0), new Vector3(.14f, .20f, .09f), cloth).transform.localRotation = Quaternion.Euler(0, 0, i * -40);
            }
            Part("NeckRibbon", PrimitiveType.Cube, root, new Vector3(0, .66f, .16f), new Vector3(.35f, .075f, .05f), ribbon);
            Part("RibbonTail", PrimitiveType.Cube, root, new Vector3(.055f, .55f, .18f), new Vector3(.075f, .22f, .04f), ribbon).transform.localRotation = Quaternion.Euler(0, 0, -15);
            // No eye ornament. Three tiny stitches give the placeholder a soft toy material cue.
            for (int i = -1; i <= 1; i++)
                Part("Stitch_" + i, PrimitiveType.Cube, root, new Vector3(i * .035f, .79f, .21f), new Vector3(.014f, .045f, .012f), seam).transform.localRotation = Quaternion.Euler(0, 0, -15);
            if (sweeper)
            {
                var sweep = new GameObject("SweepPivot").transform;
                sweep.SetParent(root, false);
                sweep.localPosition = new Vector3(.30f, .30f, 0);
                Part("SweepStick", PrimitiveType.Cylinder, sweep, new Vector3(0, 0, .34f), new Vector3(.055f, .34f, .055f), seam).transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            return root;
        }

        static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            return PrimitiveFactory.Create(name, type, parent, position, scale, material);
        }
    }
}
