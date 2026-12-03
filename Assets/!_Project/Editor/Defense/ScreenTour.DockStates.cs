using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The robot dock in each of its states (2-1: nothing chosen, its strip clicked while preparing (it stays up, 2026-12-03),
    // 전투 시작 with no robot, placing, cancelled, placed, moving, move cancelled, at the robot limit, in battle; 1-1's lesson),
    // the screen's bottom 300 rows. The dock's rect, open or closed, and the battle's status logged as "[Dock]".
    // Report/2026-12-02_로봇 편성 패널 글자 없앰 - 전|후 NN 상태.png ("전" while DeckView still has its notice line). Batchmode
    // without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunDockStates -logFile dock.log
    public static partial class ScreenTour
    {
        public static void RunDockStates() => Start("TestResults/Editor/dock", DockStates());

        static IEnumerator DockStates()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 620) });

            yield return Ready(2, 1);
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            int melee = Enumerable.Range(0, Rules.RoleCount).First(i => battle.DefinitionRole(i) == RobotRole.Melee);
            var stats = battle.RobotDefinition(melee).stats;
            void Cancel() => typeof(DefenseBattle).GetMethod("CancelPlacement", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(battle, null);
            System.Numerics.Vector2[] Spots() => (from along in new[] { .3f, .55f, .8f, .42f, .65f, .2f, .9f } from side in Enumerable.Range(8, 16) from sign in new[] { -1, 1 }
                                                  select Beside(road, along, side * .25f * sign)).Where(s => sim.PlacementError(stats, s) == null).ToArray();
            yield return DockShot("01 아무것도 안 고름");
            // The header strip clicked before 전투 시작 (2026-12-03, '전투시작 전에 하단 바가 내려가지 않게'): the dock stays up.
            var strip = Object.FindFirstObjectByType<DefensePlacementDock>().transform.Find("Dock handle");
            if (strip) UnityEngine.EventSystems.ExecuteEvents.Execute(strip.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            yield return DockShot("01b 준비 중 띠 누름");
            battle.RequestStartBattle();
            yield return DockShot("02 로봇 없이 전투 시작 누름");
            Object.FindFirstObjectByType<DefensePlayerHUD>().CloseConfirm(); // its warning (robots left) answered 취소
            if (sim.RobotAvailable(RobotRole.Melee) < 1) sim.GrantRobot(RobotRole.Melee, 1);
            battle.ChooseRobot(melee);
            yield return DockShot("03 배치 중");
            Cancel();
            yield return DockShot("04 배치 취소");
            var spot = Spots()[0];
            battle.ChooseRobot(melee); battle.PlaceRobot(melee, new Vector3(spot.X, 0, spot.Y));
            yield return DockShot("05 배치 완료");
            battle.MoveSelected();
            yield return DockShot("06 이동 중");
            Cancel();
            yield return DockShot("07 이동 취소");
            for (int guard = 0; sim.Robots.Count < sim.Setup.RobotLimit && guard < 12; guard++)
            {
                if (sim.RobotAvailable(RobotRole.Melee) < 1) sim.GrantRobot(RobotRole.Melee, 1);
                spot = Spots()[0];
                battle.ChooseRobot(melee); battle.PlaceRobot(melee, new Vector3(spot.X, 0, spot.Y));
            }
            if (sim.RobotAvailable(RobotRole.Melee) < 1) sim.GrantRobot(RobotRole.Melee, 1);
            battle.SelectRobot(0); battle.ChooseRobot(melee);
            yield return DockShot("08 설치 한도에서 로봇 고름");
            // The wheel's furthest view (DefenseSelectionCamera.MaxDistance), the whole frame.
            PlayerCamera.ZoomAt(new Vector2(Screen.width / 2f, Screen.height / 2f), DefenseSelectionCamera.MaxDistance / Mathf.Max(.01f, PlayerCamera.Zoom));
            yield return Seconds(1);
            yield return Shot("zoom");
            File.Copy(Path.Combine(folder, $"{shot:00}_zoom.png"), "Report/2026-12-02_맵 최대 축소 (기본 화면의 1.5배 거리).png", true);
            PlayerCamera.ZoomAt(new Vector2(Screen.width / 2f, Screen.height / 2f), 1 / Mathf.Max(.01f, PlayerCamera.Zoom));
            battle.StartBattle();
            yield return Seconds(1);
            yield return DockShot("09 전투 중");
            Object.FindFirstObjectByType<DefensePlacementDock>().Toggle(); // the header strip's click
            yield return DockShot("09b 전투 중 띠 눌러 열기");

            // A lesson: 1-1 with its tutorial, as the player first meets the dock.
            DevTest.PlayDefense(1, 1, true);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(6);
            yield return DockShot("10 수업 1-1");

            ShaderUtil.allowAsyncCompilation = async;
            if (settings) InputSystem.settings = settings;
            DefenseSelectionCamera.InputLocked = false;
        }

        static IEnumerator DockShot(string state)
        {
            yield return Seconds(.8);
            var dock = Object.FindFirstObjectByType<DefensePlacementDock>();
            string phase = typeof(DeckView).GetField("notice", BindingFlags.NonPublic | BindingFlags.Instance) != null ? "전" : "후";
            Debug.Log($"[Dock] {phase} {state}: dock {(dock ? R((RectTransform)dock.transform) + (dock.IsOpen ? " open" : " closed") + (dock.Collapsible ? "" : " held up") : "-")}, status \"{DevTest.Battle.StatusMessage}\"");
            yield return Shot("dock");
            string full = Path.Combine(folder, $"{shot:00}_dock.png");
            if (!File.Exists(full)) yield break;
            var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(full));
            var crop = new Texture2D(image.width, 300, TextureFormat.RGB24, false);
            crop.SetPixels(image.GetPixels(0, 0, image.width, 300)); crop.Apply();
            Directory.CreateDirectory("Report");
            File.WriteAllBytes(Path.Combine("Report", $"2026-12-02_로봇 편성 패널 글자 없앰 - {phase} {state}.png"), crop.EncodeToPNG());
            Object.DestroyImmediate(image); Object.DestroyImmediate(crop);
        }
    }
}
