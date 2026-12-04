using System;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    public enum TutorialEntryPhase { Preparation, Battle, Reward }
    public enum TutorialStepKind { Dialogue, ActionGuide }
    public enum TutorialDialoguePosition { [InspectorName("아래")] Bottom, [InspectorName("위")] Top }
    public enum TutorialCompletionMode { Unconfigured, TargetClick, DragDrop, ExternalSignal }

    [Serializable]
    public sealed class TutorialText
    {
        public string textId;
        [Tooltip("이 대화창의 발화자. '시스템'이면 경고 배너로 표시합니다.")] public string speaker;
        [TextArea(2, 8)] public string text;
        [Tooltip("이 대화창이 떠 있는 동안 테두리를 그릴 대상 키(대본의 '집중'). 클릭은 허용하지 않습니다.")]
        public string[] focusKeys = Array.Empty<string>();
        [Tooltip("이 대화창이 떠 있는 동안 빛나게 할 대상(하이라이트). 화면을 어둡게 하지 않습니다. 지금은 Robot.Range.N(사거리 원)만.")]
        public string[] highlightKeys = Array.Empty<string>();
        [Tooltip("이 개발 경험 단계부터 이 대사를 건너뜁니다(제목 뒤에 고른 단계, StageProgress.Experience). 1 변수·조건·반복을 앎, 2 기본 문법을 앎, 3 필요한 안내만 볼래, 4 언제나 보임.")]
        [Range(1, 4)] public int hiddenFromLevel = 3;
        [Tooltip("'블록코딩 해 봤어'를 고르면 건너뜁니다(블록 끌어 놓기·끼우기·팔레트 탭처럼 블록코딩 자체의 설명).")]
        public bool blockHowTo;
        public bool Hidden(int level, bool blockCoding) => level >= hiddenFromLevel || blockCoding && blockHowTo;
    }

    [Serializable]
    public sealed class TutorialStep
    {
        public string stepId;
        public TutorialStepKind kind;
        [Tooltip("이 단계의 대화창 위치. 클릭할 대상의 반대쪽을 선택하세요.")]
        public TutorialDialoguePosition dialoguePosition = TutorialDialoguePosition.Bottom;
        public TutorialText[] texts = Array.Empty<TutorialText>();
        public string[] targetKeys = Array.Empty<string>();
        [Tooltip("Darken everything outside the targets.")]
        public bool dim = true;
        [Tooltip("행동 단계라도 화면을 어둡게 하지 않습니다(대상 테두리·화살표만). 예: 코드를 다 만든 뒤 '닫기'를 누르는 단계.")]
        public bool undimmed;
        [Tooltip("Block clicks outside the targets (the dialogue stays usable).")]
        public bool blockInput = true;
        [Tooltip("Draw outlines around highlighted targets.")]
        public bool outline = true;
        [Tooltip("둥근 focus: 구멍 모서리를 둥글게 자릅니다. 끄면 각진 focus.")]
        public bool roundFocus;
        public TutorialCompletionMode completionMode;
        public bool IsRewardClaim => kind == TutorialStepKind.ActionGuide && targetKeys.Contains(TutorialKeys.ClaimRewards);
        public string completionSignal;
        [Tooltip("완료 시 필요한 슬롯 블록. 'Editor.Code.Arg.2.0:Variable'처럼 슬롯 키:블록 종류로 지정합니다.")]
        public string requiredSlotBlock;
        public string sourceKey, destinationKey;
        public bool pauseBattle = true, slowBattle, allowPreview;
        [Tooltip("이 단계가 숨어서 기다리는 동안, 길 위에 탱커 모습의 적만 남고 그 적이 로봇 사거리를 벗어난 지 2초(전투 시간)가 지나면 1배속에서 5배속까지 천천히 올려 기지에 빨리 닿게 합니다(1-1).")]
        public bool rushTank;
        [Min(0)] public float highlightPadding = 10;
        [Tooltip("이 신호가 올 때까지 단계를 숨기고 기다립니다(예: FirstKill, WaveCleared, EditorClosed). 비우면 바로 표시.")]
        public string trigger;
        [Tooltip("이 신호가 이번 웨이브에 이미 왔으면 단계를 건너뜁니다(예: Leak이면 '다 막았어' 대사를 건너뜀).")]
        public string skipIf;
        [Tooltip("ProgramMatches 판정용 정답 Python(함수 머리줄 제외). 줄 단위, 들여쓰기 무시.")]
        [TextArea(2, 6)] public string expectedCode;
        [Tooltip("화살표를 띄울 대상 키. 'a|b'면 앞에서부터 화면에 있는 것. 비우면 화살표 없음.")]
        public string pointerKey;
        [Tooltip("이 단계 시작 시 자동으로 선택할 코드 슬롯. 빈칸을 별도로 누르지 않아도 목록의 블록을 바로 넣을 수 있습니다.")]
        public string autoSelectSlot;
        [Tooltip("이 수업이 가르치는 정답 코드(검사용). 힌트 버튼의 코드는 GameData/Hint.md에서 옵니다.")]
        [TextArea(2, 6)] public string hintCode;
        [Tooltip("이 시간(초) 동안 완료하지 못하면 화살표를 띄웁니다. 0이면 바로.")]
        [Min(0)] public float pointerDelay;
        [Tooltip("단계 진입 시 코드 편집기를 닫습니다.")] public bool closeEditor;
        [Tooltip("단계 진입 시 robotIndex 로봇의 코드를 비웁니다(블록은 인벤토리로).")] public bool clearProgram;
        [Tooltip("단계 진입 시 편집기를 닫고 robotIndex 로봇의 편집기를 엽니다.")] public bool openEditor;
        [Tooltip("판정·코드 삭제·편집기 대상. 1-3에서는 0이 적 출현 지점에 가장 가까운 로봇, 다른 웨이브에서는 배치 순서입니다.")]
        [Min(0)] public int robotIndex;
        [Tooltip("2-3 조건문 소개용으로 반복 안에 적 찾기 한 줄을 준비합니다. 다른 로봇의 코드는 유지합니다.")]
        public bool prepareDistanceExample;
        [Tooltip("단계 진입 시 원거리 로봇을 입구 근처 길 옆에 세웁니다(1-3).")] public bool placeShooter;
        [Tooltip("단계 진입 시 근접 로봇을 길 옆에 세우고 while True: slash()를 줍니다. 이미 서 있으면 그대로 두고(2-8), robotIndex가 -1이면 한 대 더 세웁니다(2-3).")] public bool placeWarrior;
        [Tooltip("단계 진입 시 탱커 로봇을 길 위에 세웁니다(4-5). 이미 서 있으면 그대로 둡니다.")] public bool placeTank;
        public bool prepareBaselineExample;
        [Tooltip("단계 진입 시 이 웨이브의 준비 코드를 넣습니다(2-5, 2-6, 2-8). 비우면 넣지 않습니다.")] public string prepareExample;
        public bool restartPreview;
        [Tooltip("흑백 화면 가운데에 대화창을 크게 띄웁니다. 이어지는 단계도 켜 두면 가운데에 남고, 꺼진 단계로 넘어갈 때 원래 자리로 줄어들며 이동합니다.")] public bool introEntrance;
        [Tooltip("시스템 배너에 경고 카드 세 장을 함께 띄웁니다(1-1 A01).")] public bool alertCards;
        [Tooltip("끌어다 놓기 시연: '팔레트 키>놓을 키', 'a>b|c>d'면 앞에서부터 둘 다 화면에 있는 것. 반투명 블록이 반복해서 움직입니다.")]
        public string dragDemo;
        [Tooltip("0보다 크면 다음 버튼 없이, 글자가 다 나오고 이 시간(초) 뒤 저절로 다음 단계로 넘어갑니다.")] [Min(0)] public float autoAdvance;
        [Tooltip("행동을 기다리는 단계에서 다음 버튼을 누르면 강조(어둡게·테두리)를 걷습니다. 예: 직접 코드를 짜는 단계.")] public bool dismissable;
        [Tooltip("0보다 크면 행동이 일찍 와도 글자가 다 나오고 이 시간(초)이 지난 뒤에 다음 단계로 넘어갑니다(1-1 D06: 미리보기가 바로 적중해도 대사를 읽게).")]
        [Min(0)] public float holdSeconds;
        [Tooltip("trigger 신호가 온 뒤 이 시간(초)이 지나야 대사가 나옵니다(1-3 E03: 첫 베기를 눈으로 본 뒤 '베었다!').")]
        [Min(0)] public float triggerDelay;
    }

    [CreateAssetMenu(menuName = "CodingGame/Tutorial/Sequence")]
    public sealed class TutorialSequence : ScriptableObject
    {
        public string sequenceId;
        public bool enabled;
        [Min(1)] public int stage = 1, wave = 1;
        public TutorialEntryPhase entryPhase;
        public Sprite speakerPortrait;
        [Range(1f, 40f), Tooltip("초당 글자 수")]
        public float typeSpeed = 3f;
        public TutorialStep[] steps = Array.Empty<TutorialStep>();
        // Only lines until its first waiting step (no placing or coding asked): safe to replay over a wave that was retried
        // with its robots and code put back (the free-play waves 1-2, 1-4, 1-5; 1-1 and 1-3 guide placing and coding).
        public bool OnlyTalksBeforeBattle => steps.TakeWhile(s => string.IsNullOrEmpty(s.trigger)).All(s => s.kind == TutorialStepKind.Dialogue);

        // Experience skips explanations. Level 3 still gets the reward action when the battle reaches its reward phase.
        // The director handles the gameplay effects of omitted steps (robot placement and the tank's rush).
        public TutorialSequence ForExperience(int level, bool blockCoding, out TutorialStep[] dropped)
        {
            bool DropStep(TutorialStep step) => step.texts.All(t => t.Hidden(level, blockCoding)) && (level < 3 || !step.IsRewardClaim);
            dropped = steps.Where(DropStep).ToArray();
            if (dropped.Length == 0 && !steps.Any(s => s.texts.Any(t => t.Hidden(level, blockCoding)) || blockCoding && !string.IsNullOrEmpty(s.dragDemo)))
                return this;
            var copy = Instantiate(this);
            copy.name = name;
            copy.steps = copy.steps.Where(s => !DropStep(s)).ToArray();
            foreach (var step in copy.steps)
            {
                var texts = step.texts.Where(t => !t.Hidden(level, blockCoding)).ToArray();
                step.texts = texts.Length > 0 ? texts : step.texts.Take(1).ToArray();
                if (blockCoding) step.dragDemo = null;
            }
            return copy;
        }
    }
}
