using System.IO;
using CodingGame.StageMap;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CodingGame.Art.StageSelection.Editor
{
    // The Stage scene's path and its camera framing and capture, for StageFourIsland and StageFourPreview. (Its old builder of
    // the three-island layout, run through a request file, is gone: the scene and StageSelectionWorld.prefab are the source now.)
    public static class StageSelectionScene
    {
        public const string Path="Assets/!_Project/Scenes/Stage.unity";
        public static void Frame(Camera camera,GameObject world)
        {
            camera.orthographic=false;camera.fieldOfView=40;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=StageSelectionModels.Hex("4B8BBE");
            camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.rect=new Rect(0,0,1,1);
            var views=world.GetComponentsInChildren<StageIslandView>();var bounds=views[0].VisualBounds;foreach(var view in views)bounds.Encapsulate(view.VisualBounds);
            var rotation=Quaternion.Euler(42,0,0);camera.transform.SetPositionAndRotation(bounds.center-rotation*Vector3.forward*StageCameraController.FrameDistance(camera,bounds,rotation),rotation);
        }
        public static void Capture(Camera camera,string path,int width=1920,int height=1080)
        {
            var target=new RenderTexture(width,height,24);var image=new Texture2D(width,height,TextureFormat.RGB24,false);var previous=RenderTexture.active;var old=camera.targetTexture;float aspect=camera.aspect;
            try{camera.aspect=(float)width/height;camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=old;camera.aspect=aspect;RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
    }
}
