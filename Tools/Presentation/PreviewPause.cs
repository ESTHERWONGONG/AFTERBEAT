using System;
using System.Threading.Tasks;
using MidnightMusicRoom;
using UnityEngine;

if(!Application.isPlaying)throw new InvalidOperationException("Start the review Play Mode session first.");
var game=UnityEngine.Object.FindAnyObjectByType<FreeRhythmCombatController>();
if(!game)throw new InvalidOperationException("The concert scene is not open.");
game.ReadHardwareInput=false;
game.StartRun();
await Task.Delay(400);
if(!game.Paused)game.TogglePause();
await Task.Delay(400);
var hud=UnityEngine.Object.FindAnyObjectByType<FreeCombatHud>();
return new{page=hud.MenuPage,paused=game.Paused,frame=Time.frameCount};
