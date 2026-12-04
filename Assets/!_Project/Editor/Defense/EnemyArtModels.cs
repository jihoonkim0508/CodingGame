using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The teammate's enemy robots (에너미 아트 전달 2026-12-02: Resources/Models/CasualEnemyRobots and QueueEnemy) on the enemy
    // prefabs: 일반병 Enemy -> EnemyBasic, 탱커병 Heavy -> EnemyTank, 속도병 Runner -> EnemyFast (a wheeled bike since the
    // 2026-12-03 delivery, at the same package unit: as tall as the old fast robot, 1.90 long), 큐 지네 QueueCentipede ->
    // EnemyQueue (each segment's view shows one car of it, DefenseActorView.ShowCar). The robots keep the package's sizes to
    // each other (tank 1.3, fast 0.8 of the basic), the basic as tall as the monster it replaces; a queue car is as long as the
    // simulation's gap between segments. Each walk plays at the enemy's speed through walkSpeed (DefenseActorView's Walking /
    // WalkSpeed). Then the tanker's dust goes on the new feet and the next-wave cards are photographed again (needs a GPU):
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.EnemyArtModels.Apply -quit
    public static class EnemyArtModels
    {
        const string Prefabs = "Assets/!_Project/Defense/Prefabs/", Art = "Assets/!_Project/Resources/Models/";
        static readonly (string prefab, string model)[] Robots =
        {
            ("Enemy", "CasualEnemyRobots/Prefabs/EnemyBasic"), ("Heavy", "CasualEnemyRobots/Prefabs/EnemyTank"), ("Runner", "CasualEnemyRobots/Prefabs/EnemyFast"),
        };
        const float BasicHeight = 1.43503f; // the package's basic robot (README); world units per package unit = old height / this

        public static void Apply()
        {
            float unit = Height(Prefabs + "Enemy.prefab") / BasicHeight;
            Debug.Log($"[EnemyArtModels] one package unit = {unit:0.000} world units");
            foreach (var (prefab, model) in Robots) Fit(prefab, model, unit);
            FitQueue();
            FitBoss();
            TankerDustEffects.Attach(); // on the tank's Foot_L / Foot_R
            AssetDatabase.SaveAssets();
            RobotIcons.Build();
        }

        // How tall the prefab's model stands in the world.
        static float Height(string path)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path).transform;
            var renderer = root.Find("Model").GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.gameObject.activeSelf);
            return MonsterModels.LocalBounds(root, renderer).max.y * root.lossyScale.y;
        }

        static GameObject Replace(GameObject root, string model, float worldScale)
        {
            var old = root.transform.Find("Model"); if (old) Object.DestroyImmediate(old.gameObject);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Art + model + ".prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero; instance.transform.localRotation = Quaternion.identity; // front +Z, as the view walks
            instance.transform.localScale = Vector3.one * (worldScale / root.transform.lossyScale.y);
            var animator = instance.GetComponent<Animator>();
            animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return instance;
        }

        static void Save(GameObject root, string path, Renderer body, float tall, float walkSpeed)
        {
            root.transform.Find("Health").localPosition = Vector3.up * (tall + .1f); // the view lifts it HealthLift more
            var view = new SerializedObject(root.GetComponent<DefenseActorView>());
            view.FindProperty("body").objectReferenceValue = body;
            view.FindProperty("hover").objectReferenceValue = null;
            view.FindProperty("thrusters").arraySize = 0;
            view.FindProperty("walkSpeed").floatValue = walkSpeed;
            view.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"[EnemyArtModels] {path}: {tall * root.transform.lossyScale.y:0.00} world units tall, walk {walkSpeed * root.transform.lossyScale.z:0.00} world units/s at WalkSpeed 1");
        }

        static void Fit(string enemy, string model, float unit)
        {
            string path = Prefabs + enemy + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var instance = Replace(root, model, unit);
                // The robots' skin is "Body"; the fast bike (2026-12-03) has its one skin under its own name.
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
                var body = skins.FirstOrDefault(r => r.name == "Body") ?? skins.First();
                Save(root, path, body, MonsterModels.LocalBounds(root.transform, body).max.y, FootSpeed(model) * instance.transform.localScale.z);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // How fast a planted foot slides back in the walk clip (package units a second): the walk keeps it still on the ground
        // when it plays at enemy speed / this. The fast bike (2026-12-03) has wheels, not feet: its tyre's contact with the ground
        // slides back at the rear wheel's turn a second times its radius (the hub's rest height, the tyre on the ground).
        static float FootSpeed(string model)
        {
            var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art + model + ".prefab"));
            try
            {
                var clip = AnimationUtility.GetAnimationClips(copy).First(c => c.name.EndsWith("_Walk"));
                const int Steps = 240; float step = clip.length / Steps, slowest = 0, last = 0;
                var wheel = copy.GetComponentsInChildren<Transform>().FirstOrDefault(b => b.name == "Wheel_Rear");
                if (wheel)
                {
                    float radius = copy.transform.InverseTransformPoint(wheel.position).y, turned = 0;
                    clip.SampleAnimation(copy, 0); var was = wheel.localRotation;
                    for (int i = 1; i <= Steps; i++)
                    {
                        clip.SampleAnimation(copy, i * step);
                        turned += Quaternion.Angle(was, wheel.localRotation); was = wheel.localRotation;
                    }
                    return turned * Mathf.Deg2Rad * radius / clip.length;
                }
                var foot = copy.GetComponentsInChildren<Transform>().First(b => b.name == "Foot_L");
                for (int i = 0; i <= Steps; i++)
                {
                    clip.SampleAnimation(copy, i * step);
                    float z = copy.transform.InverseTransformPoint(foot.position).z;
                    if (i > 0) slowest = Mathf.Min(slowest, (z - last) / step);
                    last = z;
                }
                return -slowest;
            }
            finally { Object.DestroyImmediate(copy); }
        }

        // The boss (HeavyArmorBoss 2026-12-03, Resources/Models/HeavyArmorBoss): Boss.prefab, a copy of Enemy.prefab wearing
        // EnemyBoss as tall as the 탱커병 (the tallest old boss look, 2-7 and 3-4; DefenseBossAura grows it 1.65x in battle), its
        // walk at the enemy's speed. The look of every campaign boss (1-5 일반병, 2-7/3-4 탱커병, 4-5 반사형): the enemy's
        // bossPrefab, so a boss goes back to its own model by emptying it. Then its next-wave card and boss bar picture (GPU):
        //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.EnemyArtModels.ApplyBoss -quit
        const float BossHeight = 2.44f; // the package's boss (README)
        static readonly string[] Bosses = { "Enemy", "Heavy", "Reflector" };
        public static void ApplyBoss() { FitBoss(); AssetDatabase.SaveAssets(); RobotIcons.BuildBossIcons(); }
        static void FitBoss()
        {
            string path = Prefabs + "Boss.prefab";
            var boss = FitBossLook("Boss", "HeavyArmorBoss/Prefabs/EnemyBoss");
            foreach (var name in Bosses)
            {
                var enemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/!_Project/Defense/Data/" + name + ".asset");
                enemy.bossPrefab = boss; EditorUtility.SetDirty(enemy);
            }
            Debug.Log($"[EnemyArtModels] Boss.prefab: {Height(path):0.00} world units tall, the look of {string.Join(", ", Bosses)} as bosses");
            FitPod();
        }
        // A boss look: a copy of Enemy.prefab wearing model at the boss's size, its Head at the boss's chest.
        static DefenseActorView FitBossLook(string name, string model)
        {
            string path = Prefabs + name + ".prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(path)) AssetDatabase.CopyAsset(Prefabs + "Enemy.prefab", path);
            Fit(name, model, Height(Prefabs + "Heavy.prefab") / BossHeight);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // The reflector's hit-back line starts at Head: the boss's chest, as the basic robot's (.9 of its 1.83).
                root.transform.Find("Head").localPosition = Vector3.up * .5f * Height(path);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<DefenseActorView>(path);
        }

        // Stage 2's boss drops in as an armoured pod and opens into the boss (보스 2번 포드 변신형, BossTransformOnly 2026-12-05:
        // '2스보스 등장애니메이션으로 적용해'): BossPod.prefab wears EnemyBoss_TransformEntrance (the same boss after its SpawnTransform
        // clip, DefenseBossAura.Pod), the look of that stage's boss only (DefenseCampaignStage.bossPrefab); the boss's card picture
        // stays Boss.prefab's, the same boss. Without the GPU:
        //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.EnemyArtModels.ApplyPod -quit
        const int PodStage = 2;
        const string Campaign = "Assets/!_Project/Defense/Tutorial/Stage1/StageOneCampaign.asset";
        public static void ApplyPod() { FitPod(); AssetDatabase.SaveAssets(); }
        static void FitPod()
        {
            var pod = FitBossLook("BossPod", "HeavyArmorBoss/Prefabs/EnemyBoss_TransformEntrance");
            var campaign = AssetDatabase.LoadAssetAtPath<DefenseCampaignDefinition>(Campaign);
            campaign.stages[PodStage - 1].bossPrefab = pod; EditorUtility.SetDirty(campaign);
            Debug.Log($"[EnemyArtModels] BossPod.prefab: the look of stage {PodStage}'s boss");
        }

        // The queue: the old head/body/tail models out, the cargo train in, a car (1.10 package units, the follower's spacing)
        // as long as the simulation's gap between segments. Its wheels (radius .16, two turns a Move loop: QueueEnemyBuilder)
        // roll on the ground at WalkSpeed 1 at 0.16 * 4π / loop.
        static void FitQueue()
        {
            string path = Prefabs + "QueueCentipede.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = new SerializedObject(root.GetComponent<DefenseActorView>());
                var parts = view.FindProperty("parts");
                for (int i = 0; i < parts.arraySize; i++)
                {
                    var part = parts.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                    if (part) Object.DestroyImmediate(PrefabUtility.GetOutermostPrefabInstanceRoot(part) ?? part);
                }
                parts.arraySize = 0; view.ApplyModifiedPropertiesWithoutUndo();
                var instance = Replace(root, "QueueEnemy/Prefabs/EnemyQueue", DefenseSimulation.SegmentGap / 1.10f);
                var train = instance.GetComponent<CodingGame.Art.EnemyRobots.QueueEnemyVisual>();
                var body = train.modules[0].GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "Body");
                float tall = train.modules[0].GetComponentsInChildren<Renderer>().Max(r => MonsterModels.LocalBounds(root.transform, r).max.y);
                var move = AnimationUtility.GetAnimationClips(instance).First(c => c.name.EndsWith("_Move"));
                Save(root, path, body, tall, .16f * 4 * Mathf.PI / move.length * instance.transform.localScale.z);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
