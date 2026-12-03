using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace CodingGame.Art.EnemyRobots
{
    public static class QueueTurnTestBuilder
    {
        const string Lab="Assets/!_Project/Scenes/EnemyRobotLab.unity";
        [MenuItem("Tools/Art/Enemies/Build Queue Corner Test")]
        public static void BuildFromMenu(){Debug.Log(Build());}
        public static string Build()
        {
            var previous=SceneManager.GetActiveScene();var lab=Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).FirstOrDefault(s=>s.path==Lab);
            if(!lab.IsValid())lab=EditorSceneManager.OpenScene(Lab,OpenSceneMode.Additive);bool wasDirty=lab.isDirty;
            var preview=Ensure(lab);string report=Validate(preview);Render(preview);
            EditorSceneManager.MarkSceneDirty(lab);if(!wasDirty)EditorSceneManager.SaveScene(lab);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            Directory.CreateDirectory("Logs/EnemyRobots");File.WriteAllText("Logs/EnemyRobots/QueueTurning.txt",report);return report;
        }
        public static QueueTurnPreview Ensure(Scene lab)
        {
            var existing=lab.GetRootGameObjects().FirstOrDefault(g=>g.name=="QueueTurnTest");
            if(existing)
            {
                var current=existing.GetComponent<QueueTurnPreview>();if(current&&current.follower){current.follower.GetComponent<Animator>().enabled=false;if(current.comparisonCamera)current.comparisonCamera.cullingMask&=~(1<<30);current.RebuildPath();current.Evaluate();return current;}
                throw new InvalidOperationException("QueueTurnTest exists without its preview component.");
            }
            var root=new GameObject("QueueTurnTest");SceneManager.MoveGameObjectToScene(root,lab);root.transform.position=new Vector3(-1.5f,0,-11);
            var train=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(QueueEnemyBuilder.PrefabPath),root.transform);train.name="Queue test train";train.transform.localPosition=Vector3.zero;train.transform.localRotation=Quaternion.identity;train.GetComponent<Animator>().enabled=false;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Test floor";floor.transform.SetParent(root.transform,false);floor.transform.localPosition=new Vector3(0,-.065f,0);floor.transform.localScale=new Vector3(13.5f,.12f,11.5f);floor.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(CasualEnemyRobotBuilder.Root+"/Materials/LabFloor.mat");Object.DestroyImmediate(floor.GetComponent<Collider>());
            var lineObject=new GameObject("Corner test route");lineObject.transform.SetParent(root.transform,false);var line=lineObject.AddComponent<LineRenderer>();line.widthMultiplier=.045f;line.numCapVertices=3;line.numCornerVertices=3;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
            string path=QueueEnemyBuilder.Root+"/Materials/QueueTurnPath.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));material.SetColor("_BaseColor",new Color(.18f,.61f,.69f));AssetDatabase.CreateAsset(material,path);}line.sharedMaterial=material;
            var cameraObject=new GameObject("Queue turn camera");cameraObject.transform.SetParent(root.transform,false);var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=5.3f;camera.nearClipPlane=.05f;camera.farClipPlane=80;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.66f,.73f,.82f);camera.transform.localPosition=new Vector3(0,12,13);camera.transform.LookAt(root.transform.position+Vector3.up*.4f);camera.enabled=false;
            var preview=root.AddComponent<QueueTurnPreview>();preview.follower=train.GetComponent<QueueTrainPathFollower>();preview.moveClip=AssetDatabase.LoadAssetAtPath<AnimationClip>(QueueEnemyBuilder.Root+"/Clips/EnemyQueue_Move.anim");preview.routeLine=line;preview.testCamera=camera;preview.comparisonCamera=lab.GetRootGameObjects().Where(g=>g.name=="Main Camera").Select(g=>g.GetComponent<Camera>()).FirstOrDefault(c=>c);preview.running=false;preview.distance=3;preview.RebuildPath();preview.Evaluate();
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;camera.cullingMask=1<<30;if(preview.comparisonCamera)preview.comparisonCamera.cullingMask&=~(1<<30);
            AssetDatabase.SaveAssetIfDirty(material);return preview;
        }
        static bool Overlap(Transform a,Transform b)
        {
            var delta=b.position-a.position;foreach(var axis in new[]{a.right,a.forward,b.right,b.forward})
            {
                float pa=Mathf.Abs(Vector3.Dot(a.right,axis))*.44f+Mathf.Abs(Vector3.Dot(a.forward,axis))*.43f;
                float pb=Mathf.Abs(Vector3.Dot(b.right,axis))*.44f+Mathf.Abs(Vector3.Dot(b.forward,axis))*.43f;
                if(Mathf.Abs(Vector3.Dot(delta,axis))>=pa+pb)return false;
            }
            return true;
        }
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        public static string Validate(QueueTurnPreview preview)
        {
            float savedDistance=preview.distance;bool savedRunning=preview.running;var follower=preview.follower;preview.running=false;preview.RebuildPath();
            float minGap=10,maxHeading=0,maxStep=0;Quaternion[] previous=null;int samples=0;
            try
            {
                for(float d=0;d<follower.Length;d+=.07f)
                {
                    preview.distance=d;preview.Evaluate();samples++;var rotations=follower.modules.Select(m=>m.rotation).ToArray();
                    for(int i=0;i<follower.modules.Length;i++)
                    {
                        var module=follower.modules[i];Check(Vector3.Distance(module.position,follower.Sample(d-i*follower.spacing))<.0001f,"A queue module left its path.");
                        if(previous!=null)maxStep=Mathf.Max(maxStep,Quaternion.Angle(previous[i],module.rotation));
                        if(i==0)continue;var front=follower.modules[i-1];float gap=Vector3.Distance(front.position,module.position);minGap=Mathf.Min(minGap,gap);maxHeading=Mathf.Max(maxHeading,Quaternion.Angle(front.rotation,module.rotation));
                        Check(!Overlap(front,module),"Adjacent cargo bodies overlap at a corner.");Check(gap>1.04f&&gap<1.102f,"Queue spacing changed unexpectedly at a corner.");
                        var hitch=front.Find("Suspension/RearHitch");var target=module.Find("Suspension").TransformPoint(new Vector3(0,.245f,follower.frontHitchOffset));Check(Vector3.Dot(-hitch.forward,(target-hitch.position).normalized)>.999f,"A coupling failed to articulate toward the next car.");
                    }
                    previous=rotations;
                }
                Check(maxHeading>12&&maxHeading<23,"Test did not demonstrate independent corner rotation.");Check(maxStep<2,"A queue module snapped while turning.");
                preview.distance=0;preview.Evaluate();var poses=follower.modules.Select(m=>(m.position,m.rotation)).ToArray();preview.distance=follower.Length;preview.Evaluate();for(int i=0;i<poses.Length;i++)Check(Vector3.Distance(poses[i].position,follower.modules[i].position)<.0001f&&Quaternion.Angle(poses[i].rotation,follower.modules[i].rotation)<.025f,"Loop seam is discontinuous.");
                return "PASS: "+samples+" samples around four rounded 90-degree corners; path radius="+preview.cornerRadius.ToString("F2")+".\nEach car follows the same path in order. Minimum center spacing="+minGap.ToString("F4")+", maximum adjacent heading difference="+maxHeading.ToString("F2")+" degrees; maximum per-step turn="+maxStep.ToString("F2")+" degrees.\nPASS: continuous loop, no adjacent body overlap, articulated couplings. This is a lab preview; combat route integration is separate.";
            }
            finally{preview.distance=savedDistance;preview.running=savedRunning;preview.Evaluate();}
        }
        static void Render(QueueTurnPreview source)
        {
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            try
            {
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.67f,.73f,.83f);RenderSettings.fog=false;
                var copy=Object.Instantiate(source.gameObject);copy.name="Corner capture";var preview=copy.GetComponent<QueueTurnPreview>();preview.running=false;preview.comparisonCamera=null;preview.enabled=false;preview.distance=3;preview.RebuildPath();preview.Evaluate();
                foreach(var t in copy.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                var light=new GameObject("Capture key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.transform.rotation=Quaternion.Euler(40,-25,0);light.color=new Color(1,.96f,.88f);light.shadows=LightShadows.Soft;light.cullingMask=1<<31;
                var camera=preview.testCamera;camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.cullingMask=1<<31;
                var center=preview.follower.modules.Aggregate(Vector3.zero,(sum,m)=>sum+m.position)/preview.follower.modules.Length;camera.transform.position=center+new Vector3(-5,7,7);camera.transform.LookAt(center+Vector3.up*.4f);camera.orthographicSize=2.7f;
                var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var active=RenderTexture.active;var texture=new Texture2D(1600,900,TextureFormat.RGB24,false);
                try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1600,900),0,0);texture.Apply();File.WriteAllBytes(QueueEnemyBuilder.Root+"/Previews~/QueueTurning.png",texture.EncodeToPNG());}
                finally{camera.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(texture);}
            }
            finally{if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
        }
    }
}
