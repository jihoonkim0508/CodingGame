using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.UI
{
    // The Esc menu's view (UI/Modules/EscMenuUI.prefab): a shade with a paper card of rows. It shows what its controller gives
    // it and raises an event per control; it holds no rules. Layout, colours, fonts and sprites are the prefab's, as authored.
    // The rows are the card's children: a row switched off (by its scene, ShowRows, or in the prefab) closes up, the rows
    // under it moving up by its slot and the card shrinking by it, each an offset from where the prefab puts it. The ✕ is no
    // row: anchored to the card's top-right corner, it keeps there as the card shrinks.
    public sealed class EscMenuView : MonoBehaviour
    {
        [SerializeField, Tooltip("The shade and card, shown while the menu is open")] GameObject menu;
        [SerializeField] RectTransform card;
        [SerializeField] TMP_Text title;
        [SerializeField, Tooltip("Title while the game waits behind the menu (the battle)")] string pausedTitle = "설정";
        [SerializeField, Tooltip("Title elsewhere")] string menuTitle = "메뉴";
        // ✕ in the card's top-right corner, on the title's line (2026-12-04, '계속하기 버튼 지우고 우측 상단에 X 버튼 만들어줘'):
        // closes the menu and the game goes on, as 계속하기 under the title did; Esc still does the same (the scene's Toggle).
        [SerializeField, Tooltip("✕ at the card's top-right corner: closes the menu (계속하기 until 2026-12-04)")] Button close;
        [SerializeField] Button stageSelect, toTitle, quit;
        [SerializeField, Tooltip("레벨 재선택: the coding-experience question again (the battle and the map)")] Button levelSelect;
        // The topmost shown of 스테이지 선택 and 타이틀로 is filled yellow, as 계속하기 was (2026-12-04, the older menu's look):
        // the battle's 스테이지 선택, the map's 타이틀로. 게임 종료 stays red.
        [SerializeField, Tooltip("Fill of the topmost shown of 스테이지 선택 and 타이틀로 (계속하기's yellow); the other keeps the colour the prefab gives it")] Color primary = new Color(.9372549f, .79607844f, .5176471f);
        [SerializeField] Slider sound, voice;
        [SerializeField] TMP_Text soundPercent, voicePercent;
        [SerializeField, Tooltip("끔, 2x, 4x: GraphicsOptions.MsaaLevels in order")] Button[] msaa = Array.Empty<Button>();
        [SerializeField, Tooltip("Fill of the anti-aliasing level in use; the others keep the colour the prefab gives them")] Color msaaChosen = new Color(1f, .8f, .42f);
        [SerializeField, Tooltip("데미지 이펙트: 켬, 끔")] Button[] damage = Array.Empty<Button>();
        [SerializeField, Tooltip("Battle note: leaving mid-stage loses it")] GameObject note;
        [SerializeField, Tooltip("The i beside 안티에일리어싱 (a picture, not a button), and the note it shows while pointed at")] Graphic msaaInfo;
        [SerializeField] GameObject msaaTip;

        public event Action Resumed, StageSelectChosen, TitleChosen, QuitChosen, LevelSelectChosen, SoundReleased; // SoundReleased: the 전체 음량 slider let go
        public event Action<float> SoundChanged, VoiceChanged;
        public event Action<int> MsaaChosen; // index into msaa
        public event Action<bool> DamageChosen; // 켬 (true) or 끔

        public bool IsOpen => menu && menu.activeSelf;

        Color[] msaaPlain, damagePlain;
        Button[] tops; Color[] topsPlain; // 스테이지 선택 and 타이틀로, and the fill the prefab gives each
        RectTransform[] rows; Vector2[] rowPositions; Vector2 cardSize;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => Resumed?.Invoke());
            if (stageSelect) stageSelect.onClick.AddListener(() => StageSelectChosen?.Invoke());
            if (toTitle) toTitle.onClick.AddListener(() => TitleChosen?.Invoke());
            if (quit) quit.onClick.AddListener(() => QuitChosen?.Invoke());
            if (levelSelect) levelSelect.onClick.AddListener(() => LevelSelectChosen?.Invoke());
            // What anti-aliasing is (2026-12-02): the note shows only while the i is pointed at (2026-12-03: '마우스 커서가 위로
            // 올려져 있을 때만 ... 클릭 기능을 없애줘').
            if (msaaInfo && msaaTip)
            {
                msaaTip.SetActive(false);
                msaaInfo.raycastTarget = true;
                var info = msaaInfo.gameObject.AddComponent<EventTrigger>();
                var over = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter }; over.callback.AddListener(_ => msaaTip.SetActive(true));
                var off = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit }; off.callback.AddListener(_ => msaaTip.SetActive(false));
                info.triggers.Add(over); info.triggers.Add(off);
            }
            if (sound) sound.onValueChanged.AddListener(v => { ShowPercent(soundPercent, v); SoundChanged?.Invoke(v); });
            if (voice) voice.onValueChanged.AddListener(v => { ShowPercent(voicePercent, v); VoiceChanged?.Invoke(v); });
            if (sound)
            {
                var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                up.callback.AddListener(_ => SoundReleased?.Invoke());
                sound.gameObject.AddComponent<EventTrigger>().triggers.Add(up);
            }
            for (int i = 0; i < msaa.Length; i++) { int index = i; if (msaa[i]) msaa[i].onClick.AddListener(() => MsaaChosen?.Invoke(index)); }
            msaaPlain = msaa.Select(b => b && b.targetGraphic ? b.targetGraphic.color : Color.white).ToArray();
            for (int i = 0; i < damage.Length; i++) { bool on = i == 0; if (damage[i]) damage[i].onClick.AddListener(() => DamageChosen?.Invoke(on)); }
            damagePlain = damage.Select(b => b && b.targetGraphic ? b.targetGraphic.color : Color.white).ToArray();
            tops = new[] { stageSelect, toTitle };
            topsPlain = tops.Select(b => b && b.targetGraphic ? b.targetGraphic.color : Color.white).ToArray();
            // The title buttons' hover sound, heard though the menu silences the rest.
            foreach (var b in new[] { close, stageSelect, toTitle, quit, levelSelect }.Concat(msaa).Concat(damage).Where(b => b))
            {
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => { if (b.IsInteractable()) UISound.Play("hover", .6f, true); });
                b.gameObject.AddComponent<EventTrigger>().triggers.Add(enter);
            }
            if (card)
            {
                rows = card.Cast<Transform>().OfType<RectTransform>().Where(r => !close || r != close.transform).ToArray();
                rowPositions = rows.Select(r => r.anchoredPosition).ToArray();
                cardSize = card.sizeDelta;
            }
        }

        public void Show(bool open, bool paused)
        {
            Ready();
            if (title) title.text = paused ? pausedTitle : menuTitle;
            if (menu) menu.SetActive(open); // its own canvas (sorting order 90) draws it over the scene's other UI
            if (msaaTip && !open) msaaTip.SetActive(false);
        }
        // The scene's own rows; the note goes with 스테이지 선택 (it is about leaving a stage).
        public void ShowRows(bool stageSelectRow, bool titleRow, bool quitRow, bool levelRow = false)
        {
            Ready();
            if (levelSelect) levelSelect.gameObject.SetActive(levelRow);
            if (stageSelect) stageSelect.gameObject.SetActive(stageSelectRow);
            if (toTitle) toTitle.gameObject.SetActive(titleRow);
            if (quit) quit.gameObject.SetActive(quitRow);
            if (note) note.SetActive(stageSelectRow);
            // The first of them still on gets primary (the button's colour tint multiplies it, as with msaaChosen).
            int top = Array.FindIndex(tops, b => b && b.gameObject.activeSelf);
            for (int i = 0; i < tops.Length; i++) if (tops[i] && tops[i].targetGraphic) tops[i].targetGraphic.color = i == top ? primary : topsPlain[i];
            CloseUp();
        }
        // The card hides while the question asked by 레벨 재선택 is up over it.
        public void ShowCard(bool shown) { if (card) card.gameObject.SetActive(shown); }
        public void ShowVolumes(float soundValue, float voiceValue)
        {
            Ready();
            if (sound) { sound.SetValueWithoutNotify(soundValue); ShowPercent(soundPercent, soundValue); }
            if (voice) { voice.SetValueWithoutNotify(voiceValue); ShowPercent(voicePercent, voiceValue); }
        }
        public void ShowMsaa(int chosen)
        {
            Ready();
            for (int i = 0; i < msaa.Length; i++) if (msaa[i] && msaa[i].targetGraphic) msaa[i].targetGraphic.color = i == chosen ? msaaChosen : msaaPlain[i];
        }
        public void ShowDamage(bool on)
        {
            Ready();
            for (int i = 0; i < damage.Length; i++) if (damage[i] && damage[i].targetGraphic) damage[i].targetGraphic.color = (i == 0) == on ? msaaChosen : damagePlain[i];
        }
        static void ShowPercent(TMP_Text label, float value) { if (label) label.text = Mathf.RoundToInt(value * 100) + "%"; }

        // A volume slider clicked or dragged stays selected (the EventSystem's selection, its Selected tint) until a click
        // elsewhere clears it; meanwhile Left/Right move it 1% a press, held keys repeating (2026-12-05: '방향키로 1%씩 이동').
        // The UI's own navigation is off while one is selected, so the arrows neither step it 20% (Slider.OnMove) nor move
        // the selection; the battle camera reads no keys while the menu is open (DefenseBattle.CameraInput).
        public const float KeyStep = .01f, RepeatDelay = .4f, RepeatEvery = .04f;
        public Slider SelectedSlider => IsOpen && EventSystem.current && EventSystem.current.currentSelectedGameObject is GameObject picked && picked
            ? sound && picked == sound.gameObject ? sound : voice && picked == voice.gameObject ? voice : null : null;
        bool navigationHeld, navigationWas; int heldDir; float nextRepeat;
        void Update()
        {
            var slider = SelectedSlider; var events = EventSystem.current;
            if (slider != null != navigationHeld && events)
            {
                if (slider != null) { navigationWas = events.sendNavigationEvents; events.sendNavigationEvents = false; }
                else events.sendNavigationEvents = navigationWas;
                navigationHeld = slider != null;
            }
            var keys = UnityEngine.InputSystem.Keyboard.current;
            int dir = slider == null || keys == null ? 0 : (keys.rightArrowKey.isPressed ? 1 : 0) - (keys.leftArrowKey.isPressed ? 1 : 0);
            if (dir == 0) { heldDir = 0; return; }
            if (dir == heldDir && Time.unscaledTime < nextRepeat) return;
            nextRepeat = Time.unscaledTime + (dir == heldDir ? RepeatEvery : RepeatDelay); heldDir = dir;
            Step(slider, dir);
        }
        // One key step: the value to the next whole percent that way (a dragged 37.4% goes to 38% or 37%).
        public static void Step(Slider slider, int dir) =>
            slider.value = Mathf.Clamp((dir > 0 ? Mathf.Floor(slider.value * 100 + .001f) + 1 : Mathf.Ceil(slider.value * 100 - .001f) - 1) / 100, slider.minValue, slider.maxValue);
        void OnDisable() { if (navigationHeld && EventSystem.current) EventSystem.current.sendNavigationEvents = navigationWas; navigationHeld = false; }

        // Top to bottom by where the prefab puts them; each row's slot is the distance from the row above it.
        void CloseUp()
        {
            if (rows == null || rows.Length == 0) return;
            var order = Enumerable.Range(0, rows.Length).OrderByDescending(i => rowPositions[i].y).ToArray();
            var lift = new float[rows.Length]; float closed = 0;
            for (int k = 0; k < order.Length; k++)
            {
                int i = order[k];
                lift[i] = closed;
                if (!rows[i].gameObject.activeSelf && k > 0) closed += rowPositions[order[k - 1]].y - rowPositions[i].y;
            }
            card.sizeDelta = cardSize - new Vector2(0, closed);
            for (int i = 0; i < rows.Length; i++) rows[i].anchoredPosition = rowPositions[i] + new Vector2(0, lift[i] - closed / 2);
        }
    }
}
