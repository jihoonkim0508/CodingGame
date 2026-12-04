using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.StageMap
{
    public enum StageState { Locked, Available, Cleared }

    public static class StageProgress
    {
        // No save file (10차 110): clears and stars last while the game runs, and a new launch starts from stage 1.
        static readonly HashSet<int> cleared = new HashSet<int>();
        static readonly Dictionary<int, int> stars = new Dictionary<int, int>();
        static readonly HashSet<int> previewClears = new HashSet<int>();
        // Stage number the map handed to the Defense scene; 0 when Defense was opened directly.
        public static int SelectedStage;
        // The islands' names (the map's StageIslandView titles), for the battle HUD.
        // Island 4's title also picks which stage 4 island option the map shows (StageFourIsland, StageSelectionModels.StageFourTitles).
        static readonly string[] Titles = { "개발자의 작업실", "데이터 분기 구역", "자동화 생산 공장", "서버실" };
        public static string Title(int number) => number >= 1 && number <= Titles.Length ? Titles[number - 1] : "";
        // The player's coding experience, asked after the title (TitleExperienceUI) and kept with the progress: -1 not asked yet
        // (a new launch or a reset asks again), 0 코딩은 처음, 1 변수·조건문·반복문, 2 자료구조, 3 튜토리얼 필요 없어요 (the lessons off, DefenseBattle.MakeSetup);
        // BlockCoding: 블록코딩 해봤어요. The tutorial leaves out what they know (TutorialSequence.ForExperience).
        public static int Experience = -1;
        public static bool BlockCoding;
        public static void SetExperience(int level, bool blockCoding) { Experience = System.Math.Clamp(level, 0, 3); BlockCoding = blockCoding; }
        // The code editor's 힌트 once let through 디버's gate ("사고하는 과정이 중요해요!", its 보기 pressed) (2026-12-03, '힌트 버튼을
        // 클릭하면 … 처럼 나오는데 한 번 힌트를 누르면 그 후에는 저 창이 안 뜨게 해줘'): from then on 힌트 opens the hint itself
        // (DefenseCodeEditor). Unlike the clears it outlives a restart, in PlayerPrefs as the sound settings are; ResetAll and
        // DevTest.ResetSaveData (PlayerPrefs.DeleteAll) clear it, so a reset player meets the gate again.
        const string HintGateKey = "CodingGame.Hint.GatePassed";
        public static bool HintGatePassed
        {
            get => PlayerPrefs.GetInt(HintGateKey, 0) == 1;
            set
            {
                if (value == HintGatePassed) return;
                if (value) PlayerPrefs.SetInt(HintGateKey, 1); else PlayerPrefs.DeleteKey(HintGateKey);
                PlayerPrefs.Save();
            }
        }
        public static int PendingUnlock { get; private set; }
        public static int PendingPurification { get; private set; }

        public static int ConsumePendingPurification()
        {
            int stage=PendingPurification;PendingPurification=0;return stage;
        }

        public static int ConsumePendingUnlock()
        {
            int stage = PendingUnlock; PendingUnlock = 0; return stage;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            SelectedStage = 0;
            PendingUnlock = 0;
            PendingPurification = 0;
            previewClears.Clear();
            Experience = -1; BlockCoding = false;
            cleared.Clear();
            stars.Clear();
        }

        static bool IsCleared(int number) => previewClears.Contains(number) || cleared.Contains(number);

        // Developer previews unlock stages without counting as a real clear (no stars recorded).
        public static void MarkClearedForPreview(int number)
        {
            QueueForMap(number);
            previewClears.Add(number);
        }

        // A real clear always counts, also after a developer preview (the preview list only adds what the map shows).
        public static void MarkCleared(int number)
        {
            QueueForMap(number);
            cleared.Add(number);
        }

        // A first clear's purification and unlock wait for the map. The first one since the map last looked keeps its place: a
        // later clear before the map is back (a battle that ran on into the next stage) does not overwrite it.
        static void QueueForMap(int number)
        {
            if (IsCleared(number) || PendingPurification != 0) return;
            PendingPurification = number;
            if (GetState(number + 1) == StageState.Locked) PendingUnlock = number + 1;
        }

        // Best star result per stage (0: none yet). Developer previews record none.
        public static int BestStars(int number) => stars.TryGetValue(number, out int best) ? best : 0;
        public static void RecordStars(int number, int count)
        {
            if (count <= BestStars(number)) return;
            stars[number] = count;
        }

        public static void ResetAll()
        {
            previewClears.Clear();
            Experience = -1; BlockCoding = false;
            HintGatePassed = false;
            SelectedStage = 0;
            PendingUnlock = 0;
            PendingPurification = 0;
            cleared.Clear();
            stars.Clear();
        }

        public static StageState GetState(int number) =>
            IsCleared(number) ? StageState.Cleared :
            number == 1 || IsCleared(number - 1) ? StageState.Available : StageState.Locked;
    }
}
