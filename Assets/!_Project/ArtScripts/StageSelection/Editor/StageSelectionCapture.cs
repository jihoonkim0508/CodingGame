using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.Defense.Editor;
using CodingGame.StageMap;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace CodingGame.Art.StageSelection.Editor
{
    // The real stage map in Play at 1920x1080, around island 4 (서버실): stage 4 locked (1-2 cleared, 3 open), the moment it
    // opens, the map after, island 4 up close (open, then cleared); then a mouse click on island 4 must enter stage 4 (Defense). Batchmode without
    // -nographics, like ScreenTour.RunDemo; quits by itself:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Art.StageSelection.Editor.StageSelectionCapture.Run -logFile capture.log
    // Writes TestResults/Editor/stage-select/*.png and result.txt.
    public static class StageSelectionCapture
    {
        const string Folder="TestResults/Editor/stage-select";
        static readonly System.Collections.Generic.Stack<IEnumerator> steps=new System.Collections.Generic.Stack<IEnumerator>();static bool failed;static string result="";

        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            PlayModeWindow.SetCustomRenderingResolution(1920,1080,"StageSelectionCapture");
            steps.Clear();steps.Push(Steps());failed=false;result="";EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            try{if(steps.Peek().MoveNext()){if(steps.Peek().Current is IEnumerator inner)steps.Push(inner);return;}steps.Pop();if(steps.Count>0)return;}
            catch(System.Exception e){steps.Clear();Debug.LogError("[StageSelectionCapture] "+e);result+="FAIL: "+e.Message+"\n";failed=true;}
            EditorApplication.update-=Tick;File.WriteAllText(Path.Combine(Folder,"result.txt"),result+(failed?"RESULT: FAIL":"RESULT: PASS"));
            Debug.Log("[StageSelectionCapture]\n"+result);
            if(System.Environment.GetCommandLineArgs().Contains("-executeMethod"))
                EditorApplication.playModeStateChanged+=state=>
                {
                    if(state!=PlayModeStateChange.EnteredEditMode)return;
                    FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes");
                    EditorApplication.delayCall+=()=>EditorApplication.Exit(failed?1:0);
                };
            EditorApplication.isPlaying=false;
        }
        static void Require(bool ok,string what){if(!ok)throw new System.Exception(what);result+="ok: "+what+"\n";}
        static IEnumerator Seconds(double count){for(double end=EditorApplication.timeSinceStartup+count;EditorApplication.timeSinceStartup<end;)yield return null;}
        static IEnumerator Until(System.Func<bool> done,double seconds=30){for(double end=EditorApplication.timeSinceStartup+seconds;!done()&&EditorApplication.timeSinceStartup<end;)yield return null;}
        static IEnumerator Wait(IEnumerator inner)=>inner; // run by Tick's stack
        static IEnumerator Shot(string name)
        {
            bool saved=false;var host=EditorCapture.Screen(Path.Combine(Folder,name+".png"),()=>saved=true);
            yield return Wait(Until(()=>saved,10));Object.Destroy(host);
            Require(saved,"picture "+name);
        }
        static StageMapController Map=>StageMapController.Current;
        static StageNode Node(int number)=>Map.Nodes.First(n=>n.Number==number);
        static IEnumerator Settled(){yield return Wait(Until(()=>Map&&!Map.Quiet&&!Map.IsUnlocking));yield return Wait(Seconds(1.5));}
        static IEnumerator Reload()
        {
            var old=Map;yield return Wait(Until(()=>GameFlow.LoadScene(GameFlow.StageScene)));
            yield return Wait(Until(()=>Map&&Map!=old));Require(Map!=old,"the map loads again");
        }
        // The map's camera paused for the picture, the cards hidden.
        static IEnumerator CloseUp(string name)
        {
            var camera=Camera.main;var mover=Object.FindFirstObjectByType<StageCameraController>();
            var position=camera.transform.position;var rotation=camera.transform.rotation;float fov=camera.fieldOfView;mover.enabled=false;
            var bounds=Node(4).VisualBounds;var view=Quaternion.Euler(32,-18,0);camera.fieldOfView=35;
            camera.transform.SetPositionAndRotation(bounds.center-view*Vector3.forward*StageCameraController.FrameDistance(camera,bounds,view),view);
            var canvas=GameObject.Find("StageMapCanvas");canvas.SetActive(false);
            yield return Shot(name);
            canvas.SetActive(true);camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;mover.enabled=true;
            yield return Seconds(1);
        }
        static IEnumerator Steps()
        {
            DevTest.PlayStageMap();
            yield return Wait(Until(()=>EditorApplication.isPlaying&&Map,60));
            Application.runInBackground=true;
            Require(Map.Nodes.Length==4,"four islands on the map");
            yield return Wait(Settled());
            // 1: islands 1-2 cleared, 3 open, 4 locked.
            StageProgress.MarkClearedForPreview(1);StageProgress.MarkClearedForPreview(2);StageProgress.ConsumePendingUnlock();StageProgress.ConsumePendingPurification();
            yield return Wait(Reload());yield return Wait(Settled());
            Require(Node(4).State==StageState.Locked&&Node(3).State==StageState.Available,"island 4 locked while 3 is open ("+string.Join(",",Map.Nodes.Select(n=>n.Number+":"+n.State))+")");
            yield return Wait(Shot("01_4번 섬 잠김"));
            // 2: stage 3 cleared, back on the map: island 3 purifies, the energy opens island 4.
            StageProgress.MarkClearedForPreview(3);
            yield return Wait(Reload());
            Require(Map.IsUnlocking&&Map.Spotlight==Node(3),"clearing 3 plays the purification and unlock");
            yield return Wait(Until(()=>Node(4).LockVisual.IsReleasing&&Node(4).LockVisual.ReleaseProgress>.35f,20));
            yield return Wait(Shot("02_4번 섬 열리는 순간"));
            yield return Wait(Settled());
            Require(Node(4).State==StageState.Available&&!Node(4).LockVisual.IsLocked&&Map.RecommendedStage==Node(4),"island 4 open and recommended");
            yield return Wait(Shot("03_4번 섬 열린 뒤 전체"));
            // 3: island 4 up close, open; then once stage 4 is cleared too (purified).
            yield return Wait(CloseUp("04_4번 섬 가까이"));
            StageProgress.MarkClearedForPreview(4);
            yield return Wait(Reload());yield return Wait(Settled());
            Require(Node(4).State==StageState.Cleared,"clearing 4 purifies the last island");
            yield return Wait(CloseUp("05_4번 섬 정화 후 가까이"));
            // 4: a mouse click on island 4 enters stage 4.
            var camera=Camera.main;
            var settings=InputSystem.settings;var behaviour=settings.editorInputBehaviorInPlayMode;var background=settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var mouse=InputSystem.AddDevice<Mouse>("StageSelectionCaptureMouse");
            try
            {
                var p=camera.WorldToScreenPoint(Node(4).transform.position+Vector3.up*.7f);var at=new Vector2(p.x,p.y);
                foreach(int buttons in new[]{0,0,1,0}){InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=(ushort)buttons});yield return Wait(Seconds(.15));}
                Require(StageProgress.SelectedStage==4&&Map.Entering,"clicking island 4 chooses stage 4");
                yield return Wait(Until(()=>SceneManager.GetActiveScene().name==GameFlow.DefenseScene,15));
                Require(SceneManager.GetActiveScene().name==GameFlow.DefenseScene,"stage 4 opens the battle scene");
            }
            finally
            {
                if(mouse.added)InputSystem.RemoveDevice(mouse);
                settings.editorInputBehaviorInPlayMode=behaviour;settings.backgroundBehavior=background;
            }
        }
    }
}
