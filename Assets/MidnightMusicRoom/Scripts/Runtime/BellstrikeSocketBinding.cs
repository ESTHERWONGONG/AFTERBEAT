using System.Collections;
using UnityEngine;

namespace MidnightMusicRoom
{
    /// <summary>Owned by the accessory socket. Binds visuals without editing the combat controller.</summary>
    [DisallowMultipleComponent]
    public sealed class BellstrikeSocketBinding : MonoBehaviour
    {
        [HideInInspector] public string sourceSHA256;
        IEnumerator Start()
        {
            if(name!="BellstrikeSocket")yield break;
            // ActorFactory creates the player inside the controller's startup. Wait only for its owner.
            for(int frame=0;frame<30;frame++)
            {
                foreach(var game in Object.FindObjectsByType<FreeRhythmCombatController>())
                    if(game.PlayerRoot && transform.IsChildOf(game.PlayerRoot) && game.Clock!=null)
                    {GauntletGlowPresentation.Attach(game,transform);yield break;}
                yield return null;
            }
        }
    }
}
