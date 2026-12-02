using System;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The code editor's view (UI/Modules/CodeEditorUI.prefab, under the scene's CodeEditorCanvas, scaled from 1600×900): the
    // editor window (RobotCodeEditor) with the block coding panel, its title, 닫기, 비우기, the
    // tutorial's hint button and popup (a picture of its blocks, or its code as coloured Python text, under a title in a sky
    // frame) and the robot stats card. It shows what its controller (DefenseCodeEditor) gives it and raises the buttons'
    // clicks; layout, colours, fonts and sprites are the prefab's (the hint popup takes its picture's or its text's size).
    public sealed class CodeEditorView : MonoBehaviour
    {
        [SerializeField, Tooltip("The editor window, shown while a robot's code (or the team board) is open")] GameObject window;
        [SerializeField] CommandCodingPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField, Tooltip("닫기, 비우기 and the tutorial's hint")] Button close, clear, hint;
        [SerializeField] GameObject hintPopup;
        [SerializeField, Tooltip("The hint's code as coloured Python text (rich text on)")] TMP_Text hintText;
        [SerializeField, Tooltip("Shown instead of the text when the hint's code has a picture for the tab (TutorialHintPictures)")] Image hintPicture;
        [SerializeField] TMP_Text hintTitle;
        [SerializeField, Tooltip("Room around the picture or text, and the title's height above it")] float hintPad = 12, hintTitleHeight = 38;
        [SerializeField, Tooltip("The largest the picture (captured at 1080p) or text is drawn")] Vector2 hintMax = new Vector2(760, 640);
        [SerializeField] DefenseRobotStatsCard statsCard;

        public event Action CloseClicked, ClearClicked, HintClicked;
        public CommandCodingPanel Panel => panel;
        public bool IsOpen => window && window.activeSelf;
        public bool HintOpen => hintPopup && hintPopup.activeSelf;

        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (clear) clear.onClick.AddListener(() => ClearClicked?.Invoke());
            if (hint) hint.onClick.AddListener(() => HintClicked?.Invoke());
        }
        public void Show(bool shown) { Ready(); if (window) window.SetActive(shown); }
        public void SetTitle(string text) { if (title) title.text = text; }
        public void ShowStats(bool shown) { if (statsCard) statsCard.gameObject.SetActive(shown); }
        public void ShowHintButton(bool shown) { if (hint) hint.gameObject.SetActive(shown); }
        public void ShowHintPopup(bool shown) { if (hintPopup) hintPopup.SetActive(shown); }
        // The hint's picture (when it has one), or its code as Python text in the Python tab's colours, under the title; the
        // popup takes the picture's or the text's size.
        public void SetHint(string code, Sprite picture, string title)
        {
            Ready();
            if (hintText) { hintText.text = picture ? "" : PythonTreeParser.Colorize(code); hintText.gameObject.SetActive(!picture); }
            if (hintPicture) { hintPicture.sprite = picture; hintPicture.gameObject.SetActive(picture); }
            if (hintTitle) hintTitle.text = title;
            if (!hintPopup) return;
            var size = picture ? picture.rect.size : hintText ? Vector2.Max(Vector2.one, hintText.GetPreferredValues(hintText.text)) : Vector2.one;
            // At least as wide as the title on one line (a slash() hint wrapped it over the code).
            if (hintTitle) size.x = Mathf.Max(size.x, hintTitle.GetPreferredValues(title).x + 4);
            ((RectTransform)hintPopup.transform).sizeDelta = Ceil(size * Mathf.Min(1, hintMax.x / size.x, hintMax.y / size.y)) + new Vector2(2 * hintPad, 2 * hintPad + hintTitleHeight);
        }
        static Vector2 Ceil(Vector2 v) => new Vector2(Mathf.Ceil(v.x), Mathf.Ceil(v.y)); // the text's box never a hair short of it
    }
}
