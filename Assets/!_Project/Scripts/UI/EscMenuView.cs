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
    // under it moving up by its slot and the card shrinking by it, each an offset from where the prefab puts it.
    public sealed class EscMenuView : MonoBehaviour
    {
        [SerializeField, Tooltip("The shade and card, shown while the menu is open")] GameObject menu;
        [SerializeField] RectTransform card;
        [SerializeField] TMP_Text title;
        [SerializeField, Tooltip("Title while the game waits behind the menu (the battle)")] string pausedTitle = "일시정지";
        [SerializeField, Tooltip("Title elsewhere")] string menuTitle = "메뉴";
        [SerializeField] Button resume, stageSelect, toTitle, quit;
        [SerializeField] Slider sound, voice;
        [SerializeField] TMP_Text soundPercent, voicePercent;
        [SerializeField, Tooltip("끔, 2x, 4x: GraphicsOptions.MsaaLevels in order")] Button[] msaa = Array.Empty<Button>();
        [SerializeField, Tooltip("Fill of the anti-aliasing level in use; the others keep the colour the prefab gives them")] Color msaaChosen = new Color(1f, .8f, .42f);
        [SerializeField, Tooltip("Battle note: leaving mid-stage loses it")] GameObject note;
        [SerializeField, Tooltip("이 웨이브 다시하기: shown while the battle can start its wave over (the controller asks)")] Button retryWave;
        [SerializeField, Tooltip("The i beside 안티에일리어싱, and the note it shows while pointed at or until clicked again")] Button msaaInfo;
        [SerializeField] GameObject msaaTip;

        public event Action Resumed, StageSelectChosen, TitleChosen, QuitChosen, SoundReleased, RetryWaveChosen; // SoundReleased: the 전체 음량 slider let go
        public event Action<float> SoundChanged, VoiceChanged;
        public event Action<int> MsaaChosen; // index into msaa

        public bool IsOpen => menu && menu.activeSelf;
        public int MsaaCount => msaa.Length;

        Color[] msaaPlain;
        RectTransform[] rows; Vector2[] rowPositions; Vector2 cardSize;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (resume) resume.onClick.AddListener(() => Resumed?.Invoke());
            if (stageSelect) stageSelect.onClick.AddListener(() => StageSelectChosen?.Invoke());
            if (toTitle) toTitle.onClick.AddListener(() => TitleChosen?.Invoke());
            if (quit) quit.onClick.AddListener(() => QuitChosen?.Invoke());
            if (retryWave) retryWave.onClick.AddListener(() => RetryWaveChosen?.Invoke());
            // What anti-aliasing is (2026-12-02): the note shows while the i is pointed at, and a click keeps it up until clicked again.
            if (msaaInfo && msaaTip)
            {
                msaaTip.SetActive(false);
                msaaInfo.onClick.AddListener(() => { tipPinned = !tipPinned; msaaTip.SetActive(tipPinned); });
                var info = msaaInfo.gameObject.AddComponent<EventTrigger>();
                var over = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter }; over.callback.AddListener(_ => msaaTip.SetActive(true));
                var off = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit }; off.callback.AddListener(_ => msaaTip.SetActive(tipPinned));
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
            // The title buttons' hover sound, heard though the menu silences the rest.
            foreach (var b in new[] { resume, retryWave, stageSelect, toTitle, quit }.Concat(msaa).Where(b => b))
            {
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => { if (b.IsInteractable()) UISound.Play("hover", .6f, true); });
                b.gameObject.AddComponent<EventTrigger>().triggers.Add(enter);
            }
            if (card)
            {
                rows = card.Cast<Transform>().OfType<RectTransform>().ToArray();
                rowPositions = rows.Select(r => r.anchoredPosition).ToArray();
                cardSize = card.sizeDelta;
            }
        }

        public void Show(bool open, bool paused)
        {
            Ready();
            if (title) title.text = paused ? pausedTitle : menuTitle;
            if (menu) menu.SetActive(open); // its own canvas (sorting order 90) draws it over the scene's other UI
            if (msaaTip && !open) { tipPinned = false; msaaTip.SetActive(false); }
        }
        bool tipPinned;
        // 이 웨이브 다시하기's row, closing up when it is off (CloseUp).
        public void ShowRetry(bool shown)
        {
            Ready();
            if (!retryWave || retryWave.gameObject.activeSelf == shown) return;
            retryWave.gameObject.SetActive(shown);
            CloseUp();
        }
        // The scene's own rows; the note goes with 스테이지 선택 (it is about leaving a stage).
        public void ShowRows(bool stageSelectRow, bool titleRow, bool quitRow)
        {
            Ready();
            if (stageSelect) stageSelect.gameObject.SetActive(stageSelectRow);
            if (toTitle) toTitle.gameObject.SetActive(titleRow);
            if (quit) quit.gameObject.SetActive(quitRow);
            if (note) note.SetActive(stageSelectRow);
            CloseUp();
        }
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
        static void ShowPercent(TMP_Text label, float value) { if (label) label.text = Mathf.RoundToInt(value * 100) + "%"; }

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
