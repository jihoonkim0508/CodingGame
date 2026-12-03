using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CodingGame.Art.EnemyRobots
{
    public static class QueueEnemyBuilder
    {
        public const string Root="Assets/!_Project/Resources/Models/QueueEnemy";
        public const string PrefabPath=Root+"/Prefabs/EnemyQueue.prefab";
        const string Lab="Assets/!_Project/Scenes/EnemyRobotLab.unity";
        const float Duration=1.20f;
        const int Frames=60,Size=1024,Tile=256,Count=4;
        const float BodyWidth=.88f,BodyDepth=.86f,LowerCenter=.365f,LowerHeight=.30f,UpperHeight=.38f;
        const float ColorSplit=LowerCenter+LowerHeight*.5f,RoofHeight=ColorSplit+UpperHeight;
        const float Front=BodyDepth*.5f,Rear=-Front,AxleZ=Front-.115f,ModuleSpacing=BodyDepth+.24f;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static readonly List<Mesh> temporary=new List<Mesh>();
        static Mesh hull,lid,block,wheel;
        static Material material;
        sealed class Piece { public Transform bone;public Mesh mesh;public Matrix4x4 matrix;public int tile; }
        sealed class Pod
        {
            public Transform module,chassis,rearHitch;public Transform[] wheels=new Transform[4];
            public SkinnedMeshRenderer skin;public GameObject face;
            public List<Piece> parts=new List<Piece>();
        }
        sealed class Train { public GameObject root;public List<Pod> pods=new List<Pod>(); }

        [MenuItem("Tools/Art/Enemies/Build Queue Cargo Train")]
        public static void BuildFromMenu(){Debug.Log(Build());}
        public static string Build()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode,"Stop Play Mode first.");
            foreach(var folder in new[]{Root,Root+"/Meshes",Root+"/Textures",Root+"/Materials",Root+"/Clips",Root+"/Controllers",Root+"/Prefabs"})EnemyArtAssetUtility.EnsureFolder(folder);
            Directory.CreateDirectory(Root+"/Previews~");Directory.CreateDirectory(Root+"/Source~");
            CreateTextures();CreateMaterial();
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            try
            {
                hull=Loft("Cream chassis",new[]{new Vector4(-.5f,.82f,.83f,0),new Vector4(-.32f,1,1,0),new Vector4(.28f,1,1,0),new Vector4(.5f,1,1,0)},capTop:false);
                lid=Loft("Extended chassis upper body",new[]{new Vector4(-.5f,1,1,0),new Vector4(-.38f,1,1,0),new Vector4(.34f,1,1,0),new Vector4(.46f,.95f,.95f,0),new Vector4(.5f,.84f,.83f,0)},capBottom:false);
                block=Loft("Small beveled fitting",new[]{new Vector4(-.5f,.82f,.82f,0),new Vector4(-.30f,1,1,0),new Vector4(.30f,1,1,0),new Vector4(.5f,.82f,.82f,0)});
                wheel=WheelMesh();
                var train=CreateTrain();
                try
                {
                    var move=MakeClip(train,false);var idle=MakeClip(train,true);var controller=CreateController(move,idle);
                    var animator=train.root.AddComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    var visual=train.root.AddComponent<QueueEnemyVisual>();visual.modules=train.pods.Select(p=>p.module.gameObject).ToArray();visual.faces=train.pods.Select(p=>p.face).ToArray();visual.ResetQueue();
                    var follower=train.root.AddComponent<QueueTrainPathFollower>();follower.modules=train.pods.Select(p=>p.module).ToArray();follower.spacing=ModuleSpacing;follower.wheelBase=AxleZ*2;follower.frontHitchOffset=Front+.09f;
                    string report=Validate(train,move,visual);move.SampleAnimation(train.root,0);
                    PrefabUtility.SaveAsPrefabAsset(train.root,PrefabPath);ExportSources(train);SaveOwnAssets();
                    RenderSolo(scene,train.root,move);
                    Directory.CreateDirectory("Logs/EnemyRobots");File.WriteAllText("Logs/EnemyRobots/QueueValidation.txt",report);
                    Object.DestroyImmediate(train.root);
                    if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene,true);
                    var placement=PlaceInLab(previous);RenderLab(placement);
                    return report+"\nSAVED: "+PrefabPath+"; move/idle clips, four removable pods, textures and sources.\nPLACED: "+Lab;
                }
                finally{if(train.root)Object.DestroyImmediate(train.root);}
            }
            finally
            {
                foreach(var mesh in temporary)if(mesh&&!EditorUtility.IsPersistent(mesh))Object.DestroyImmediate(mesh);temporary.Clear();
                if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
                if(scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);
            }
        }
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        static Color C(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var color);return color;}
        static Mesh Track(Mesh mesh){temporary.Add(mesh);return mesh;}
        static Transform Child(string name,Transform parent,Vector3 p)
        {var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=p;return go.transform;}
        static void Add(List<Piece> pieces,Transform bone,Mesh mesh,Vector3 p,Vector3 scale,int tile,Vector3 rotation=default)
        {pieces.Add(new Piece{bone=bone,mesh=mesh,matrix=Matrix4x4.TRS(p,Quaternion.Euler(rotation),scale),tile=tile});}
        static Rect AtlasRect(int tile)=>new Rect(((tile%4)*Tile+32f)/Size,((tile/4)*Tile+32f)/Size,(Tile-64f)/Size,(Tile-64f)/Size);
        static float ModuleZ(int index)=>((Count-1)*.5f-index)*ModuleSpacing;

        static Train CreateTrain()
        {
            var train=new Train{root=new GameObject("EnemyQueue")};var rig=Child("QueueRig",train.root.transform,Vector3.zero);
            for(int i=0;i<Count;i++)
            {
                var pod=new Pod();train.pods.Add(pod);pod.module=Child("Module_"+(i+1).ToString("00"),rig,new Vector3(0,0,ModuleZ(i)));pod.chassis=Child("Suspension",pod.module,Vector3.zero);
                Add(pod.parts,pod.chassis,hull,new Vector3(0,LowerCenter,0),new Vector3(BodyWidth,LowerHeight,BodyDepth),0);
                Add(pod.parts,pod.chassis,block,new Vector3(0,.236f,0),new Vector3(.76f,.075f,BodyDepth-.10f),4);
                Add(pod.parts,pod.chassis,lid,new Vector3(0,ColorSplit+UpperHeight*.5f,0),new Vector3(BodyWidth,UpperHeight,BodyDepth),i==0?0:2);
                if(i==0)TractorDetails(pod);else CargoDetails(pod);
                foreach(float side in new[]{-1f,1f})
                {
                    Add(pod.parts,pod.chassis,block,new Vector3(side*.440f,.365f,0),new Vector3(.035f,.17f,BodyDepth-.29f),1);
                    Add(pod.parts,pod.chassis,block,new Vector3(side*.463f,.404f,0),new Vector3(.024f,.063f,BodyDepth-.46f),4);
                    Add(pod.parts,pod.chassis,block,new Vector3(side*.479f,.408f,.053f),new Vector3(.010f,.017f,.045f),8);
                    Add(pod.parts,pod.chassis,block,new Vector3(side*.479f,.408f,-.043f),new Vector3(.010f,.017f,.065f),6);
                    // A continuous fender/rail ties the two axles to the vehicle's chassis.
                    Add(pod.parts,pod.chassis,block,new Vector3(side*.462f,.345f,0),new Vector3(.105f,.055f,BodyDepth+.03f),i==0?12:4);
                }
                foreach(float z in new[]{-AxleZ,AxleZ})Add(pod.parts,pod.chassis,block,new Vector3(0,.174f,z),new Vector3(.93f,.075f,.075f),4);
                if(i>0)Add(pod.parts,pod.chassis,block,new Vector3(0,.322f,Front+.024f),new Vector3(.69f,.085f,.075f),6);
                Add(pod.parts,pod.chassis,block,new Vector3(0,.40f,Rear-.009f),new Vector3(.42f,.12f,.023f),1);
                Add(pod.parts,pod.chassis,block,new Vector3(-.11f,.41f,Rear-.026f),new Vector3(.065f,.025f,.012f),8);
                Add(pod.parts,pod.chassis,block,new Vector3(.11f,.41f,Rear-.026f),new Vector3(.065f,.025f,.012f),9);
                if(i<Count-1)
                {
                    pod.rearHitch=Child("RearHitch",pod.chassis,new Vector3(0,.245f,Rear-.065f));
                    Add(pod.parts,pod.rearHitch,block,new Vector3(0,0,-.065f),new Vector3(.135f,.085f,.29f),4);
                    Add(pod.parts,pod.chassis,block,new Vector3(0,.245f,Rear-.065f),new Vector3(.24f,.12f,.065f),6);
                    Add(pod.parts,pod.rearHitch,wheel,new Vector3(0,.056f,-.105f),new Vector3(.035f,.16f,.16f),12,new Vector3(0,0,90));
                }
                else
                {
                    Add(pod.parts,pod.chassis,block,new Vector3(0,.29f,Rear-.070f),new Vector3(.72f,.10f,.095f),4);
                    foreach(float x in new[]{-.26f,.26f})Add(pod.parts,pod.chassis,block,new Vector3(x,.31f,Rear-.125f),new Vector3(.09f,.045f,.025f),12);
                }
                if(i>0)
                {
                    Add(pod.parts,pod.chassis,block,new Vector3(0,.245f,Front+.09f),new Vector3(.25f,.12f,.16f),10);
                    Add(pod.parts,pod.chassis,block,new Vector3(0,.31f,Front+.10f),new Vector3(.15f,.025f,.09f),6);
                }
                int index=0;
                foreach(float z in new[]{AxleZ,-AxleZ})foreach(float side in new[]{-1f,1f})
                {
                    var axle=Child("Wheel_"+(z>0?"F":"R")+(side<0?"L":"R"),pod.module,new Vector3(side*.46f,.16f,z));pod.wheels[index++]=axle;
                    Add(pod.parts,axle,wheel,Vector3.zero,new Vector3(.105f,.32f,.32f),5);
                    Add(pod.parts,axle,wheel,new Vector3(side*.061f,0,0),new Vector3(.022f,.205f,.205f),6);
                    Add(pod.parts,axle,wheel,new Vector3(side*.078f,0,0),new Vector3(.022f,.070f,.070f),2);
                    foreach(float angle in new[]{0f,90f})Add(pod.parts,axle,block,new Vector3(side*.076f,0,0),new Vector3(.014f,.14f,.025f),0,new Vector3(angle,0,0));
                }
                var bones=new[]{pod.chassis}.Concat(pod.wheels).Concat(pod.rearHitch?new[]{pod.rearHitch}:Array.Empty<Transform>()).ToArray();
                var body=Child("Body",pod.module,Vector3.zero).gameObject;pod.skin=body.AddComponent<SkinnedMeshRenderer>();
                var mesh=Bake(pod.parts,pod.module,bones,"QueueModule"+(i+1).ToString("00"));pod.skin.sharedMesh=mesh;pod.skin.sharedMaterial=material;pod.skin.bones=bones;pod.skin.rootBone=pod.module;pod.skin.quality=SkinQuality.Bone1;pod.skin.updateWhenOffscreen=true;pod.skin.localBounds=new Bounds(new Vector3(0,.55f,.04f),new Vector3(1.45f,1.35f,1.65f));
                // Every module has a face, but only the head of the queue displays it.
                pod.face=Child("FrontFace",pod.chassis,Vector3.zero).gameObject;var face=new List<Piece>();
                Add(face,pod.chassis,block,new Vector3(0,ColorSplit+.155f,Front+.002f),new Vector3(.57f,.175f,.040f),3);
                foreach(float side in new[]{-1f,1f})Add(face,pod.chassis,block,new Vector3(side*.13f,ColorSplit+.162f,Front+.031f),new Vector3(.09f,.066f,.015f),7);
                pod.face.AddComponent<MeshFilter>().sharedMesh=Bake(face,pod.chassis,null,"QueueFace"+(i+1).ToString("00"));pod.face.AddComponent<MeshRenderer>().sharedMaterial=material;pod.face.SetActive(i==0);
            }
            return train;
        }
        static void TractorDetails(Pod pod)
        {
            var p=pod.parts;var b=pod.chassis;
            // Driver cab: side glazing and an overhanging roof establish a distinct locomotive.
            Add(p,b,block,new Vector3(0,RoofHeight+.022f,0),new Vector3(.88f,.065f,BodyDepth-.09f),12);
            Add(p,b,block,new Vector3(0,RoofHeight+.072f,-.10f),new Vector3(.30f,.045f,.13f),4);
            Add(p,b,block,new Vector3(0,RoofHeight+.106f,-.10f),new Vector3(.24f,.043f,.085f),8);
            foreach(float side in new[]{-1f,1f})
            {
                Add(p,b,block,new Vector3(side*.448f,.739f,.012f),new Vector3(.025f,.186f,BodyDepth-.39f),3);
                Add(p,b,block,new Vector3(side*.464f,.735f,Rear+.269f),new Vector3(.015f,.18f,.024f),0);
                Add(p,b,block,new Vector3(side*.451f,.620f,.012f),new Vector3(.030f,.034f,BodyDepth-.34f),12);
                for(int vent=0;vent<3;vent++)Add(p,b,block,new Vector3(side*.442f,.575f,Rear+.17f+vent*.042f),new Vector3(.026f,.050f,.015f),4);
            }
        }
        static void CargoDetails(Pod pod)
        {
            var p=pod.parts;var b=pod.chassis;
            // A sealed lid with a real raised carry handle replaces the anonymous roof patch.
            Add(p,b,block,new Vector3(0,RoofHeight+.008f,0),new Vector3(.73f,.025f,BodyDepth-.18f),4);
            Add(p,b,block,new Vector3(0,RoofHeight+.030f,0),new Vector3(.67f,.030f,BodyDepth-.24f),2);
            foreach(float x in new[]{-.115f,.115f})Add(p,b,block,new Vector3(x,RoofHeight+.082f,0),new Vector3(.045f,.105f,.065f),6);
            Add(p,b,block,new Vector3(0,RoofHeight+.139f,0),new Vector3(.29f,.043f,.066f),4);
            foreach(float x in new[]{-.23f,.23f})Add(p,b,block,new Vector3(x,RoofHeight+.046f,Rear+.115f),new Vector3(.095f,.055f,.075f),6);
            // Structural corner guards and ribs describe a reusable cargo container.
            foreach(float side in new[]{-1f,1f})
            {
                foreach(float z in new[]{-AxleZ,AxleZ})Add(p,b,block,new Vector3(side*.427f,.704f,z),new Vector3(.049f,.267f,.067f),11);
                for(int rib=0;rib<3;rib++)Add(p,b,block,new Vector3(side*.445f,.685f,(rib-1)*BodyDepth*.159f),new Vector3(.019f,.175f,.020f),12);
                Add(p,b,block,new Vector3(side*.462f,.791f,0),new Vector3(.030f,.041f,.21f),4);
            }
            // Front latches sit outside the face area so a following module can become the head.
            foreach(float x in new[]{-.245f,.245f})
            {
                Add(p,b,block,new Vector3(x,.833f,Front+.002f),new Vector3(.071f,.095f,.039f),6);
                Add(p,b,block,new Vector3(x,.815f,Front+.028f),new Vector3(.040f,.044f,.020f),4);
            }
            Add(p,b,block,new Vector3(0,.551f,Front+.012f),new Vector3(.14f,.039f,.025f),4);
        }

        static Mesh Bake(List<Piece> pieces,Transform frame,Transform[] bones,string name)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();var weights=new List<BoneWeight>();
            foreach(var piece in pieces)
            {
                var matrix=frame.worldToLocalMatrix*piece.bone.localToWorldMatrix*piece.matrix;var normalMatrix=matrix.inverse.transpose;var rect=AtlasRect(piece.tile);int start=vertices.Count;var source=piece.mesh.vertices;var ns=piece.mesh.normals;var sourceUv=piece.mesh.uv;
                for(int i=0;i<source.Length;i++)
                {
                    vertices.Add(matrix.MultiplyPoint3x4(source[i]));normals.Add(normalMatrix.MultiplyVector(ns[i]).normalized);uv.Add(new Vector2(rect.x+sourceUv[i].x*rect.width,rect.y+sourceUv[i].y*rect.height));
                    if(bones!=null)weights.Add(new BoneWeight{boneIndex0=Array.IndexOf(bones,piece.bone),weight0=1});
                }
                triangles.AddRange(piece.mesh.triangles.Select(v=>v+start));
            }
            string path=Root+"/Meshes/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);bool exists=mesh;
            if(!mesh)mesh=new Mesh{name=name};else mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            if(bones!=null){mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*frame.localToWorldMatrix).ToArray();mesh.boneWeights=weights.ToArray();}
            mesh.RecalculateBounds();mesh.UploadMeshData(false);if(exists)EditorUtility.SetDirty(mesh);else AssetDatabase.CreateAsset(mesh,path);return mesh;
        }

        static Mesh Loft(string name,Vector4[] rings,float cornerRoundness=.55f,bool capBottom=true,bool capTop=true)
        {
            const int sides=20;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            Vector3 Point(Vector4 ring,int i)
            {
                int corner=i/5;float angle=(corner*90+(i%5)*22.5f)*Mathf.Deg2Rad,w=ring.y*.5f,d=ring.z*.5f,r=Mathf.Min(w,d)*cornerRoundness;
                return new Vector3((corner==0||corner==3?1:-1)*(w-r)+Mathf.Cos(angle)*r,ring.x,(corner<2?1:-1)*(d-r)+Mathf.Sin(angle)*r+ring.w);
            }
            for(int r=0;r<rings.Length-1;r++)for(int i=0;i<sides;i++)
            {
                var a=Point(rings[r],i);var b=Point(rings[r],(i+1)%sides);var c=Point(rings[r+1],(i+1)%sides);var d=Point(rings[r+1],i);int start=vertices.Count;
                var n=Vector3.Cross(b-a,c-a).normalized;var middle=(a+b+c+d)*.25f;bool flip=Vector3.Dot(n,new Vector3(middle.x,0,middle.z-(rings[r].w+rings[r+1].w)*.5f))<0;if(flip)n=-n;
                vertices.AddRange(new[]{a,b,c,d});normals.AddRange(new[]{n,n,n,n});uv.AddRange(new[]{new Vector2(i/(float)sides,rings[r].x+.5f),new Vector2((i+1)/(float)sides,rings[r].x+.5f),new Vector2((i+1)/(float)sides,rings[r+1].x+.5f),new Vector2(i/(float)sides,rings[r+1].x+.5f)});
                triangles.AddRange(flip?new[]{start,start+2,start+1,start,start+3,start+2}:new[]{start,start+1,start+2,start,start+2,start+3});
            }
            foreach(int side in new[]{-1,1})
            {
                if((side<0&&!capBottom)||(side>0&&!capTop))continue;
                var ring=rings[side<0?0:rings.Length-1];var center=new Vector3(0,ring.x,ring.w);
                for(int i=0;i<sides;i++)
                {
                    var a=Point(ring,i);var b=Point(ring,(i+1)%sides);int start=vertices.Count;vertices.AddRange(new[]{center,a,b});normals.AddRange(new[]{Vector3.up*side,Vector3.up*side,Vector3.up*side});uv.AddRange(new[]{Vector2.one*.5f,new Vector2(a.x+.5f,a.z+.5f),new Vector2(b.x+.5f,b.z+.5f)});
                    bool flip=Vector3.Dot(Vector3.Cross(a-center,b-center),Vector3.up*side)<0;triangles.AddRange(flip?new[]{start,start+2,start+1}:new[]{start,start+1,start+2});
                }
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return Track(mesh);
        }
        static Mesh WheelMesh()
        {
            const int sides=24;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<=sides;i++)
            {
                float a=i*Mathf.PI*2/sides;var n=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a));
                for(int side=0;side<2;side++){vertices.Add(n*.5f+Vector3.right*(side-.5f));normals.Add(n);uv.Add(new Vector2((float)i/sides,side));}
                if(i<sides){int v=i*2;triangles.AddRange(new[]{v,v+2,v+3,v,v+3,v+1});}
            }
            foreach(int side in new[]{-1,1})
            {
                int center=vertices.Count;vertices.Add(Vector3.right*.5f*side);normals.Add(Vector3.right*side);uv.Add(Vector2.one*.5f);
                for(int i=0;i<=sides;i++)
                {
                    float a=i*Mathf.PI*2/sides;var p=new Vector3(side*.5f,Mathf.Cos(a)*.5f,Mathf.Sin(a)*.5f);vertices.Add(p);normals.Add(Vector3.right*side);uv.Add(new Vector2(p.y+.5f,p.z+.5f));
                    if(i<sides)triangles.AddRange(side>0?new[]{center,center+i+1,center+i+2}:new[]{center,center+i+2,center+i+1});
                }
            }
            var mesh=new Mesh{name="Cargo wheel and hub"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return Track(mesh);
        }

        static void CreateTextures()
        {
            var colors=new[]{C("F0EADD"),C("D7D8D0"),C("EFA344"),C("152333"),C("3C495A"),C("27313E"),C("A6B6C3"),C("FFF06A"),C("67D5CE"),C("BB873F"),C("4C5969"),C("FAF5E9"),C("D77C29"),C("C9D4DC"),C("B5C4CE"),C("8399AC")};
            foreach(bool emission in new[]{false,true})
            {
                var texture=new Texture2D(Size,Size,TextureFormat.RGBA32,false,emission);var pixels=new Color32[Size*Size];
                for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
                {
                    int tile=(y/Tile)*4+x/Tile;float v=(y%Tile)/(Tile-1f);Color c=emission?Color.black:colors[tile]*(.95f+.08f*v);
                    if(emission&&tile==7)c=new Color(.90f,.65f,.025f);
                    if(!emission&&tile==5)c*=Mathf.Repeat(x/(float)Tile*12,1)<.13f?.84f:1;
                    c.a=1;pixels[y*Size+x]=c;
                }
                texture.SetPixels32(pixels);texture.Apply();string path=Root+"/Textures/Queue"+(emission?"Emission":"Albedo")+".png";
                File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.sRGBTexture=!emission;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=1024;importer.SaveAndReimport();
            }
        }
        static void CreateMaterial()
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(CasualEnemyRobotBuilder.ShaderPath);Check(shader&&!ShaderUtil.ShaderHasError(shader),"Enemy surface shader unavailable.");
            string path=Root+"/Materials/QueueCargo.mat";material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}material.shader=shader;
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/QueueAlbedo.png"));material.SetTexture("_EmissionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/QueueEmission.png"));
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_EmissionStrength",.65f);material.SetFloat("_TextureSaturation",1);material.SetFloat("_CelStrength",.52f);material.SetFloat("_LightSoftness",.78f);material.SetFloat("_ShadowStrength",.45f);material.SetFloat("_Smoothness",.28f);material.SetFloat("_SpecularStrength",.08f);material.SetFloat("_RimStrength",.025f);material.SetFloat("_AccentGlow",0);material.SetFloat("_OutlineWidth",.80f);material.SetColor("_OutlineColor",C("253044"));EditorUtility.SetDirty(material);
        }

        static AnimationCurve Curve(float[] values,float duration)
        {
            var keys=new Keyframe[values.Length];float dt=duration/Frames;
            for(int i=0;i<values.Length;i++){int previous=i==0?values.Length-2:i-1,next=i==values.Length-1?1:i+1;float slope=(values[next]-values[previous])/(2*dt);keys[i]=new Keyframe(i*dt,values[i],slope,slope);}
            return new AnimationCurve(keys){preWrapMode=WrapMode.Loop,postWrapMode=WrapMode.Loop};
        }
        static AnimationClip MakeClip(Train train,bool idle)
        {
            float duration=idle?2.4f:Duration;var clip=new AnimationClip{name="EnemyQueue_"+(idle?"Idle":"Move"),frameRate=60,legacy=false,wrapMode=WrapMode.Loop};
            void Rotation(Transform bone,Func<float,Quaternion> sample)
            {
                string path=AnimationUtility.CalculateTransformPath(bone,train.root.transform);var rotations=Enumerable.Range(0,Frames+1).Select(i=>sample(i/(float)Frames)).ToArray();
                foreach(var c in new[]{"x","y","z","w"}){int index=c=="x"?0:c=="y"?1:c=="z"?2:3;clip.SetCurve(path,typeof(Transform),"m_LocalRotation."+c,Curve(rotations.Select(q=>q[index]).ToArray(),duration));}
            }
            for(int i=0;i<train.pods.Count;i++)
            {
                var pod=train.pods[i];float delay=i*.12f;
                float Wave(float phase)=>Mathf.Sin((phase-delay)*Mathf.PI*2);
                string modulePath=AnimationUtility.CalculateTransformPath(pod.module,train.root.transform),chassisPath=AnimationUtility.CalculateTransformPath(pod.chassis,train.root.transform);
                clip.SetCurve(modulePath,typeof(Transform),"m_LocalPosition.x",Curve(Enumerable.Range(0,Frames+1).Select(f=>idle?0:Wave(f/(float)Frames)*.017f).ToArray(),duration));
                // Animate the whole position group: Unity otherwise fills omitted axes with zero.
                clip.SetCurve(modulePath,typeof(Transform),"m_LocalPosition.y",Curve(Enumerable.Repeat(0f,Frames+1).ToArray(),duration));
                clip.SetCurve(modulePath,typeof(Transform),"m_LocalPosition.z",Curve(Enumerable.Repeat(ModuleZ(i),Frames+1).ToArray(),duration));
                Rotation(pod.module,p=>Quaternion.Euler(0,idle?0:Wave(p)*1.7f,0));
                clip.SetCurve(chassisPath,typeof(Transform),"m_LocalPosition.y",Curve(Enumerable.Range(0,Frames+1).Select(f=>(1+Wave(f/(float)Frames))*(idle?.0015f:.006f)).ToArray(),duration));
                clip.SetCurve(chassisPath,typeof(Transform),"m_LocalPosition.x",Curve(Enumerable.Repeat(0f,Frames+1).ToArray(),duration));
                clip.SetCurve(chassisPath,typeof(Transform),"m_LocalPosition.z",Curve(Enumerable.Repeat(0f,Frames+1).ToArray(),duration));
                Rotation(pod.chassis,p=>Quaternion.Euler(0,0,Wave(p)*(idle?.10f:.55f)));
                foreach(var axle in pod.wheels)Rotation(axle,p=>idle?Quaternion.identity:Quaternion.Euler(p*720,0,0));
            }
            clip.EnsureQuaternionContinuity();var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;settings.loopBlend=true;settings.keepOriginalPositionXZ=true;settings.keepOriginalPositionY=true;settings.keepOriginalOrientation=true;AnimationUtility.SetAnimationClipSettings(clip,settings);
            string assetPath=Root+"/Clips/"+clip.name+".anim";var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if(existing){EditorUtility.CopySerialized(clip,existing);Object.DestroyImmediate(clip);EditorUtility.SetDirty(existing);return existing;}AssetDatabase.CreateAsset(clip,assetPath);return clip;
        }
        static AnimatorController CreateController(AnimationClip move,AnimationClip idle)
        {
            string path=Root+"/Controllers/EnemyQueue.controller";var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine=controller.layers[0].stateMachine;foreach(var state in machine.states)machine.RemoveState(state.state);
            controller.parameters=new[]{new AnimatorControllerParameter{name="Walking",type=AnimatorControllerParameterType.Bool,defaultBool=true},new AnimatorControllerParameter{name="WalkSpeed",type=AnimatorControllerParameterType.Float,defaultFloat=1}};
            var moving=machine.AddState("Move");moving.motion=move;moving.writeDefaultValues=false;moving.speedParameter="WalkSpeed";moving.speedParameterActive=true;
            var standing=machine.AddState("Idle");standing.motion=idle;standing.writeDefaultValues=false;machine.defaultState=moving;
            var stop=moving.AddTransition(standing);stop.hasExitTime=false;stop.duration=.12f;stop.AddCondition(AnimatorConditionMode.IfNot,0,"Walking");
            var start=standing.AddTransition(moving);start.hasExitTime=false;start.duration=.12f;start.AddCondition(AnimatorConditionMode.If,0,"Walking");EditorUtility.SetDirty(controller);return controller;
        }
        static string Validate(Train train,AnimationClip move,QueueEnemyVisual visual)
        {
            Check(train.pods.Count==4,"Expected four queue modules.");var rootPosition=train.root.transform.position;var rootRotation=train.root.transform.rotation;
            var transforms=train.root.GetComponentsInChildren<Transform>(true);move.SampleAnimation(train.root,0);var first=transforms.Select(t=>(t.localPosition,t.localRotation)).ToArray();move.SampleAnimation(train.root,move.length);
            for(int i=0;i<transforms.Length;i++)Check(Vector3.Distance(first[i].localPosition,transforms[i].localPosition)<.0001f&&Quaternion.Angle(first[i].localRotation,transforms[i].localRotation)<.025f,"Queue move loop seam: "+transforms[i].name);
            var baked=new Mesh();float minGround=10,maxMotion=0;var bounds=new Bounds();bool hasBounds=false;
            try
            {
                Vector3[][] previous=null;
                for(int f=0;f<32;f++)
                {
                    move.SampleAnimation(train.root,f/32f*move.length);var current=new Vector3[train.pods.Count][];
                    for(int i=0;i<train.pods.Count;i++)
                    {
                        var pod=train.pods[i];Check(pod.skin.bones.All(b=>b)&&pod.skin.sharedMesh.boneWeights.All(w=>Mathf.Abs(w.weight0-1)<.0001f),"Invalid queue rig weights.");pod.skin.BakeMesh(baked);current[i]=baked.vertices.Select(pod.skin.transform.TransformPoint).ToArray();
                        Check(Mathf.Abs(pod.module.localPosition.z-ModuleZ(i))<.0001f,"Queue module spacing collapsed during animation.");
                        foreach(var v in current[i]){minGround=Mathf.Min(minGround,v.y);if(!hasBounds){bounds=new Bounds(v,Vector3.zero);hasBounds=true;}else bounds.Encapsulate(v);}
                        if(previous!=null)for(int v=0;v<current[i].Length;v++)maxMotion=Mathf.Max(maxMotion,Vector3.Distance(current[i][v],previous[i][v]));
                    }
                    previous=current;Check(train.root.transform.position==rootPosition&&Quaternion.Angle(train.root.transform.rotation,rootRotation)<.001f,"Queue root drifted.");
                }
            }
            finally{Object.DestroyImmediate(baked);}
            Check(minGround>=-.002f,"Queue wheels penetrate the floor.");Check(maxMotion>.015f,"Queue wheel animation is static.");Check(bounds.size.z>(Count-1)*ModuleSpacing+BodyDepth&&bounds.size.z<(Count-1)*ModuleSpacing+BodyDepth+.65f,"Queue modules do not form the expected full-length train.");
            for(int i=0;i<4;i++)
            {
                Check(visual.Remaining==4-i&&train.pods[i].face.activeSelf,"Incorrect front module/face before dequeue.");Check(visual.RemoveFront()&&!train.pods[i].module.gameObject.activeSelf,"FIFO failed to remove the head.");
                Check(train.pods.Count(p=>p.face.activeInHierarchy)==(i==3?0:1),"Queue must expose one active face.");
            }
            Check(visual.Remaining==0&&!visual.RemoveFront(),"Empty FIFO should not dequeue.");visual.ResetQueue();Check(visual.Remaining==4&&train.pods.All(p=>p.module.gameObject.activeSelf),"Queue reset failed.");
            var animator=train.root.GetComponent<Animator>();animator.Rebind();animator.Update(0);animator.Play("Move",0,.12f);animator.Update(0);var rotation=train.pods[0].wheels[0].localRotation;animator.Update(.10f);
            Check(Quaternion.Angle(rotation,train.pods[0].wheels[0].localRotation)>10,"Animator did not drive the wheels.");animator.SetBool("Walking",false);animator.Update(.2f);animator.Update(.2f);Check(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"),"Queue idle transition failed.");animator.SetBool("Walking",true);animator.Update(.2f);animator.Update(.2f);Check(animator.GetCurrentAnimatorStateInfo(0).IsName("Move"),"Queue move resume failed.");
            return "Queue cargo train: four modules, 16 wheels, 24 animated transforms, "+train.pods.Sum(p=>p.skin.sharedMesh.triangles.Length/3)+" body triangles; moving bounds "+bounds.size.ToString("F3")+".\nMove loop="+move.length.ToString("F2",Inv)+"s; wheel/chassis motion="+maxMotion.ToString("F4",Inv)+"; minimum ground="+minGround.ToString("F5",Inv)+"; root drift=0.\nPASS: Move -> Idle -> Move; 4 ordered dequeues, face handoff, empty queue and reset.";
        }
        static void SaveOwnAssets()
        {foreach(var guid in AssetDatabase.FindAssets("",new[]{Root})){var asset=AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));if(asset)AssetDatabase.SaveAssetIfDirty(asset);}}
        static void ExportSources(Train train)
        {
            var text=new StringBuilder("# Queue cargo train. Full rig and clips are stored in the Unity prefab.\nmtllib EnemyQueue.mtl\nusemtl QueueCargo\n");int offset=1;var baked=new Mesh();
            try
            {
                foreach(var renderer in train.root.GetComponentsInChildren<Renderer>())
                {
                    Mesh mesh;if(renderer is SkinnedMeshRenderer skin){skin.BakeMesh(baked);mesh=baked;}else mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                    var matrix=train.root.transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix;var nm=matrix.inverse.transpose;
                    foreach(var v in mesh.vertices.Select(matrix.MultiplyPoint3x4))text.AppendLine("v "+v.x.ToString("R",Inv)+" "+v.y.ToString("R",Inv)+" "+(-v.z).ToString("R",Inv));
                    foreach(var uv in mesh.uv)text.AppendLine("vt "+uv.x.ToString("R",Inv)+" "+uv.y.ToString("R",Inv));
                    foreach(var n in mesh.normals.Select(n=>nm.MultiplyVector(n).normalized))text.AppendLine("vn "+n.x.ToString("R",Inv)+" "+n.y.ToString("R",Inv)+" "+(-n.z).ToString("R",Inv));
                    var ids=mesh.triangles;for(int i=0;i<ids.Length;i+=3){int a=offset+ids[i],b=offset+ids[i+2],c=offset+ids[i+1];text.AppendLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");}offset+=mesh.vertexCount;
                }
                File.WriteAllText(Root+"/Source~/EnemyQueue.obj",text.ToString());File.WriteAllText(Root+"/Source~/EnemyQueue.mtl","newmtl QueueCargo\nKd 1 1 1\nmap_Kd ../Textures/QueueAlbedo.png\nmap_Ke ../Textures/QueueEmission.png\n");
            }
            finally{Object.DestroyImmediate(baked);}
        }
        internal static Scene PlaceInLab(Scene previous)
        {
            var lab=Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).FirstOrDefault(s=>s.path==Lab);
            if(!lab.IsValid())lab=EditorSceneManager.OpenScene(Lab,OpenSceneMode.Additive);bool wasDirty=lab.isDirty;
            var root=lab.GetRootGameObjects().FirstOrDefault(g=>g.name=="EnemyQueue");
            if(!root){root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath),lab);root.transform.position=new Vector3(-5.15f,0,0);root.transform.rotation=Quaternion.Euler(0,60,0);}
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Clips/EnemyQueue_Move.anim");var preview=root.GetComponent<EnemyRobotLabPreview>();if(!preview)preview=root.AddComponent<EnemyRobotLabPreview>();preview.clip=clip;
            clip.SampleAnimation(root,0);root.GetComponent<QueueEnemyVisual>().ResetQueue();
            var labelRoot=lab.GetRootGameObjects().FirstOrDefault(g=>g.name=="Queue label");
            if(!labelRoot){labelRoot=new GameObject("Queue label");SceneManager.MoveGameObjectToScene(labelRoot,lab);var label=labelRoot.AddComponent<TextMesh>();label.font=UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.GetComponent<Renderer>().sharedMaterial=label.font.material;label.fontSize=64;label.characterSize=.026f;label.anchor=TextAnchor.UpperCenter;label.alignment=TextAlignment.Center;label.color=C("23334B");label.text="QUEUE\nFIFO";labelRoot.transform.position=new Vector3(-5.15f,2.42f,0);labelRoot.transform.rotation=Quaternion.Euler(0,180,0);}
            var camera=lab.GetRootGameObjects().Where(g=>g.name=="Main Camera").Select(g=>g.GetComponent<Camera>()).FirstOrDefault(c=>c);Check(camera,"Comparison scene camera missing.");camera.orthographicSize=3.50f;camera.transform.position=new Vector3(.65f,3.2f,12);camera.transform.LookAt(new Vector3(-1.85f,1.10f,0));
            QueueTurnTestBuilder.Ensure(lab);
            EditorUtility.SetDirty(preview);EditorUtility.SetDirty(camera);EditorSceneManager.MarkSceneDirty(lab);if(!wasDirty)EditorSceneManager.SaveScene(lab);
            if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);return lab;
        }
        static Camera Studio(Scene scene)
        {
            SceneManager.SetActiveScene(scene);RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=C("AABBD4");RenderSettings.fog=false;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Queue studio floor";floor.transform.position=new Vector3(0,-.065f,0);floor.transform.localScale=new Vector3(20,.12f,20);floor.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(CasualEnemyRobotBuilder.Root+"/Materials/LabFloor.mat");Object.DestroyImmediate(floor.GetComponent<Collider>());
            var light=new GameObject("Queue soft key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.color=C("FFF4DF");light.transform.rotation=Quaternion.Euler(40,-25,0);light.shadows=LightShadows.Soft;
            var fill=new GameObject("Queue fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.35f;fill.color=C("B4D8FF");fill.transform.rotation=Quaternion.Euler(25,130,0);fill.shadows=LightShadows.None;
            var camera=new GameObject("Queue capture camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=1.55f;camera.nearClipPlane=.05f;camera.farClipPlane=80;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=C("AABBD1");camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;camera.cullingMask=1<<31;light.cullingMask=1<<31;fill.cullingMask=1<<31;return camera;
        }
        static void RenderSolo(Scene scene,GameObject root,AnimationClip move)
        {
            var camera=Studio(scene);move.SampleAnimation(root,Duration*.12f);camera.transform.position=new Vector3(5.4f,2.9f,4);camera.transform.LookAt(new Vector3(0,.42f,0));Capture(camera,Root+"/Previews~/QueueHero.png",1600,900);
            camera.transform.position=new Vector3(6,2.0f,0);camera.transform.LookAt(new Vector3(0,.42f,0));Capture(camera,Root+"/Previews~/QueueSide.png",1600,900);
            camera.transform.position=new Vector3(0,1.3f,6);camera.transform.LookAt(new Vector3(0,.42f,0));Capture(camera,Root+"/Previews~/QueueFront.png",1600,900);
            camera.transform.position=new Vector3(5.4f,2.9f,4);camera.transform.LookAt(new Vector3(0,.42f,0));root.GetComponent<QueueEnemyVisual>().RemoveFront();Capture(camera,Root+"/Previews~/QueueAfterDequeue.png",1600,900);root.GetComponent<QueueEnemyVisual>().ResetQueue();
        }
        static void RenderLab(Scene lab)
        {
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            try
            {
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=C("AABBD4");RenderSettings.fog=false;Camera camera=null;
                foreach(var root in lab.GetRootGameObjects())
                {
                    if(root.GetComponent<QueueTurnPreview>())continue;
                    var clone=Object.Instantiate(root);clone.name=root.name;
                    foreach(var p in clone.GetComponentsInChildren<EnemyRobotLabPreview>(true)){p.enabled=false;if(p.clip)p.clip.SampleAnimation(p.gameObject,.12f*p.clip.length);}
                    foreach(var t in clone.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                    foreach(var light in clone.GetComponentsInChildren<Light>(true))light.cullingMask=1<<31;
                    if(clone.name=="Main Camera")camera=clone.GetComponent<Camera>();
                }
                Check(camera,"Cloned comparison camera missing.");camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.cullingMask=1<<31;Capture(camera,Root+"/Previews~/QueueLab.png",1800,1000);
            }
            finally{if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
        }
        static void Capture(Camera camera,string path,int width,int height)
        {
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.antiAliasing=4;var previous=camera.targetTexture;var active=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());}
            finally{camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(texture);}
        }
    }
}
