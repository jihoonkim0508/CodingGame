using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.StageMap;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CodingGame.Art.StageSelection.Editor
{
    // Batch-only: renders each stage 4 island option as the 4th island of the stage select (with the island cards)
    // and a closer view, into 시안/2026-12-03/4스테이지 선택 섬/. The scene is not saved; generated StageFourOption assets are scratch.
    public static class StageFourPreview
    {
        const string Out="시안/2026-12-03/4스테이지 선택 섬";
        public static void Run()=>Render(new[]{1,2,3,4},Out,option=>"시안 "+option+" "+StageSelectionModels.StageFourTitles[option-1]);
        // Option 5 (서버실) alone, into its own folder.
        public static void RunServerRoom()=>Render(new[]{5},"시안/2026-12-03/4스테이지 서버실",option=>"서버실 선택 섬");
        static void Render(int[] options,string Out,Func<int,string> naming)
        {
            try
            {
                var scene=EditorSceneManager.OpenScene(StageSelectionScene.Path);
                var world=scene.GetRootGameObjects().First(g=>g.name=="Stage Selection World");
                // The scene's own island 4 (StageFourIsland) gives way to each option in turn.
                foreach(var own in world.GetComponentsInChildren<StageIslandView>().Where(v=>v.stageNumber==4).ToArray())Object.DestroyImmediate(own.gameObject);
                var views=world.GetComponentsInChildren<StageIslandView>().OrderBy(v=>v.stageNumber).ToArray();
                // Four islands keep the 7.2 spacing and the up/down zigzag.
                var positions=new[]{new Vector3(-10.8f,.85f,0),new Vector3(-3.6f,.85f,.8f),new Vector3(3.6f,.85f,0),new Vector3(10.8f,.85f,.8f)};
                for(int i=0;i<3;i++)views[i].transform.localPosition=positions[i];
                var bridges=world.transform.Find("Connecting Circuit Walkways");var first=bridges.GetChild(0).gameObject;if(bridges.childCount<3)Object.Instantiate(first,bridges);
                for(int b=0;b<3;b++)
                {
                    Vector3 from=positions[b]+new Vector3(2.55f,0,-1.15f),to=positions[b+1]+new Vector3(-2.55f,0,-1.15f),delta=to-from;var t=bridges.GetChild(b);
                    t.localPosition=(from+to)*.5f;t.localRotation=Quaternion.Euler(0,-Mathf.Atan2(delta.z,delta.x)*Mathf.Rad2Deg,0);t.localScale=new Vector3(delta.magnitude+.18f,1,1);
                }
                // The moment stage 4 opens: islands 1-3 cleared (no lock barriers), island 4 open so its colours read.
                foreach(var v in views)v.RefreshState(StageState.Cleared);
                foreach(var t in world.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Stage lock barrier"||t.name=="Sealed perimeter"))t.gameObject.SetActive(false);
                var camera=Camera.main;Directory.CreateDirectory(Out);
                foreach(int option in options)
                {
                    StageSelectionModels.BuildStageFour(option);
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(StageSelectionModels.Root+"/Prefabs/"+StageSelectionModels.StageFourName(option)+".prefab");
                    var island=(GameObject)PrefabUtility.InstantiatePrefab(prefab,world.transform);island.transform.localPosition=positions[3];
                    var view=island.GetComponent<StageIslandView>();view.RefreshState(StageState.Available);
                    string name=naming(option);
                    camera.fieldOfView=40;camera.aspect=16f/9;StageSelectionScene.Frame(camera,world);
                    Overview(camera,views.Append(view).ToArray(),Path.Combine(Out,name+".png"));
                    var bounds=view.VisualBounds;camera.aspect=4f/3;camera.fieldOfView=35;var rotation=Quaternion.Euler(32,-18,0);
                    camera.transform.SetPositionAndRotation(bounds.center-rotation*Vector3.forward*StageCameraController.FrameDistance(camera,bounds,rotation),rotation);
                    StageSelectionScene.Capture(camera,Path.Combine(Out,name+" 가까이.png"),1200,900);
                    Object.DestroyImmediate(island);
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        // The map view with the real island cards (StageCardsUI) under each island; card 4 is a copy of card 3.
        static void Overview(Camera camera,StageIslandView[] islands,string path)
        {
            const int width=1920,height=1080;
            var target=new RenderTexture(width,height,24);var old=camera.targetTexture;camera.targetTexture=target;camera.aspect=16f/9;
            var canvasGo=new GameObject("Preview Canvas");
            try
            {
                var canvas=canvasGo.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                var scaler=canvasGo.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
                var ui=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/!_Project/UI/Modules/StageMap/StageCardsUI.prefab"),canvasGo.transform);
                var area=(RectTransform)ui.transform;area.anchorMin=Vector2.zero;area.anchorMax=Vector2.one;area.offsetMin=area.offsetMax=Vector2.zero;
                var cardsView=ui.GetComponent<StageCardsView>();var field=typeof(StageCardsView).GetField("cards",BindingFlags.NonPublic|BindingFlags.Instance);
                var cards=(StageCardsView.Card[])field.GetValue(cardsView);var last=cards[2];var copy=Object.Instantiate(last.root,last.root.parent);
                T Same<T>(Component c) where T:Component=>c?copy.Find(Relative(last.root,c.transform))?.GetComponent<T>():null;
                var card=new StageCardsView.Card{stage=4,root=copy,button=Same<Button>(last.button),accent=Same<Graphic>(last.accent),number=Same<TMP_Text>(last.number),title=Same<TMP_Text>(last.title),state=Same<TMP_Text>(last.state),goal=Same<TMP_Text>(last.goal)};
                card.number.text="STAGE 04";card.title.text=islands[3].stageTitle;field.SetValue(cardsView,cards.Append(card).ToArray());
                Canvas.ForceUpdateCanvases();
                var states=new[]{StageState.Cleared,StageState.Cleared,StageState.Cleared,StageState.Available};
                for(int i=0;i<4;i++)
                {
                    cardsView.Show(i+1,states[i],i);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(area,camera.WorldToScreenPoint(islands[i].transform.position+new Vector3(0,-.8f,-3.1f)),camera,out var at);
                    cardsView.Place(i+1,at+new Vector2(0,18),true);
                }
                Canvas.ForceUpdateCanvases();camera.Render();
                var image=new Texture2D(width,height,TextureFormat.RGB24,false);var previous=RenderTexture.active;RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();RenderTexture.active=previous;File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);
            }
            finally{camera.targetTexture=old;Object.DestroyImmediate(canvasGo);target.Release();Object.DestroyImmediate(target);}
        }
        static string Relative(Transform root,Transform t){string p="";for(;t&&t!=root;t=t.parent)p=p.Length==0?t.name:t.name+"/"+p;return p;}
    }
}
