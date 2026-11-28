using System;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The code editor's view (UI/Modules/CodeEditorUI.prefab, under the scene's CodeEditorCanvas, scaled from 1600×900): the
    // editor window (RobotCodeEditor) with the block coding panel, its title, 닫기, 비우기, the
    // tutorial's hint button and popup (code as text, or as a picture of its blocks under a title in a sky frame) and the
    // robot stats card. It shows what its controller (DefenseCodeEditor) gives it and raises the buttons' clicks; layout,
    // colours, fonts and sprites are the prefab's (the hint popup takes its picture's size, the text size is the prefab's).
    public sealed class CodeEditorView : MonoBehaviour
    {
        [SerializeField, Tooltip("The editor window, shown while a robot's code (or the team board) is open")] GameObject window;
        [SerializeField] CommandCodingPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField, Tooltip("닫기, 비우기 (the Python/block tabs copy its look) and the tutorial's hint")] Button close, clear, hint;
        [SerializeField] GameObject hintPopup;
        [SerializeField] TMP_Text hintText;
        [SerializeField, Tooltip("Shown instead of the text when the hint's code has a picture (TutorialHintPictures)")] Image hintPicture;
        [SerializeField] TMP_Text hintTitle;
        [SerializeField] Outline hintFrame;
        [SerializeField, Tooltip("Room around the picture, and the title's height above it")] float hintPad = 12, hintTitleHeight = 38;
        [SerializeField, Tooltip("The largest the picture is drawn (it is captured at 1080p)")] Vector2 hintMax = new Vector2(760, 640);
        [SerializeField] DefenseRobotStatsCard statsCard;

        public event Action CloseClicked, ClearClicked, HintClicked;
        public CommandCodingPanel Panel => panel;
        public Button Clear => clear;
        public bool IsOpen => window && window.activeSelf;
        public bool HintOpen => hintPopup && hintPopup.activeSelf;

        Vector2 hintTextSize; bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (close) close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (clear) clear.onClick.AddListener(() => ClearClicked?.Invoke());
            if (hint) hint.onClick.AddListener(() => HintClicked?.Invoke());
            if (hintPopup) hintTextSize = ((RectTransform)hintPopup.transform).sizeDelta;
        }
        public void Show(bool shown) { Ready(); if (window) window.SetActive(shown); }
        public void SetTitle(string text) { if (title) title.text = text; }
        public void ShowStats(bool shown) { if (statsCard) statsCard.gameObject.SetActive(shown); }
        public void ShowHintButton(bool shown) { if (hint) hint.gameObject.SetActive(shown); }
        public void ShowHintPopup(bool shown) { if (hintPopup) hintPopup.SetActive(shown); }
        // The hint's code as text, or its picture (when it has one) under the title.
        public void SetHint(string code, Sprite picture, string pictureTitle)
        {
            Ready();
            if (hintText) { hintText.text = code; hintText.gameObject.SetActive(!picture); }
            if (hintPicture) { hintPicture.sprite = picture; hintPicture.gameObject.SetActive(picture); }
            if (hintTitle) { hintTitle.text = pictureTitle; hintTitle.gameObject.SetActive(picture); }
            if (hintFrame) hintFrame.enabled = picture;
            if (!hintPopup) return;
            var popup = (RectTransform)hintPopup.transform;
            if (!picture) { popup.sizeDelta = hintTextSize; return; }
            var size = picture.rect.size;
            popup.sizeDelta = size * Mathf.Min(1, hintMax.x / size.x, hintMax.y / size.y) + new Vector2(2 * hintPad, 2 * hintPad + hintTitleHeight);
        }
    }
}
