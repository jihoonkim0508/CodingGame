using System.Collections;
using System.IO;
using System.Linq;
using CodingGame.StageMap;
using CodingGame.TitleScreen;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The coding-experience question after the title (TitleExperienceUI) and 1-1's first editor lines for a beginner and for
    // a player who has done block coding: Report/2026-12-03_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunExperience -logFile experience.log
    public static partial class ScreenTour
    {
        public static void RunExperience() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/experience", Experience()); }

        static IEnumerator Report(string name)
        {
            bool saved = false;
            Directory.CreateDirectory("Report");
            var host = EditorCapture.Screen(Path.Combine("Report", "2026-12-03_" + name + ".png"), () => saved = true);
            yield return Until(() => saved, 10);
            if (!saved) failed = true;
            if (host) Object.DestroyImmediate(host);
        }

        static IEnumerator Experience()
        {
            DevTest.PlayTitle();
            yield return Until(() => EditorApplication.isPlaying && !GameFlow.Loading, 60);
            yield return Seconds(9); // the intro, then the menu
            var menu = Object.FindFirstObjectByType<TitleMenuView>();
            var ask = Object.FindFirstObjectByType<TitleExperienceView>(FindObjectsInactive.Include);
            if (!menu || !ask || StageProgress.Experience != -1) { Debug.LogError("[Experience] no menu, no question, or an answer kept already"); failed = true; yield break; }
            menu.StartButton.onClick.Invoke();
            yield return Seconds(.6);
            if (!ask.IsShowing) { Debug.LogError("[Experience] 게임 시작 did not ask"); failed = true; yield break; }
            if (ask.Picked != -1 || ask.StartButton.interactable) { Debug.LogError("[Experience] a card is picked or 시작하기 is open before any click"); failed = true; }
            yield return Seconds(.3);
            yield return Report("코딩 경험 선택 - 처음 화면");
            // A card click only picks it; 시작하기 answers.
            ask.Level(1).onClick.Invoke();
            ask.BlockCoding.isOn = true;
            yield return Seconds(.3);
            if (ask.Picked != 1 || !ask.StartButton.interactable || !ask.IsShowing) { Debug.LogError("[Experience] the card click did not just pick level 1"); failed = true; }
            yield return Report("코딩 경험 선택 - 카드 고름");
            ask.StartButton.onClick.Invoke();
            yield return Until(() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == GameFlow.StageScene, 20);
            Debug.Log($"[Experience] answer kept: level {StageProgress.Experience}, block coding {StageProgress.BlockCoding}, now in {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            if (StageProgress.Experience != 1 || !StageProgress.BlockCoding) failed = true;

            // 1-1 just after 개발: the beginner's block line, then the tab line, which a block coder meets first.
            DevTest.PlayDefense(1, 1, true);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1.5);
            var steps = DevTest.TutorialSections(1);
            var lesson = DevTest.Battle.Tutorial.Sequences.First(s => s.sequenceId == "1-1");
            foreach (var (level, block) in new[] { (0, false), (0, true), (1, false), (2, false), (3, false) })
            {
                var shown = lesson.ForExperience(level, block, out _);
                Debug.Log($"[Experience] 1-1 at {level}{(block ? "+블록" : "")}: " + string.Join(" ", shown.steps.Select(s => s.stepId)));
                if (shown != lesson) Object.DestroyImmediate(shown);
            }
            foreach (var (id, name) in new[] { ("C02", "1-1 블록 설명 - 0단계에 보임"), ("C02a", "1-1 탭 설명 - 블록코딩 해봤어요면 개발 열자마자") })
            {
                DevTest.JumpTutorial(1, System.Array.FindIndex(steps, s => s.Split(' ')[0] == id));
                yield return Seconds(.3);
                LessonEditor(id);
                yield return Seconds(1.7);
                var talk = Object.FindFirstObjectByType<TutorialDialogueView>(); if (talk) talk.FinishTyping();
                yield return Seconds(.2);
                yield return Report(name);
            }
        }
    }
}
