using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Each room supplies stationary, architectural origins to the existing beat-note paths.</summary>
    [DefaultExecutionOrder(840)]
    public sealed class ClockyardRouteEmitters : MonoBehaviour
    {
        FreeRhythmCombatController game;
        WorldBeatNotesPresentation notes;
        Transform originalLeft,originalRight;
        readonly Transform[] left=new Transform[12], right=new Transform[12];
        int current=-2;
        float nextLookup;

        public void Initialize(FreeRhythmCombatController owner)
        {
            game=owner;
            var roots=new GameObject("RegionalNoteSources").transform;
            roots.SetParent(transform,false);
            // Lantern lintel / cloister parapet / slatted side-light / sanctuary arch respectively.
            Create(roots,0,"01_LampGallery",new Vector3(1.3f,3.05f,4.5f),new Vector3(5.45f,3.12f,5.55f));
            Create(roots,1,"02_BellCloister",new Vector3(.8f,2.65f,12.75f),new Vector3(5.22f,3.25f,11.10f));
            Create(roots,2,"03_SlantCourt",new Vector3(6.2f,3.05f,10.75f),new Vector3(9.70f,3.35f,12.2f));
            Create(roots,3,"05_Chapel",new Vector3(13.30f,3.0f,13.7f),new Vector3(18.45f,3.65f,14.8f));
            Create(roots,4,"V17_NorthPassageNear",new Vector3(2.25f,3.05f,10.8f),new Vector3(4.95f,3.05f,12.4f),true);
            Create(roots,5,"V17_NorthPassageFar",new Vector3(2.25f,3.05f,20.4f),new Vector3(4.95f,3.05f,24f),true);
            Create(roots,6,"V17_EastPassageNear",new Vector3(15.6f,3.05f,28.65f),new Vector3(18f,3.05f,33.7f),true);
            Create(roots,7,"V17_EastPassageFar",new Vector3(27.6f,3.05f,28.65f),new Vector3(31.8f,3.05f,33.7f),true);
            Create(roots,8,"V19_DescendingStair",ClockyardRouteGeometry.PlaceExpanded(new Vector3(42f,3.05f,35.9f)),ClockyardRouteGeometry.PlaceExpanded(new Vector3(47f,3.05f,38.5f)),true);
            Create(roots,9,"V19_LowerLanding",ClockyardRouteGeometry.PlaceExpanded(new Vector3(50f,3.05f,35.9f)),ClockyardRouteGeometry.PlaceExpanded(new Vector3(52f,3.05f,38.5f)),true);
            Create(roots,10,"V21_UpperL_North",new Vector3(31.1f,3.05f,35.3f),new Vector3(34.2f,3.05f,36.6f),true);
            Create(roots,11,"V21_UpperL_StairApproach",new Vector3(36.4f,3.05f,35.9f),new Vector3(39f,3.05f,38.5f),true);
        }

        void Create(Transform root,int i,string area,Vector3 l,Vector3 r,bool alreadyExpanded=false)
        {
            var pair=new GameObject(area).transform;pair.SetParent(root,false);
            left[i]=new GameObject("Left").transform;left[i].SetParent(pair,false);left[i].localPosition=alreadyExpanded?l:ClockyardRouteGeometry.ExpandLocal(l);
            right[i]=new GameObject("Right").transform;right[i].SetParent(pair,false);right[i].localPosition=alreadyExpanded?r:ClockyardRouteGeometry.ExpandLocal(r);
        }

        void LateUpdate()
        {
            if(!game || !game.PlayerRoot)return;
            if(!notes)
            {
                if(Time.unscaledTime<nextLookup)return;
                nextLookup=Time.unscaledTime+.5f;
                var candidate=Object.FindAnyObjectByType<WorldBeatNotesPresentation>();
                if(!candidate||!candidate.IsReady||!candidate.leftEmitter||!candidate.rightEmitter)return;
                notes=candidate;originalLeft=notes.leftEmitter;originalRight=notes.rightEmitter;current=-2;
            }
            int index=-1;
            if(game.Section!=FreeRhythmCombatController.ClockyardSection.EntranceBattle)
            {
                Vector3 local=transform.InverseTransformPoint(game.PlayerPosition);
                Vector3 expanded=local/1.2f,cell=ClockyardRouteGeometry.OriginalCell(local);
                if(game.Section>=FreeRhythmCombatController.ClockyardSection.Chapel&&expanded.x>=43.5f&&local.y<-2.7f)index=3;
                else if(expanded.x>=41.5f)index=9;
                else if(expanded.x>=33.5f&&expanded.z>=29.5f)index=8;
                else if(expanded.x>=28.5f&&expanded.z>=29.5f)index=11;
                else if(expanded.x>=25.5f&&expanded.z>=27.5f)index=10;
                else if(expanded.z>5.5f&&expanded.z<21.5f&&expanded.x>1.5f&&expanded.x<4.5f)index=expanded.z<14?4:5;
                else if(expanded.x>8.5f&&expanded.x<28.5f&&expanded.z>24.5f&&expanded.z<27.5f)index=expanded.x<19?6:7;
                else if(cell.z<5.4f)index=0;
                else if(cell.x<4.7f)index=1;
                else index=2;
            }
            if(index==current)return;
            current=index;
            notes.leftEmitter=index<0?originalLeft:left[index];
            notes.rightEmitter=index<0?originalRight:right[index];
        }

        void OnDisable()
        {
            if(notes){notes.leftEmitter=originalLeft;notes.rightEmitter=originalRight;}
            current=-2;
        }
    }
}
