using System;
using System.Linq;
using CodingGame.StageMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CodingGame.Art.StageSelection.Editor
{
    // Island 4 of the stage select, saved in Stage.unity: the stage 4 island option (StageSelectionModels.BuildStageFour) whose
    // title is StageProgress.Title(4), so another pick (e.g. 서버실) is that one title changed and a rerun. Laid out as
    // StageFourPreview does (four islands 7.2 apart, zigzag), with the 3→4 bridge, its lock barrier and purification field saved
    // like islands 1-3's (StageEffects.asset), and its card and lock badge on the map UI (StageCardsUI/StageLocksUI overrides in
    // the scene; their prefabs are untouched). The camera framing and travel are StageCameraController's. Rerunnable.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Art.StageSelection.Editor.StageFourIsland.Apply -quit
    public static class StageFourIsland
    {
        const string Effects="Assets/!_Project/ArtScripts/StageSelection/StageEffects.asset";
        static readonly Vector3[] Positions={new Vector3(-10.8f,.85f,0),new Vector3(-3.6f,.85f,.8f),new Vector3(3.6f,.85f,0),new Vector3(10.8f,.85f,.8f)};

        [MenuItem("Tools/Develop/4스테이지 선택 섬 넣기")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Play 종료 후 실행하세요.");
            string title=StageProgress.Title(4);
            int option=Array.IndexOf(StageSelectionModels.StageFourTitles,title)+1;
            if(option<1)throw new InvalidOperationException($"StageProgress.Title(4) '{title}' is not one of the stage 4 island options ({string.Join(", ",StageSelectionModels.StageFourTitles)}).");
            var scene=EditorSceneManager.OpenScene(StageSelectionScene.Path,OpenSceneMode.Single);
            StageSelectionModels.BuildStageFour(option);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(StageSelectionModels.Root+"/Prefabs/"+StageSelectionModels.StageFourName(option)+".prefab");
            var world=scene.GetRootGameObjects().First(g=>g.name=="Stage Selection World");
            foreach(var old in world.GetComponentsInChildren<StageIslandView>(true).Where(v=>v.stageNumber==4).ToArray())Object.DestroyImmediate(old.gameObject);
            var island=(GameObject)PrefabUtility.InstantiatePrefab(prefab,world.transform);island.name="Stage";
            var views=world.GetComponentsInChildren<StageIslandView>(true).OrderBy(v=>v.stageNumber).ToArray();
            if(views.Length!=4)throw new InvalidOperationException("Expected islands 1-3 in Stage.unity, found "+(views.Length-1));
            island.transform.SetSiblingIndex(views[2].transform.GetSiblingIndex()+1);
            for(int i=0;i<4;i++)views[i].transform.localPosition=Positions[i];

            // The walkways as StageSelectionScene.Build lays them, one more for 3→4.
            var bridges=world.transform.Find("Connecting Circuit Walkways");
            if(!bridges.Find("Bridge 3 to 4"))
            {
                var bridge=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(StageSelectionModels.Root+"/Prefabs/CircuitBridge.prefab"),bridges);
                bridge.name="Bridge 3 to 4";
            }
            for(int b=0;b<3;b++)
            {
                Vector3 from=Positions[b]+new Vector3(2.55f,0,-1.15f),to=Positions[b+1]+new Vector3(-2.55f,0,-1.15f),delta=to-from;
                var t=bridges.Find($"Bridge {b+1} to {b+2}");
                t.localPosition=(from+to)*.5f;t.localRotation=Quaternion.Euler(0,-Mathf.Atan2(delta.z,delta.x)*Mathf.Rad2Deg,0);t.localScale=new Vector3(delta.magnitude+.18f,1,1);
            }

            SaveEffects(island);
            var cards=Object.FindFirstObjectByType<StageCardsView>(FindObjectsInactive.Include);
            var card=Copy(cards,"cards","Stage 4 card","root","button","accent","number","title","state"); // no goal line since 5744eb60
            Text(card,"number","STAGE 04");Text(card,"title",title);
            Copy(Object.FindFirstObjectByType<StageLocksView>(FindObjectsInactive.Include),"badges","Stage 4 lock","root","group","glow","icon");

            StageSelectionScene.Frame(Camera.main,world);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log($"[StageFourIsland] island 4 '{title}' (option {option}) saved in {StageSelectionScene.Path}");
        }

        // The lock barrier and purification field built once and saved, their meshes and materials in StageEffects.asset like
        // islands 1-3's (the 13차 Stage Visuals applier); a rerun replaces island 4's.
        static void SaveEffects(GameObject island)
        {
            var container=AssetDatabase.LoadMainAssetAtPath(Effects);
            foreach(var old in AssetDatabase.LoadAllAssetsAtPath(Effects).Where(a=>a&&a!=container&&a.name.StartsWith("Stage 4 ")))
            {AssetDatabase.RemoveObjectFromAsset(old);Object.DestroyImmediate(old,true);}
            var node=island.GetComponent<StageNode>()??island.AddComponent<StageNode>();
            node.Configure(4,Resources.Load<StageMaterialPalette>("StageMaterialPalette"));
            var barrier=island.GetComponentInChildren<StageLockVisual>(true);var field=island.GetComponentInChildren<StagePurificationVisual>(true);
            var b=new SerializedObject(barrier);var f=new SerializedObject(field);
            foreach(var (made,name) in new[]{(b.FindProperty("wallMesh").objectReferenceValue,"lock wall"),(b.FindProperty("barrierMaterial").objectReferenceValue,"lock hologram"),
                (b.FindProperty("lineMaterial").objectReferenceValue,"lock outline"),(f.FindProperty("field").objectReferenceValue,"purified field"),(f.FindProperty("material").objectReferenceValue,"purified mint")})
            {made.name="Stage 4 "+name;AssetDatabase.AddObjectToAsset(made,container);}
            barrier.MarkBaked();field.MarkBaked();EditorUtility.SetDirty(barrier);EditorUtility.SetDirty(field);
        }

        // Stage 4's entry of a map UI list (cards, badges): a new instance of the part stage 3's entry is, laid out like it, its
        // references found at the same places inside. A rerun replaces it.
        static SerializedProperty Copy(Component view,string list,string name,params string[] fields)
        {
            var so=new SerializedObject(view);var entries=so.FindProperty(list);
            SerializedProperty Entry(int stage)=>Enumerable.Range(0,entries.arraySize).Select(entries.GetArrayElementAtIndex).FirstOrDefault(e=>e.FindPropertyRelative("stage").intValue==stage);
            for(var old=Entry(4);old!=null;old=Entry(4))
            {
                if(old.FindPropertyRelative("root").objectReferenceValue is Component root)Object.DestroyImmediate(root.gameObject);
                entries.DeleteArrayElementAtIndex(Enumerable.Range(0,entries.arraySize).First(i=>entries.GetArrayElementAtIndex(i).FindPropertyRelative("stage").intValue==4));
            }
            var third=Entry(3);var source=(RectTransform)third.FindPropertyRelative("root").objectReferenceValue;
            var rect=(RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(PrefabUtility.GetCorrespondingObjectFromOriginalSource(source.gameObject),source.parent)).transform;
            rect.name=name;rect.anchorMin=source.anchorMin;rect.anchorMax=source.anchorMax;rect.pivot=source.pivot;rect.sizeDelta=source.sizeDelta;rect.localScale=source.localScale;
            rect.anchoredPosition=source.anchoredPosition+new Vector2(510,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rect.gameObject);PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
            entries.arraySize++;var entry=entries.GetArrayElementAtIndex(entries.arraySize-1);
            entry.FindPropertyRelative("stage").intValue=4;
            foreach(string field in fields)
            {
                var from=(Component)third.FindPropertyRelative(field).objectReferenceValue;
                string path=from?Relative(source,from.transform):null;
                entry.FindPropertyRelative(field).objectReferenceValue=from?(path.Length==0?rect:rect.Find(path))?.GetComponent(from.GetType()):null;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return entry;
        }
        static void Text(SerializedProperty card,string field,string text)
        {
            var label=(TMPro.TMP_Text)card.FindPropertyRelative(field).objectReferenceValue;
            label.text=text;PrefabUtility.RecordPrefabInstancePropertyModifications(label);
        }
        static string Relative(Transform root,Transform t){string p="";for(;t&&t!=root;t=t.parent)p=p.Length==0?t.name:t.name+"/"+p;return p;}
    }
}
