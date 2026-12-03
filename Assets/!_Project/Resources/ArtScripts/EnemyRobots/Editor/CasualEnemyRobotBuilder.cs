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
    public static class CasualEnemyRobotBuilder
    {
        public const string Root = "Assets/!_Project/Resources/Models/CasualEnemyRobots";
        public const string Lab = "Assets/!_Project/Scenes/EnemyRobotLab.unity";
        public const string ShaderPath = "Assets/!_Project/Resources/ArtScripts/EnemyRobots/Shaders/EnemyRobotSurface.shader";
        const int AtlasSize = 1024, Tile = 256, Samples = 60;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly List<Mesh> temporary = new List<Mesh>();
        static Mesh box, cylinder, shieldPanel;
        static readonly Dictionary<string,Mesh> shapedMeshes=new Dictionary<string,Mesh>();
        static Material material;
        static float unitScale=1, referenceHeight;
        sealed class Spec
        {
            public string name; public float scale, torso, shoulder, hand, boot, duration, stride, lift, arm, bob;
        }
        static readonly Spec[] specs =
        {
            new Spec { name="Basic", scale=1, torso=1, shoulder=1, hand=1, boot=1, duration=.9f, stride=.15f, lift=.085f, arm=16, bob=.014f },
            new Spec { name="Tank", scale=1.30f, torso=1.30f, shoulder=1.32f, hand=1.22f, boot=1.20f, duration=1.55f, stride=.105f, lift=.04f, arm=0, bob=.006f },
            new Spec { name="Fast", scale=.80f, torso=.82f, shoulder=.80f, hand=.86f, boot=.88f, duration=.64f, stride=.17f, lift=.105f, arm=22, bob=.017f }
        };
        sealed class Piece { public string name; public Transform bone; public Mesh mesh; public Matrix4x4 matrix; public int tile; }
        sealed class Model
        {
            public GameObject root; public Transform rig; public Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
            public List<Piece> pieces=new List<Piece>(); public SkinnedMeshRenderer skin;
            public Quaternion guardUpper,guardForearm,guardHand,shieldMount;
        }
        static readonly Vector3 LeftShieldGrip=new Vector3(-.16f,.055f,-.18f);

        [MenuItem("Tools/Art/Enemies/Build Casual Robot Trio")]
        public static void BuildFromMenu() { Build(); }
        [MenuItem("Tools/Art/Enemies/Build Shield Tank")]
        public static void BuildTankFromMenu(){Debug.Log(BuildTank());}
        public static string Build()=>BuildModels(false);
        public static string BuildTank()=>BuildModels(true);
        static string BuildModels(bool tankOnly)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            foreach (string folder in new[] { Root, Root+"/Meshes", Root+"/Textures", Root+"/Materials", Root+"/Clips", Root+"/Controllers", Root+"/Prefabs" }) EnemyArtAssetUtility.EnsureFolder(folder);
            Directory.CreateDirectory(Root+"/Source~");Directory.CreateDirectory(Root+"/Previews~");
            AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceSynchronousImport);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Check(shader&&!ShaderUtil.ShaderHasError(shader),"Character shader import failed.");
            referenceHeight=ReferenceHeight();unitScale=referenceHeight/1.689f;
            material=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/CasualEnemyRobot.mat");
            if(!tankOnly||!material)
            {
            CreateTextures();
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,Root+"/Materials/CasualEnemyRobot.mat");}
            material.shader=shader; material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/RobotAlbedo.png"));
            material.SetTexture("_EmissionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/RobotEmission.png"));
            material.SetColor("_BaseColor",Color.white);material.SetColor("_AccentColor",C("FFD638"));material.SetFloat("_EmissionStrength",.85f);
            material.SetFloat("_TextureSaturation",1);material.SetFloat("_CelStrength",.55f);material.SetFloat("_LightSoftness",.78f);
            material.SetFloat("_ShadowStrength",.45f);material.SetFloat("_Smoothness",.28f);material.SetFloat("_SpecularStrength",.08f);
            material.SetFloat("_RimStrength",.025f);material.SetFloat("_AccentGlow",0);material.SetFloat("_OutlineWidth",.85f);
            material.SetColor("_OutlineColor",C("202839"));EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            }
            var previousScene=SceneManager.GetActiveScene();var workingScene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(workingScene);
            var reports=new List<string>();
            try
            {
                shapedMeshes.Clear();box=RoundedBox();cylinder=Cylinder();shieldPanel=ShieldPanel();
                foreach(var spec in specs.Where(s=>!tankOnly||s.name=="Tank"))
                {
                    var model=CreateModel(spec);
                    try
                    {
                        var walk=MakeClip(model,spec,false);var idle=MakeClip(model,spec,true);
                        var controller=Controller(spec,walk,idle);
                        var animator=model.root.AddComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                        Check(model.skin.sharedMesh.boneWeights.All(w=>Mathf.Abs(w.weight0-1)<.0001f),"Rigid skin weights must sum to 1.");
                        PrefabUtility.SaveAsPrefabAsset(model.root,Root+"/Prefabs/Enemy"+spec.name+".prefab");
                        ExportObj(model,spec);
                        reports.Add(ValidateMotion(model,spec,walk));
                    }
                    finally{Object.DestroyImmediate(model.root);}
                }
                SaveOwnAssets(tankOnly);
                BuildLab(workingScene,tankOnly);
                if(AssetDatabase.LoadAssetAtPath<GameObject>(QueueEnemyBuilder.PrefabPath))QueueEnemyBuilder.PlaceInLab(previousScene);
                Directory.CreateDirectory("Logs/EnemyRobots");File.WriteAllLines("Logs/EnemyRobots/Build.txt",reports);
                return string.Join("\n",reports)+(tankOnly?"\nSAVED: shield tank mesh, braced idle/walk clips and prefab; comparison scene refreshed.":"\nSAVED: three skinned prefabs, UV albedo/emission atlases, idle/walk clips, controllers, OBJ sources and EnemyRobotLab scene.");
            }
            finally
            {
                foreach(var mesh in temporary)if(mesh&&!EditorUtility.IsPersistent(mesh))Object.DestroyImmediate(mesh);temporary.Clear();shapedMeshes.Clear();
                if(previousScene.IsValid()&&previousScene.isLoaded)SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(workingScene,true);
            }
        }
        static void SaveOwnAssets(bool tankOnly=false)
        {
            foreach(var guid in AssetDatabase.FindAssets("",new[]{Root}))
            {var path=AssetDatabase.GUIDToAssetPath(guid);if(tankOnly&&!Path.GetFileName(path).StartsWith("EnemyTank",StringComparison.Ordinal))continue;var asset=AssetDatabase.LoadMainAssetAtPath(path);if(asset)AssetDatabase.SaveAssetIfDirty(asset);}
        }
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        static Color C(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        static Mesh Track(Mesh mesh){temporary.Add(mesh);return mesh;}
        static Transform Bone(Model model,string name,Transform parent,Vector3 p)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=p;model.bones.Add(name,go.transform);return go.transform;
        }
        static void Part(Model model,string name,Transform bone,Mesh mesh,Vector3 p,Vector3 size,int tile,Vector3 angles=default)
        {
            model.pieces.Add(new Piece{name=name,bone=bone,mesh=mesh,matrix=Matrix4x4.TRS(p,Quaternion.Euler(angles),size),tile=tile});
        }
        static void Box(Model m,string name,Transform bone,Vector3 p,Vector3 size,int tile)=>Part(m,name,bone,box,p,size,tile);
        static void Cyl(Model m,string name,Transform bone,Vector3 p,float radius,float height,int tile,Vector3 angles=default)=>Part(m,name,bone,cylinder,p,new Vector3(radius*2,height,radius*2),tile,angles);
        static void Armor(Model m,string name,Transform bone,string shape,Vector3 p,Vector3 size,int tile,Vector3 angles=default)=>Part(m,name,bone,ShapedMesh(shape),p,size,tile,angles);

        static Model CreateModel(Spec spec)
        {
            var m=new Model{root=new GameObject("Enemy"+spec.name)};
            var rig=new GameObject("Rig").transform;rig.SetParent(m.root.transform,false);rig.localScale=Vector3.one*(spec.scale*unitScale);rig.localPosition=Vector3.up*(.004f*spec.scale*unitScale);m.rig=rig;
            var hips=Bone(m,"Hips",rig,new Vector3(0,.72f,0));
            var chest=Bone(m,"Chest",hips,new Vector3(0,.30f,0));
            bool tank=spec.name=="Tank",fast=spec.name=="Fast";
            float headWidth=tank?1.01f:fast?.72f:.83f,headHeight=tank?.47f:fast?.38f:.40f,headDepth=tank?.64f:fast?.49f:.55f;
            var head=Bone(m,"Head",chest,new Vector3(0,.665f-headHeight*.5f,0));
            Armor(m,"Pelvis",hips,"Hip",new Vector3(0,-.025f,0),new Vector3(.47f*spec.torso,.19f,.34f),2);
            Box(m,"Waist",chest,new Vector3(0,-.28f,0),new Vector3(.45f*spec.torso,.16f,.35f),2);
            Armor(m,"TorsoChassis",chest,"Torso",Vector3.zero,new Vector3(.72f*spec.torso,.50f,.47f),2);
            Armor(m,"ChestShell",chest,fast?"ChestFast":"Chest",new Vector3(0,.015f,.185f),new Vector3(.70f*spec.torso,.45f,.225f),0);
            if(!tank)Armor(m,"LowerChestInset",chest,"Collar",new Vector3(0,-.173f,.250f),new Vector3(.39f*spec.torso,.043f,.025f),1);
            Armor(m,"CollarSocket",chest,"Collar",new Vector3(0,.195f,.255f),new Vector3(.36f*spec.torso,.055f,.035f),2);
            Cyl(m,"Neck",chest,new Vector3(0,.28f,0),.105f,.09f,3);
            Armor(m,"BackArmor",chest,"Back",new Vector3(0,.015f,-.245f),new Vector3(.61f*spec.torso,.40f,.08f),1);
            Armor(m,"BackServiceInset",chest,"Inset",new Vector3(0,.025f,-.292f),new Vector3(.31f*spec.torso,.16f,.018f),2);
            for(int vent=0;vent<3;vent++)Box(m,"BackVent",chest,new Vector3(0,.065f-vent*.035f,-.304f),new Vector3(.23f*spec.torso,.012f,.010f),3);
            Armor(m,"Helmet",head,"Helmet",Vector3.zero,new Vector3(headWidth,headHeight,headDepth),0);
            float visorWidth=headWidth*.72f,visorHeight=tank?.185f:fast?.135f:.145f,visorZ=headDepth*.5f+.005f;
            Armor(m,"Visor",head,"Inset",new Vector3(0,-.018f,visorZ),new Vector3(visorWidth,visorHeight,.026f),5);
            Armor(m,"ChinRim",head,"Collar",new Vector3(0,-headHeight*.35f,headDepth*.455f),new Vector3(headWidth*.65f,.045f,.045f),1);
            foreach(float side in new[]{-1f,1f})
            {
                Box(m,"Eye",head,new Vector3(side*visorWidth*.23f,-.018f,visorZ+.020f),new Vector3(tank?.115f:fast?.085f:.10f,tank?.10f:.075f,.018f),6);
                Cyl(m,"HelmetHinge",head,new Vector3(side*(headWidth*.48f),-.025f,-.02f),tank?.065f:.052f,.026f,8,new Vector3(0,0,90));
                string suffix=side<0?"L":"R";
                var upper=Bone(m,"UpperArm_"+suffix,chest,new Vector3(side*.51f*spec.torso,.13f,0));
                var elbow=Bone(m,"Forearm_"+suffix,upper,new Vector3(0,-.30f,0));
                var hand=Bone(m,"Hand_"+suffix,elbow,new Vector3(0,-.285f,.005f));
                Box(m,"UpperArm",upper,new Vector3(0,-.15f,0),new Vector3(.21f,.27f,.25f),2);
                Armor(m,"Shoulder",upper,fast?"ShoulderFast":"Shoulder",new Vector3(side*.025f,-.015f,0),new Vector3(.34f*spec.shoulder,.31f*spec.shoulder,.39f),0,new Vector3(fast?-10:0,0,side*(tank?5:2)));
                Cyl(m,"Elbow",elbow,Vector3.zero,.092f,.20f,3,new Vector3(0,0,90));
                Armor(m,"Forearm",elbow,"Forearm",new Vector3(0,-.095f,0),new Vector3(.27f*spec.hand,.18f,.30f),2);
                Armor(m,"YellowWrist",elbow,"Band",new Vector3(0,-.215f,0),new Vector3(.28f*spec.hand,.062f,.29f),4);
                Armor(m,"Fist",hand,"Hand",new Vector3(0,-.07f,.015f),new Vector3(.28f*spec.hand,.23f,.30f),2);
                Armor(m,"HandPlate",hand,"Chest",new Vector3(0,-.085f,.164f),new Vector3(.21f*spec.hand,.16f,.055f),12);
                Armor(m,"Thumb",hand,"Hand",new Vector3(-side*.13f*spec.hand,-.035f,.075f),new Vector3(.065f,.12f,.14f),8);
                var thigh=Bone(m,"Thigh_"+suffix,hips,new Vector3(side*(tank?.23f:.195f)*spec.torso,0,0));
                var shin=Bone(m,"Shin_"+suffix,thigh,new Vector3(0,-.31f,0));
                var foot=Bone(m,"Foot_"+suffix,shin,new Vector3(0,-.31f,0));
                Box(m,"Thigh",thigh,new Vector3(0,-.13f,0),new Vector3(.245f,.27f,.285f),2);
                if(tank)Armor(m,"ThighArmor",thigh,"Shin",new Vector3(0,-.13f,.16f),new Vector3(.27f,.22f,.065f),0);
                Cyl(m,"Knee",shin,Vector3.zero,.09f,.235f,3,new Vector3(0,0,90));
                Armor(m,"Shin",shin,"Shin",new Vector3(0,-.15f,.012f),new Vector3(.265f*spec.boot,.275f,.31f),0);
                Armor(m,"KneeCap",shin,"Inset",new Vector3(0,-.02f,.14f),new Vector3(.20f*spec.boot,.11f,.065f),1);
                Armor(m,"Boot",foot,"Boot",new Vector3(0,0,.065f),new Vector3(.32f*spec.boot,.20f,.46f),0);
                Armor(m,"Sole",foot,"Sole",new Vector3(0,-.083f,.065f),new Vector3(.325f*spec.boot,.042f,.47f),9);
                if(fast)Armor(m,"HeelVent",foot,"Inset",new Vector3(0,.035f,-.165f),new Vector3(.14f,.065f,.020f),14);
                upper.localRotation=Quaternion.Euler(0,0,side*12);
            }
            if(tank)
            {
                Armor(m,"BackReinforcement",chest,"Collar",new Vector3(0,-.17f,-.25f),new Vector3(.66f,.075f,.07f),2);
                AddTankShield(m,chest);
            }
            BakeSkin(m,spec);
            return m;
        }
        static void AddTankShield(Model m,Transform chest)
        {
            var center=new Vector3(-.22f,-.23f,.62f);var faceRotation=Quaternion.Euler(-6,-8,-5);
            var upper=m.bones["UpperArm_L"];var forearm=m.bones["Forearm_L"];var hand=m.bones["Hand_L"];
            var grip=center+faceRotation*LeftShieldGrip;var handRotation=Quaternion.Euler(-90,-8,-5);var target=grip-handRotation*new Vector3(0,-.07f,.015f);
            var shoulder=upper.localPosition;var delta=target-shoulder;float distance=Mathf.Clamp(delta.magnitude,.05f,.5849f);var direction=delta.normalized;target=shoulder+direction*distance;
            float along=(.30f*.30f-.285f*.285f+distance*distance)/(2*distance);float bend=Mathf.Sqrt(Mathf.Max(0,.30f*.30f-along*along));
            var pole=new Vector3(-1,-.35f,-.30f);pole=(pole-direction*Vector3.Dot(pole,direction)).normalized;
            var elbow=shoulder+direction*along+pole*bend;var upperRotation=Quaternion.FromToRotation(Vector3.down,elbow-shoulder);var forearmRotation=Quaternion.FromToRotation(Vector3.down,target-elbow);
            m.guardUpper=upperRotation;m.guardForearm=Quaternion.Inverse(upperRotation)*forearmRotation;m.guardHand=Quaternion.Inverse(forearmRotation)*handRotation;
            upper.localRotation=m.guardUpper;forearm.localRotation=m.guardForearm;hand.localRotation=m.guardHand;
            m.bones["UpperArm_R"].localRotation=Quaternion.Euler(10,0,14);m.bones["Forearm_R"].localRotation=Quaternion.Euler(-8,0,0);
            var shield=Bone(m,"Shield",forearm,forearm.InverseTransformPoint(chest.TransformPoint(center)));
            shield.rotation=chest.rotation*faceRotation;m.shieldMount=shield.localRotation;
            Part(m,"ShieldChassis",shield,shieldPanel,Vector3.zero,new Vector3(1.28f,1.24f,.15f),2);
            Part(m,"ShieldRim",shield,shieldPanel,new Vector3(0,0,.025f),new Vector3(1.24f,1.20f,.16f),1);
            Part(m,"ShieldFace",shield,shieldPanel,new Vector3(0,0,.115f),new Vector3(1.10f,1.07f,.065f),0);
            Armor(m,"ShieldCenterRib",shield,"Inset",new Vector3(0,-.01f,.168f),new Vector3(.065f,.91f,.030f),1);
            foreach(float side in new[]{-1f,1f})
            {
                Part(m,"ShieldYellowCorner",shield,box,new Vector3(side*.41f,.385f,.172f),new Vector3(.175f,.040f,.016f),4,new Vector3(0,0,-side*35));
                Armor(m,"ShieldLowerCorner",shield,"Inset",new Vector3(side*.26f,-.34f,.160f),new Vector3(.13f,.06f,.030f),8);
            }
            foreach(float y in new[]{-.055f,.165f})Box(m,"ShieldGripMount",shield,new Vector3(LeftShieldGrip.x,y,-.125f),new Vector3(.075f,.055f,.14f),8);
            Cyl(m,"ShieldLeftGrip",shield,LeftShieldGrip,.037f,.22f,3);
            foreach(float y in new[]{-.065f,-.15f})Armor(m,"ShieldForearmCuff",forearm,"Band",new Vector3(0,y,0),new Vector3(.355f,.045f,.325f),8);
        }

        static void BakeSkin(Model m,Spec spec)
        {
            var bones=m.bones.Values.ToArray();var indices=bones.Select((b,i)=>(b,i)).ToDictionary(v=>v.b,v=>v.i);
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uvs=new List<Vector2>();var weights=new List<BoneWeight>();var triangles=new List<int>();
            foreach(var piece in m.pieces)
            {
                Matrix4x4 matrix=m.root.transform.worldToLocalMatrix*piece.bone.localToWorldMatrix*piece.matrix;
                Matrix4x4 normalMatrix=matrix.inverse.transpose;int start=vertices.Count;
                var source=piece.mesh.vertices;var ns=piece.mesh.normals;var uv=piece.mesh.uv;
                var rect=AtlasRect(piece.tile);
                for(int i=0;i<source.Length;i++)
                {
                    vertices.Add(matrix.MultiplyPoint3x4(source[i]));normals.Add(normalMatrix.MultiplyVector(ns[i]).normalized);
                    Vector2 p=uv.Length==source.Length?uv[i]:Vector2.one*.5f;uvs.Add(new Vector2(rect.x+p.x*rect.width,rect.y+p.y*rect.height));
                    weights.Add(new BoneWeight{boneIndex0=indices[piece.bone],weight0=1});
                }
                triangles.AddRange(piece.mesh.triangles.Select(i=>i+start));
            }
            var mesh=new Mesh{name="Enemy"+spec.name+"_Skinned",indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);
            mesh.boneWeights=weights.ToArray();mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*m.root.transform.localToWorldMatrix).ToArray();mesh.RecalculateBounds();
            string path=Root+"/Meshes/"+mesh.name+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old)
            {
                // Set mesh buffers explicitly so a rebuild also invalidates Unity's cached skin/GPU data.
                old.Clear();old.indexFormat=mesh.indexFormat;old.SetVertices(vertices);old.SetNormals(normals);old.SetUVs(0,uvs);old.SetTriangles(triangles,0);old.bindposes=mesh.bindposes;old.boneWeights=weights.ToArray();old.RecalculateBounds();old.UploadMeshData(false);
                Object.DestroyImmediate(mesh);mesh=old;EditorUtility.SetDirty(mesh);
            }
            else AssetDatabase.CreateAsset(mesh,path);
            var go=new GameObject("Body");go.transform.SetParent(m.root.transform,false);var skin=go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;skin.sharedMaterial=material;skin.bones=bones;skin.rootBone=m.rig;skin.updateWhenOffscreen=true;skin.quality=SkinQuality.Bone1;
            skin.localBounds=new Bounds(new Vector3(0,.85f*spec.scale*unitScale,spec.name=="Tank"?.20f:.03f),new Vector3(2.4f,2.1f,spec.name=="Tank"?1.75f:1.2f)*(spec.scale*unitScale));m.skin=skin;
        }
        static Rect AtlasRect(int tile)=>new Rect(((tile%4)*Tile+32f)/AtlasSize,((tile/4)*Tile+32f)/AtlasSize,(Tile-64f)/AtlasSize,(Tile-64f)/AtlasSize);

        static float ReferenceHeight()
        {
            var definition=AssetDatabase.LoadMainAssetAtPath("Assets/!_Project/Defense/Data/Enemy.asset");
            var reference=definition?new SerializedObject(definition).FindProperty("prefab"):null;
            var actor=reference!=null?reference.objectReferenceValue as Component:null;
            var prefab=actor?actor.gameObject:reference!=null?reference.objectReferenceValue as GameObject:null;
            // Preserve the measured production baseline when this art pack is imported by itself.
            if(!prefab)return 1.435030f;
            var scene=EditorSceneManager.NewPreviewScene();var baked=new Mesh();
            try
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);var points=new List<Vector3>();
                foreach(var renderer in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {renderer.BakeMesh(baked);points.AddRange(baked.vertices.Select(v=>renderer.transform.TransformPoint(v)));}
                Check(points.Count>0,"Reference enemy has no visible skinned vertices.");var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);return bounds.size.y;
            }
            finally{Object.DestroyImmediate(baked);EditorSceneManager.ClosePreviewScene(scene);}
        }

        static void CreateTextures()
        {
            var albedo=new Texture2D(AtlasSize,AtlasSize,TextureFormat.RGBA32,false);var glow=new Texture2D(AtlasSize,AtlasSize,TextureFormat.RGBA32,false,true);
            var a=new Color32[AtlasSize*AtlasSize];var e=new Color32[a.Length];
            var palette=new[]{C("CFD7E5"),C("BCC8D9"),C("343D50"),C("30343F"),C("FFD331"),C("111B2D"),C("FFF061"),C("CFD7E5"),C("7A8493"),C("222A39"),C("343D50"),C("B4C4DA"),C("E1E7EF"),C("FFD638"),C("283347"),C("B2C1D8")};
            for(int y=0;y<AtlasSize;y++)for(int x=0;x<AtlasSize;x++)
            {
                int tile=(y/Tile)*4+x/Tile;float u=(x%Tile)/(Tile-1f),v=(y%Tile)/(Tile-1f);Color color=palette[tile];Color emission=Color.black;
                float noise=Mathf.Sin(x*12.9898f+y*78.233f)*43758.5453f;noise=(noise-Mathf.Floor(noise)-.5f)*.007f;
                float edge=Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v));
                float gradient=.95f+.09f*v;
                if(tile==0||tile==1||tile==12) gradient=.92f+.13f*v-.025f*Mathf.Pow(1-Mathf.Clamp01(edge/.08f),2);
                color*=gradient+noise;color.a=1;
                if(tile==5) color+=new Color(.018f,.028f,.045f)*Mathf.Exp(-Mathf.Pow((v-.7f)*12,2));
                if(tile==6){emission=new Color(1,.77f,.035f);color=Color.Lerp(C("F5CC20"),C("FFF58A"),v);}
                if(tile==14){float line=Mathf.Abs(Mathf.Repeat(v*5,1)-.5f);color=Color.Lerp(color,C("141C2A"),1-Mathf.SmoothStep(.22f,.35f,line));}
                a[y*AtlasSize+x]=color;e[y*AtlasSize+x]=emission;
            }
            albedo.SetPixels32(a);albedo.Apply();glow.SetPixels32(e);glow.Apply();
            try
            {
                File.WriteAllBytes(Root+"/Textures/RobotAlbedo.png",albedo.EncodeToPNG());File.WriteAllBytes(Root+"/Textures/RobotEmission.png",glow.EncodeToPNG());
                foreach(string name in new[]{"RobotAlbedo","RobotEmission"})
                {
                    string path=Root+"/Textures/"+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                    var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Default;importer.sRGBTexture=name=="RobotAlbedo";
                    importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=1024;importer.SaveAndReimport();
                }
            }
            finally{Object.DestroyImmediate(albedo);Object.DestroyImmediate(glow);}
        }
        // Each silhouette is lofted from its own changing cross sections, including bevel rings.
        // Sections store height, width, depth and swept-back depth offset in normalized space.
        static Mesh ShapedMesh(string shape)
        {
            if(shapedMeshes.TryGetValue(shape,out var cached))return cached;
            Vector4 S(float y,float w,float d,float z=0)=>new Vector4(y,w,d,z);
            Vector4[] rings;
            switch(shape)
            {
                case "Helmet": rings=new[]{S(-.5f,.80f,.83f),S(-.39f,.98f,.99f),S(.28f,1,1),S(.44f,.94f,.91f,-.015f),S(.5f,.82f,.79f,-.02f)};break;
                case "Torso": rings=new[]{S(-.5f,.64f,.73f),S(-.31f,.83f,.90f),S(.24f,1,1),S(.44f,.94f,.93f),S(.5f,.78f,.80f)};break;
                case "Chest": rings=new[]{S(-.5f,.59f,.67f,-.025f),S(-.35f,.80f,.91f),S(.30f,1,1),S(.47f,.90f,.83f),S(.5f,.78f,.66f)};break;
                case "ChestFast": rings=new[]{S(-.5f,.40f,.57f,-.06f),S(-.24f,.70f,.90f),S(.31f,1,1),S(.5f,.79f,.66f)};break;
                case "Shoulder": rings=new[]{S(-.5f,.55f,.67f),S(-.24f,.85f,.92f),S(.16f,1,1),S(.40f,.92f,.88f,-.03f),S(.5f,.64f,.65f,-.05f)};break;
                case "ShoulderFast": rings=new[]{S(-.5f,.45f,.56f,-.05f),S(-.12f,.85f,.92f),S(.18f,1,1,-.07f),S(.5f,.62f,.64f,-.16f)};break;
                case "Forearm": rings=new[]{S(-.5f,.77f,.78f),S(-.40f,.91f,.90f),S(.18f,1,1),S(.5f,.68f,.74f)};break;
                case "Hand": rings=new[]{S(-.5f,.72f,.77f),S(-.35f,.94f,1),S(.21f,1,1),S(.5f,.74f,.71f,-.035f)};break;
                case "Shin": rings=new[]{S(-.5f,.74f,.72f),S(-.36f,.86f,.85f),S(.25f,1,1),S(.5f,.70f,.67f,-.04f)};break;
                case "Boot": rings=new[]{S(-.5f,.94f,.94f),S(-.32f,1,1),S(.04f,.93f,.92f,-.035f),S(.38f,.72f,.62f,-.13f),S(.5f,.63f,.54f,-.16f)};break;
                case "Sole": rings=new[]{S(-.5f,.92f,.92f),S(-.30f,1,1),S(.3f,1,1),S(.5f,.94f,.94f)};break;
                case "Band": rings=new[]{S(-.5f,.88f,.88f),S(-.30f,1,1),S(.3f,1,1),S(.5f,.88f,.88f)};break;
                case "Back": rings=new[]{S(-.5f,.61f,.65f),S(-.34f,.82f,.90f),S(.30f,1,1),S(.5f,.81f,.73f)};break;
                case "Hip": rings=new[]{S(-.5f,.78f,.80f),S(-.28f,1,1),S(.3f,.95f,.95f),S(.5f,.76f,.77f)};break;
                default: rings=new[]{S(-.5f,.76f,.70f),S(-.28f,1,1),S(.28f,1,1),S(.5f,.76f,.70f)};break;
            }
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uvs=new List<Vector2>();var triangles=new List<int>();
            Vector3 Point(Vector4 ring,int index)
            {
                int corner=index/4;float a=(corner*90+(index%4)*30)*Mathf.Deg2Rad;
                float w=ring.y*.5f,d=ring.z*.5f,r=Mathf.Min(w,d)*.40f;
                float cx=(corner==0||corner==3?1:-1)*(w-r),cz=(corner<2?1:-1)*(d-r);
                return new Vector3(cx+Mathf.Cos(a)*r,ring.x,cz+Mathf.Sin(a)*r+ring.w);
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,float u0,float u1,float v0,float v1)
            {
                int start=vertices.Count;var normal=Vector3.Cross(b-a,c-a).normalized;bool flip=Vector3.Dot(normal,outward)<0;if(flip)normal=-normal;
                vertices.AddRange(new[]{a,b,c,d});normals.AddRange(new[]{normal,normal,normal,normal});uvs.AddRange(new[]{new Vector2(u0,v0),new Vector2(u1,v0),new Vector2(u1,v1),new Vector2(u0,v1)});
                triangles.AddRange(flip?new[]{start,start+2,start+1,start,start+3,start+2}:new[]{start,start+1,start+2,start,start+2,start+3});
            }
            for(int ring=0;ring<rings.Length-1;ring++)for(int i=0;i<16;i++)
            {
                var a=Point(rings[ring],i);var b=Point(rings[ring],(i+1)%16);var c=Point(rings[ring+1],(i+1)%16);var d=Point(rings[ring+1],i);
                var middle=(a+b+c+d)*.25f;Face(a,b,c,d,new Vector3(middle.x,0,middle.z-(rings[ring].w+rings[ring+1].w)*.5f),i/16f,(i+1)/16f,rings[ring].x+.5f,rings[ring+1].x+.5f);
            }
            foreach(int side in new[]{-1,1})
            {
                var ring=rings[side<0?0:rings.Length-1];var center=new Vector3(0,ring.x,ring.w);
                for(int i=0;i<16;i++)
                {
                    var a=Point(ring,i);var b=Point(ring,(i+1)%16);int start=vertices.Count;vertices.AddRange(new[]{center,a,b});normals.AddRange(new[]{Vector3.up*side,Vector3.up*side,Vector3.up*side});uvs.AddRange(new[]{Vector2.one*.5f,new Vector2(a.x+.5f,a.z+.5f),new Vector2(b.x+.5f,b.z+.5f)});
                    bool flip=Vector3.Dot(Vector3.Cross(a-center,b-center),Vector3.up*side)<0;triangles.AddRange(flip?new[]{start,start+2,start+1}:new[]{start,start+1,start+2});
                }
            }
            var mesh=new Mesh{name="Authored "+shape+" shell"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();shapedMeshes[shape]=Track(mesh);return mesh;
        }
        static Mesh ShieldPanel()
        {
            var outline=new[]{new Vector2(-.13f,-.5f),new Vector2(.13f,-.5f),new Vector2(.29f,-.34f),new Vector2(.5f,.34f),new Vector2(.34f,.5f),new Vector2(-.34f,.5f),new Vector2(-.5f,.34f),new Vector2(-.29f,-.34f)};
            float[] depths={-.5f,-.32f,.32f,.5f},scales={.92f,1,1,.92f};
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
            {
                int start=vertices.Count;var normal=Vector3.Cross(b-a,c-a).normalized;bool flip=Vector3.Dot(normal,outward)<0;if(flip)normal=-normal;
                vertices.AddRange(new[]{a,b,c});normals.AddRange(new[]{normal,normal,normal});uv.AddRange(new[]{new Vector2(a.x+.5f,a.y+.5f),new Vector2(b.x+.5f,b.y+.5f),new Vector2(c.x+.5f,c.y+.5f)});triangles.AddRange(flip?new[]{start,start+2,start+1}:new[]{start,start+1,start+2});
            }
            Vector3 P(int ring,int i)=>new Vector3(outline[i].x*scales[ring],outline[i].y*scales[ring],depths[ring]);
            for(int ring=0;ring<depths.Length-1;ring++)for(int i=0;i<outline.Length;i++)
            {
                int next=(i+1)%outline.Length;var a=P(ring,i);var b=P(ring,next);var c=P(ring+1,next);var d=P(ring+1,i);var middle=(a+b+c+d)*.25f;var outward=new Vector3(middle.x,middle.y,0);Triangle(a,b,c,outward);Triangle(a,c,d,outward);
            }
            for(int i=0;i<outline.Length;i++)
            {int next=(i+1)%outline.Length;Triangle(new Vector3(0,0,-.5f),P(0,i),P(0,next),Vector3.back);Triangle(new Vector3(0,0,.57f),P(3,i),P(3,next),Vector3.forward);}
            var mesh=new Mesh{name="Clipped beveled shield plate"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return Track(mesh);
        }
        static Mesh RoundedBox()
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();const float radius=.13f;
            float[] c={-.5f,-.5f+radius*.25f,-.5f+radius,0,.5f-radius,.5f-radius*.25f,.5f};
            foreach(var normal in new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back})
            {
                var u=normal==Vector3.up||normal==Vector3.down?Vector3.right:Vector3.Cross(Vector3.up,normal);var w=Vector3.Cross(normal,u);int start=vertices.Count;
                for(int y=0;y<c.Length;y++)for(int x=0;x<c.Length;x++)
                {
                    var p=normal*.5f+u*c[x]+w*c[y];var q=new Vector3(Mathf.Clamp(p.x,-.5f+radius,.5f-radius),Mathf.Clamp(p.y,-.5f+radius,.5f-radius),Mathf.Clamp(p.z,-.5f+radius,.5f-radius));
                    var n=(p-q).normalized;vertices.Add(q+n*radius);normals.Add(n);uv.Add(new Vector2(c[x]+.5f,c[y]+.5f));
                }
                for(int y=0;y<c.Length-1;y++)for(int x=0;x<c.Length-1;x++){int i=start+y*c.Length+x;triangles.AddRange(new[]{i,i+1,i+c.Length+1,i,i+c.Length+1,i+c.Length});}
            }
            var mesh=new Mesh{name="Rounded robot panel"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return Track(mesh);
        }
        static Mesh Cylinder()
        {
            const int segments=24;var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<=segments;i++)
            {
                float a=i*Mathf.PI*2/segments;var n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                for(int y=0;y<2;y++){vertices.Add(n*.5f+Vector3.up*(y-.5f));normals.Add(n);uv.Add(new Vector2((float)i/segments,y));}
                if(i<segments){int v=i*2;triangles.AddRange(new[]{v,v+1,v+3,v,v+3,v+2});}
            }
            foreach(int side in new[]{-1,1})
            {
                int center=vertices.Count;vertices.Add(Vector3.up*.5f*side);normals.Add(Vector3.up*side);uv.Add(Vector2.one*.5f);
                for(int i=0;i<=segments;i++)
                {
                    float a=i*Mathf.PI*2/segments;var p=new Vector3(Mathf.Cos(a)*.5f,side*.5f,Mathf.Sin(a)*.5f);vertices.Add(p);normals.Add(Vector3.up*side);uv.Add(new Vector2(p.x+.5f,p.z+.5f));
                    if(i<segments){if(side>0)triangles.AddRange(new[]{center,center+i+2,center+i+1});else triangles.AddRange(new[]{center,center+i+1,center+i+2});}
                }
            }
            var mesh=new Mesh{name="Robot joint cylinder"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return Track(mesh);
        }

        static Dictionary<string,(Vector3 position,Quaternion rotation)> Pose(Model m,Spec spec,float phase,bool idle)
        {
            bool tank=spec.name=="Tank";
            float angle=phase*Mathf.PI*2;
            float bob=idle?Mathf.Sin(angle)*.003f:spec.bob*(1-Mathf.Cos(angle*2));
            float hipY=.72f-(tank?.045f:spec.name=="Fast"?.04f:.025f)+bob;
            var result=m.bones.ToDictionary(p=>p.Key,p=>(p.Value.localPosition,Quaternion.identity));
            result["Hips"]=(new Vector3(0,hipY,0),Quaternion.identity);
            float lean=tank?(idle?6:8+Mathf.Cos(angle*2)*.6f):spec.name=="Fast"?5.0f:2.5f;
            float bodySwing=idle?0:Mathf.Sin(angle)*(tank?.5f:2.0f);
            var chestRotation=Quaternion.Euler(lean,(tank?-4:0)+bodySwing*(tank?.35f:.7f),bodySwing*(tank?.4f:1));
            result["Chest"]=(m.bones["Chest"].localPosition,chestRotation);
            result["Head"]=(m.bones["Head"].localPosition,Quaternion.Euler(-lean*.45f,-bodySwing*.5f,-bodySwing*.6f));
            foreach(float side in new[]{-1f,1f})
            {
                string suffix=side<0?"L":"R";float p=Mathf.Repeat(phase+(side>0?.5f:0),1);
                float z=0,lift=0,pitch=0;
                if(!idle)
                {
                    float stance=tank?.67f:.60f;
                    if(p<stance)z=spec.stride*(1-2*p/stance);
                    else
                    {
                        float u=(p-stance)/(1-stance), u2=u*u,u3=u2*u;
                        float tangent=-2*spec.stride/stance*(1-stance);
                        z=(2*u3-3*u2+1)*(-spec.stride)+(u3-2*u2+u)*tangent+(-2*u3+3*u2)*spec.stride+(u3-u2)*tangent;
                        lift=spec.lift*Mathf.Pow(Mathf.Sin(Mathf.PI*u),2);pitch=-9*Mathf.Sin(Mathf.PI*u);
                    }
                }
                if(tank)z+=side<0?.05f:-.05f;
                float down=hipY-(.10f+lift), length=Mathf.Clamp(Mathf.Sqrt(down*down+z*z),.05f,.6199f);
                float alpha=Mathf.Atan2(z,down), bend=Mathf.Acos(Mathf.Clamp(length/.62f,-1,1));
                float thigh=(-alpha-bend)*Mathf.Rad2Deg;
                float knee=2*bend*Mathf.Rad2Deg;
                float ankle=-(thigh+knee)+pitch;
                result["Thigh_"+suffix]=(m.bones["Thigh_"+suffix].localPosition,Quaternion.Euler(thigh,0,0));
                result["Shin_"+suffix]=(m.bones["Shin_"+suffix].localPosition,Quaternion.Euler(knee,0,0));
                result["Foot_"+suffix]=(m.bones["Foot_"+suffix].localPosition,Quaternion.Euler(ankle,0,0));
                float swing=idle?0:Mathf.Cos(p*Mathf.PI*2)*spec.arm;
                result["UpperArm_"+suffix]=(m.bones["UpperArm_"+suffix].localPosition,Quaternion.Euler(swing,0,side*12));
                result["Forearm_"+suffix]=(m.bones["Forearm_"+suffix].localPosition,Quaternion.Euler(-5-Mathf.Max(0,-swing)*.2f,0,0));
            }
            if(tank)
            {
                float brace=idle?Mathf.Sin(angle)*.2f:Mathf.Sin(angle*2)*.65f;
                result["UpperArm_L"]=(m.bones["UpperArm_L"].localPosition,m.guardUpper*Quaternion.Euler(brace,0,0));
                result["Forearm_L"]=(m.bones["Forearm_L"].localPosition,m.guardForearm);result["Hand_L"]=(m.bones["Hand_L"].localPosition,m.guardHand);
                result["UpperArm_R"]=(m.bones["UpperArm_R"].localPosition,Quaternion.Euler(10+(idle?0:Mathf.Cos(angle)*5),0,14));
                result["Forearm_R"]=(m.bones["Forearm_R"].localPosition,Quaternion.Euler(-8,0,0));
                result["Shield"]=(m.bones["Shield"].localPosition,m.shieldMount);
            }
            return result;
        }
        static AnimationClip MakeClip(Model m,Spec spec,bool idle)
        {
            string name="Enemy"+spec.name+(idle?"_Idle":"_Walk");float duration=idle?2.4f:spec.duration;
            var clip=new AnimationClip{name=name,frameRate=60,wrapMode=WrapMode.Loop,legacy=false};
            var poses=Enumerable.Range(0,Samples+1).Select(i=>Pose(m,spec,(float)i/Samples,idle)).ToArray();
            foreach(var bone in m.bones)
            {
                string path=AnimationUtility.CalculateTransformPath(bone.Value,m.root.transform);
                foreach(string component in new[]{"x","y","z","w"})
                {
                    int c=component=="x"?0:component=="y"?1:component=="z"?2:3;
                    var values=poses.Select(p=>p[bone.Key].rotation[c]).ToArray();
                    clip.SetCurve(path,typeof(Transform),"m_LocalRotation."+component,Curve(values,duration));
                }
                if(bone.Key=="Hips")
                    foreach(string component in new[]{"x","y","z"})
                    {
                        int c=component=="x"?0:component=="y"?1:2;
                        clip.SetCurve(path,typeof(Transform),"m_LocalPosition."+component,Curve(poses.Select(p=>p[bone.Key].position[c]).ToArray(),duration));
                    }
            }
            clip.EnsureQuaternionContinuity();var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;settings.loopBlend=true;settings.keepOriginalOrientation=true;settings.keepOriginalPositionXZ=true;settings.keepOriginalPositionY=true;AnimationUtility.SetAnimationClipSettings(clip,settings);
            string assetPath=Root+"/Clips/"+name+".anim";var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if(existing){EditorUtility.CopySerialized(clip,existing);Object.DestroyImmediate(clip);existing.name=name;EditorUtility.SetDirty(existing);return existing;}
            AssetDatabase.CreateAsset(clip,assetPath);return clip;
        }
        static AnimationCurve Curve(float[] values,float duration)
        {
            var keys=new Keyframe[values.Length];float delta=duration/Samples;
            for(int i=0;i<keys.Length;i++)
            {
                int prev=i==0?values.Length-2:i-1,next=i==values.Length-1?1:i+1;
                float slope=(values[next]-values[prev])/(2*delta);
                keys[i]=new Keyframe(i*delta,values[i],slope,slope);
            }
            var curve=new AnimationCurve(keys){preWrapMode=WrapMode.Loop,postWrapMode=WrapMode.Loop};return curve;
        }
        static AnimatorController Controller(Spec spec,AnimationClip walk,AnimationClip idle)
        {
            string path=Root+"/Controllers/Enemy"+spec.name+".controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine=controller.layers[0].stateMachine;
            foreach(var child in machine.states)machine.RemoveState(child.state);
            controller.parameters=new[]{new AnimatorControllerParameter{name="Walking",type=AnimatorControllerParameterType.Bool,defaultBool=true},new AnimatorControllerParameter{name="WalkSpeed",type=AnimatorControllerParameterType.Float,defaultFloat=1}};
            var moving=machine.AddState("Walk");moving.motion=walk;moving.writeDefaultValues=false;moving.speedParameter="WalkSpeed";moving.speedParameterActive=true;
            var standing=machine.AddState("Idle");standing.motion=idle;standing.writeDefaultValues=false;
            var stop=moving.AddTransition(standing);stop.hasExitTime=false;stop.duration=.12f;stop.AddCondition(AnimatorConditionMode.IfNot,0,"Walking");
            var start=standing.AddTransition(moving);start.hasExitTime=false;start.duration=.12f;start.AddCondition(AnimatorConditionMode.If,0,"Walking");
            machine.defaultState=moving;EditorUtility.SetDirty(controller);return controller;
        }
        static string ValidateMotion(Model m,Spec spec,AnimationClip walk)
        {
            Check(Mathf.Abs(m.skin.sharedMesh.bounds.size.y-referenceHeight*spec.scale)<.005f,"Body size is not matched to the existing enemy.");
            var rootPosition=m.root.transform.position;var rootRotation=m.root.transform.rotation;
            walk.SampleAnimation(m.root,0);var first=m.bones.ToDictionary(p=>p.Key,p=>(p.Value.localPosition,p.Value.localRotation));
            walk.SampleAnimation(m.root,walk.length);
            foreach(var p in m.bones)Check(Vector3.Distance(first[p.Key].localPosition,p.Value.localPosition)<.0001f&&Quaternion.Angle(first[p.Key].localRotation,p.Value.localRotation)<.02f,"Walk loop seam on "+p.Key);
            var mesh=new Mesh();float minGround=10,maxStanceError=0,maxMotion=0,maxGripError=0;
            try
            {
                Vector3[] old=null;var weights=m.skin.sharedMesh.boneWeights;
                for(int i=0;i<40;i++)
                {
                    float phase=i/40f;walk.SampleAnimation(m.root,phase*walk.length);m.skin.BakeMesh(mesh);var vertices=mesh.vertices;
                    minGround=Mathf.Min(minGround,vertices.Min(v=>v.y));
                    if(old!=null)for(int v=0;v<vertices.Length;v++)maxMotion=Mathf.Max(maxMotion,Vector3.Distance(vertices[v],old[v]));
                    old=vertices.ToArray();
                    foreach(string side in new[]{"L","R"})
                    {
                        if(spec.name=="Tank"&&side=="L")
                        {
                            var grip=m.bones["Shield"].TransformPoint(LeftShieldGrip);var hand=m.bones["Hand_L"].TransformPoint(new Vector3(0,-.07f,.015f));maxGripError=Mathf.Max(maxGripError,Vector3.Distance(grip,hand));
                        }
                        float p=Mathf.Repeat(phase+(side=="R"?.5f:0),1);if(p>=(spec.name=="Tank"?.66f:.59f))continue;
                        int bone=Array.IndexOf(m.skin.bones,m.bones["Foot_"+side]);float bottom=vertices.Where((v,k)=>weights[k].boneIndex0==bone).Min(v=>v.y);
                        maxStanceError=Mathf.Max(maxStanceError,Mathf.Abs(bottom));
                    }
                    Check(m.root.transform.position==rootPosition&&Quaternion.Angle(m.root.transform.rotation,rootRotation)<.001f,"Animated actor root drifted.");
                }
            }
            finally{Object.DestroyImmediate(mesh);}
            Check(minGround>-.015f,"Feet penetrate the floor: "+minGround);Check(maxStanceError<.015f,"Stance foot contact error: "+maxStanceError);Check(maxMotion>.005f,"Walk has no visible skinned motion.");
            if(spec.name=="Tank")Check(maxGripError<.015f,"Tank hands slipped off the shield grips: "+maxGripError);
            return spec.name+": height="+m.skin.sharedMesh.bounds.size.y.ToString("F4",Inv)+" ("+spec.scale.ToString("F2",Inv)+"x existing basic), "+m.skin.sharedMesh.vertexCount+" vertices / "+m.skin.sharedMesh.triangles.Length/3+" triangles; "+m.bones.Count+" rigid bones; loop "+walk.length.ToString("F2",Inv)+"s; stance error="+maxStanceError.ToString("F5",Inv)+"; root drift=0."+(spec.name=="Tank"?" Shield grip error="+maxGripError.ToString("F6",Inv):"");
        }
        static void ExportObj(Model m,Spec spec)
        {
            var mesh=m.skin.sharedMesh;var sb=new StringBuilder("# Casual enemy robot rest mesh. Animated rig is in the Unity prefab.\nmtllib EnemyRobots.mtl\nusemtl EnemyRobot\n");
            foreach(var v in mesh.vertices)sb.AppendLine("v "+v.x.ToString("R",Inv)+" "+v.y.ToString("R",Inv)+" "+(-v.z).ToString("R",Inv));
            foreach(var uv in mesh.uv)sb.AppendLine("vt "+uv.x.ToString("R",Inv)+" "+uv.y.ToString("R",Inv));
            foreach(var n in mesh.normals)sb.AppendLine("vn "+n.x.ToString("R",Inv)+" "+n.y.ToString("R",Inv)+" "+(-n.z).ToString("R",Inv));
            var ids=mesh.triangles;for(int i=0;i<ids.Length;i+=3){int a=ids[i]+1,b=ids[i+2]+1,c=ids[i+1]+1;sb.AppendLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");}
            File.WriteAllText(Root+"/Source~/Enemy"+spec.name+".obj",sb.ToString());
            File.WriteAllText(Root+"/Source~/EnemyRobots.mtl","newmtl EnemyRobot\nKd 1 1 1\nmap_Kd ../Textures/RobotAlbedo.png\nmap_Ke ../Textures/RobotEmission.png\n");
        }

        static Material LabMaterial(string name,Color color)
        {
            string path=Root+"/Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat)return mat;
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.18f);EditorUtility.SetDirty(mat);AssetDatabase.SaveAssetIfDirty(mat);return mat;
        }
        static void BuildLab(Scene scene,bool tankOnly)
        {
            var previous=SceneManager.GetActiveScene();
            var loadedLab=Enumerable.Range(0,SceneManager.sceneCount).Select(SceneManager.GetSceneAt).FirstOrDefault(s=>s.path==Lab&&s.handle!=scene.handle);
            bool labWasDirty=loadedLab.IsValid()&&loadedLab.isDirty;
            try
            {
                SceneManager.SetActiveScene(scene);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=C("AABBD4");RenderSettings.fog=false;
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Neutral studio floor";floor.transform.position=new Vector3(0,-.07f,0);floor.transform.localScale=new Vector3(20,.12f,20);floor.GetComponent<Renderer>().sharedMaterial=LabMaterial("LabFloor",C("788DA7"));Object.DestroyImmediate(floor.GetComponent<Collider>());
                var light=new GameObject("Soft key light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.color=C("FFF4DF");light.transform.rotation=Quaternion.Euler(40,-25,0);light.shadows=LightShadows.Soft;
                var fill=new GameObject("Cool fill light").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.35f;fill.color=C("B4D8FF");fill.transform.rotation=Quaternion.Euler(25,130,0);fill.shadows=LightShadows.None;
                var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=2.25f;camera.nearClipPlane=.05f;camera.farClipPlane=80;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=C("AABBD1");camera.allowHDR=true;
                camera.transform.position=new Vector3(2.5f,3.2f,12);camera.transform.LookAt(new Vector3(0,1.10f,0));camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                camera.gameObject.AddComponent<AudioListener>();
                var actors=new List<GameObject>();
                for(int i=0;i<specs.Length;i++)
                {
                    var spec=specs[i];float x=(1-i)*2.15f;
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Enemy"+spec.name+".prefab");
                    var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);go.transform.position=new Vector3(x,0,0);actors.Add(go);
                    var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Clips/Enemy"+spec.name+"_Walk.anim");clip.SampleAnimation(go,0);
                    var label=new GameObject(spec.name+" label").AddComponent<TextMesh>();label.text=spec.name.ToUpperInvariant()+"\n"+spec.scale.ToString("0.00",Inv)+"x";label.font=UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.GetComponent<Renderer>().sharedMaterial=label.font.material;label.fontSize=64;label.characterSize=.026f;label.anchor=TextAnchor.UpperCenter;label.alignment=TextAlignment.Center;label.color=C("23334B");label.transform.position=new Vector3(x,2.42f,0);label.transform.rotation=Quaternion.Euler(0,180,0);
                }
                foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                camera.cullingMask=1<<31;light.cullingMask=1<<31;fill.cullingMask=1<<31;
                SaveOwnAssets(tankOnly);if(!loadedLab.IsValid())EditorSceneManager.SaveScene(scene,Lab);
                Capture(camera,Root+"/Previews~/Trio.png",1600,900);
                camera.transform.position=new Vector3(0,.95f,12);camera.transform.LookAt(new Vector3(0,.95f,0));Capture(camera,Root+"/Previews~/Front.png",1600,900);
                foreach(var actor in actors)actor.transform.rotation=Quaternion.Euler(0,180,0);
                Capture(camera,Root+"/Previews~/Back.png",1600,900);
                foreach(var actor in actors)actor.transform.rotation=Quaternion.Euler(0,90,0);
                Capture(camera,Root+"/Previews~/Side.png",1600,900);
                foreach(var actor in actors)actor.transform.rotation=Quaternion.identity;
                camera.transform.position=new Vector3(0,9,7);camera.transform.LookAt(new Vector3(0,.6f,0));
                Capture(camera,Root+"/Previews~/GameAngle.png",1600,900);
                var tankActor=actors.First(g=>g.name=="EnemyTank");var tankClip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Clips/EnemyTank_Walk.anim");var labels=scene.GetRootGameObjects().Where(g=>g.GetComponent<TextMesh>()).ToArray();
                foreach(var actor in actors)if(actor!=tankActor)actor.SetActive(false);foreach(var label in labels)label.SetActive(false);
                tankClip.SampleAnimation(tankActor,tankClip.length*.15f);camera.orthographicSize=1.28f;camera.transform.position=new Vector3(4.6f,2.6f,6.3f);camera.transform.LookAt(new Vector3(0,.86f,.20f));Capture(camera,Root+"/Previews~/TankShield.png",1400,1000);
                camera.transform.position=new Vector3(6,1.9f,0);camera.transform.LookAt(new Vector3(0,.86f,.20f));Capture(camera,Root+"/Previews~/TankShieldSide.png",1400,1000);
                foreach(var actor in actors)actor.SetActive(true);foreach(var label in labels)label.SetActive(true);camera.orthographicSize=2.25f;tankClip.SampleAnimation(tankActor,0);
                foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=0;
                camera.cullingMask=~0;light.cullingMask=~0;fill.cullingMask=~0;
                camera.transform.position=new Vector3(2.5f,3.2f,12);camera.transform.LookAt(new Vector3(0,1.10f,0));
                foreach(var actor in actors)
                {
                    string name=actor.name.Replace("Enemy","");var preview=actor.AddComponent<EnemyRobotLabPreview>();preview.clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Clips/Enemy"+name+"_Walk.anim");
                }
                if(!loadedLab.IsValid())EditorSceneManager.SaveScene(scene,Lab);
                else
                {
                    // Refresh the open lab's owned labels/camera without rebuilding its hierarchy or discarding edits.
                    foreach(var root in loadedLab.GetRootGameObjects())
                    {
                        foreach(var spec in specs)if(root.name==spec.name+" label")
                        {
                            var label=root.GetComponent<TextMesh>();if(label){label.text=spec.name.ToUpperInvariant()+"\n"+spec.scale.ToString("0.00",Inv)+"x";var p=label.transform.position;p.y=2.42f;label.transform.position=p;EditorUtility.SetDirty(label);}
                        }
                        if(root.name=="Main Camera"&&root.TryGetComponent<Camera>(out var labCamera))
                        {labCamera.orthographicSize=2.25f;labCamera.transform.position=camera.transform.position;labCamera.transform.rotation=camera.transform.rotation;EditorUtility.SetDirty(labCamera);}
                    }
                    EditorSceneManager.MarkSceneDirty(loadedLab);if(!labWasDirty)EditorSceneManager.SaveScene(loadedLab);
                }
            }
            finally
            {
                if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);
            }
        }
        static void Capture(Camera camera,string path,int width,int height)
        {
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.antiAliasing=4;
            var oldTarget=camera.targetTexture;var active=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());}
            finally{camera.targetTexture=oldTarget;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(texture);}
        }
    }
}
