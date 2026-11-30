using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Healer.asset and Shielder.asset in Defense/Data as copies of Enemy.asset (their own models, prefabs and icons come from
    // SupportMonsterArt.Apply). GameData apply puts them in the campaign when Balance.md uses them.
    // Also QueueCentipede.asset and StackCentipede.asset the same way (3-4), the Reflector (3-3, its model from SupportMonsterArt),
    // and TreeLegion.asset (3-3) with its own models: TreeLegion.prefab (the root) and TreeLegionNode.prefab (the nodes below it)
    // from the Blender models in Defense/Models/TreeLegion (Art~/TreeLegion/tree_nature.py), each a copy of Enemy.prefab with its model swapped.
    public static class SupportEnemies
    {
        const string Folder = "Assets/!_Project/Defense/Data";
        public const string StackDescription = "상자가 한 층씩 쌓여 걷는 스택. 몇 초마다 맨 위에 새 층이 떨어집니다(최대 8층). 맨 위 층(가장 나중에 쌓인 층)만 피해를 받고, 그냥 쏘면 맨 아래 층에 막힙니다. e.top()을 노리세요.";

        public static void Create()
        {
            Make("Healer", "힐러", "몇 초마다 주변 적의 체력을 회복시킵니다. 먼저 쓰러뜨리지 않으면 다른 적이 잘 죽지 않습니다.",
                new EnemySpec { type = EnemyType.Healer, health = 30, speed = 1.4f, damage = 6, attackInterval = 1.2f, abilityInterval = 2.5f, abilityRadius = 3, abilityAmount = 10 });
            Make("Shielder", "보호막병", "몇 초마다 주변 적에게 체력보다 먼저 피해를 받는 보호막을 씌웁니다. break_shield()로 깨세요.",
                new EnemySpec { type = EnemyType.Shielder, health = 30, speed = 1.5f, damage = 6, attackInterval = 1.2f, abilityInterval = 3, abilityRadius = 2.5f, abilityAmount = 12 });
            // Centipedes: a Balance.md row is one centipede, its count the segments it starts with, its interval their spacing.
            Make("QueueCentipede", "큐 지네", "마디가 한 줄로 걷는 지네. 맨 앞 마디(가장 먼저 들어온 마디)만 피해를 받습니다. e.front()를 노리세요.",
                new EnemySpec { type = EnemyType.Queue, health = 10, speed = 1.2f, damage = 6, attackInterval = 1.2f });
            Make("StackCentipede", "스택 지네", StackDescription,
                new EnemySpec { type = EnemyType.Stack, health = 10, speed = 1.2f, damage = 6, attackInterval = 1.2f, abilityInterval = 4, segmentCap = 8 });
            // Reflector (3-3): every 3 s normal, then 2 s reflecting (hits go back to the robot that made them).
            Make("Reflector", "반사병", "몇 초마다 거울처럼 빛나는 반사 상태가 됩니다. 그동안 맞은 공격은 쏜 로봇에게 튕겨 갑니다. e.reflecting이면 건너뛰세요.",
                new EnemySpec { type = EnemyType.Reflector, health = 24, speed = 1.2f, damage = 6, attackInterval = 1.2f, reflectOn = 2, reflectOff = 3 });
            // A tree legion: a Balance.md row's count is how many trees, each a whole tree of random shape (TreeNode.Roll).
            // ponytail: its wave-panel icon is still Enemy.asset's; render a tree icon when the art is final.
            Make("TreeLegion", "군단 트리", "대장(뿌리) 아래로 가지가 갈라진 이진 트리. 아래에 살아 있는 마디 하나마다 받는 피해가 절반이 되니 잎부터 쓰러뜨리세요. 쓰러진 마디는 아래 가지도 함께 쓰러집니다. 근접 로봇의 slash()는 잎만 벱니다. " +
                "get_enemies()에는 대장만 나옵니다. e.left·e.right로 내려가세요.",
                new EnemySpec { type = EnemyType.Tree, health = 14, speed = .9f, damage = 6, attackInterval = 1.2f });
            Trees();
        }
        // The tree legion's two prefabs again, e.g. after tree_nature.py wrote new models:
        //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.SupportEnemies.Trees -quit
        // Bar heights in tree_nature.py's design units: over the root's sprout, just over a node's ball.
        public static void Trees()
        {
            var tree = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{Folder}/TreeLegion.asset");
            tree.prefab = TreeModel("TreeLegion", 1.62f, true); tree.nodePrefab = TreeModel("TreeLegionNode", .38f, false);
            EditorUtility.SetDirty(tree);
            AssetDatabase.SaveAssets();
        }
        // Enemy.prefab with its Model swapped for the tree model, DefenseTreeView.Unit to a design unit, its face forward; one
        // palette material, the monsters' toon (a copy of Monster.mat: cel bands, thin smooth-normal outline); the health bar at
        // barHeight. The root carries its DefenseTreeView with the tanker's footfall dust for its stone dust.
        static DefenseActorView TreeModel(string name, float barHeight, bool root)
        {
            const string models = "Assets/!_Project/Defense/Models/TreeLegion";
            // The palette is 4x4 cells the UVs sit in: no filtering, mipmaps or compression to blend them.
            var palette = (TextureImporter)AssetImporter.GetAtPath($"{models}/TreePalette.png");
            if (palette.filterMode != FilterMode.Point)
            {
                palette.filterMode = FilterMode.Point; palette.mipmapEnabled = false; palette.textureCompression = TextureImporterCompression.Uncompressed;
                palette.SaveAndReimport();
            }
            var toon = AssetDatabase.LoadAssetAtPath<Material>("Assets/!_Project/Resources/Models/CharacterAnimation/Materials/Monster.mat");
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{models}/TreeLegion.mat");
            if (!material) { material = new Material(toon); AssetDatabase.CreateAsset(material, $"{models}/TreeLegion.mat"); }
            else if (material.shader != toon.shader) EditorUtility.CopySerialized(toon, material); // the old URP Lit one
            material.name = "TreeLegion";
            var colours = AssetDatabase.LoadAssetAtPath<Texture2D>($"{models}/TreePalette.png");
            material.SetTexture("_BaseMap", colours); material.SetTexture("_MainTex", colours); material.SetColor("_BaseColor", Color.white);
            material.SetColor("_AccentColor", new Color32(0x86, 0xd6, 0x5f, 255)); // rim light in the sprout's green
            material.SetFloat("_TextureSaturation", 1);
            material.SetFloat("_OutlineWidth", 1.8f); material.SetFloat("_OutlineUseSmoothNormals", 1); // as the monsters (CharacterOutlineImporter)
            EditorUtility.SetDirty(material);
            var prefab = PrefabUtility.LoadPrefabContents("Assets/!_Project/Defense/Prefabs/Enemy.prefab");
            try
            {
                Object.DestroyImmediate(prefab.transform.Find("Model").gameObject);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{models}/{name}.fbx"), prefab.transform);
                model.name = "Model";
                model.transform.localScale = Vector3.one * DefenseTreeView.Unit;
                foreach (var r in model.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
                // The face (the eyes' palette cell, 5) looks along the prefab's forward, the way the view turns it to walk.
                var eyes = model.GetComponentsInChildren<MeshFilter>().SelectMany(f =>
                {
                    var mesh = f.sharedMesh; var uv = mesh.uv; var at = mesh.vertices;
                    return Enumerable.Range(0, at.Length).Where(i => Vector2.Distance(uv[i], new Vector2(.375f, .375f)) < .01f)
                        .Select(i => prefab.transform.InverseTransformPoint(f.transform.TransformPoint(at[i])));
                }).ToArray();
                if (eyes.Length > 0 && eyes.Average(p => p.z) < 0) model.transform.localRotation = Quaternion.Euler(0, 180, 0) * model.transform.localRotation;
                var view = prefab.GetComponent<DefenseActorView>();
                var fields = new SerializedObject(view);
                fields.FindProperty("body").objectReferenceValue = model.GetComponentsInChildren<Renderer>().OrderByDescending(r => r.bounds.size.sqrMagnitude).First();
                fields.ApplyModifiedPropertiesWithoutUndo();
                var bar = (Transform)fields.FindProperty("healthRoot").objectReferenceValue;
                bar.localPosition = new Vector3(0, barHeight * DefenseTreeView.Unit, 0);
                ((Transform)fields.FindProperty("head").objectReferenceValue).localPosition = new Vector3(0, barHeight * DefenseTreeView.Unit * .8f, 0);
                if (root)
                {
                    var look = prefab.GetComponent<DefenseTreeView>(); if (!look) look = prefab.AddComponent<DefenseTreeView>();
                    var tree = new SerializedObject(look);
                    tree.FindProperty("dust").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ParticleSystem>("Assets/!_Project/Defense/Effects/TankerDust/TankerDust1_Kenney.prefab");
                    tree.ApplyModifiedPropertiesWithoutUndo();
                }
                var size = model.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).size;
                Debug.Log($"[SupportEnemies] {name}: {model.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3)} triangles, " +
                          $"eyes at z {(eyes.Length > 0 ? eyes.Average(p => p.z) : float.NaN):0.00} (model turned {model.transform.localEulerAngles}), {size} world units");
                return PrefabUtility.SaveAsPrefabAsset(prefab, $"Assets/!_Project/Defense/Prefabs/{name}.prefab").GetComponent<DefenseActorView>();
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
        static void Make(string file, string name, string description, EnemySpec stats)
        {
            string path = $"{Folder}/{file}.asset";
            if (!AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path) && !AssetDatabase.CopyAsset($"{Folder}/Enemy.asset", path))
                throw new System.InvalidOperationException(path + " 복사 실패");
            var enemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            enemy.displayName = name; enemy.description = description; enemy.stats = stats;
            EditorUtility.SetDirty(enemy);
            Debug.Log("[SupportEnemies] " + path);
        }
    }
}
