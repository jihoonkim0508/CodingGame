using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The prototype's end (UI/Modules/PrototypeEndUI.prefab): the whole screen covered in black with white Jalnan letters (the
    // planner), on its own canvas over the result banner (sorting order 7; the banner is 6, the Esc menu 90). A click anywhere
    // raises Clicked. The words are the prefab's message with the stage ({0}) and its last wave ({1}) filled in. The button at
    // the bottom (스테이지 4 플레이, 2026-12-05) raises NextClicked and shows only when the next stage is offered.
    public sealed class PrototypeEndView : MonoBehaviour
    {
        [SerializeField] GameObject cover;
        [SerializeField] Button click;
        [SerializeField] TMP_Text text;
        [SerializeField, Tooltip("스테이지 4 플레이, over the cover's click")] Button next;
        [SerializeField, TextArea(4, 12), Tooltip("{0}: the stage, {1}: its last wave (4-5)")] string message =
            "<size=45%>PROTOTYPE END</size>\n프로토타입은 여기까지 개발되었어요!\n\n<size=45%>스테이지 {0} · {1}까지가 지금 개발된 프로토타입이에요.\n다음 스테이지는 개발 중입니다.\n\n\n화면을 누르면 스테이지 맵으로 돌아가요</size>";

        public event Action Clicked, NextClicked;
        public bool Shown => cover && cover.activeSelf;
        public string Message => message;

        void Awake()
        {
            if (click) click.onClick.AddListener(() => Clicked?.Invoke());
            if (next) next.onClick.AddListener(() => NextClicked?.Invoke());
        }
        public void Show(int stage, string lastWave, bool offerNext)
        {
            if (!cover) return;
            if (text) text.text = string.Format(message, stage, lastWave);
            if (next) next.gameObject.SetActive(offerNext);
            cover.SetActive(true);
        }
        public void Hide() { if (cover && cover.activeSelf) cover.SetActive(false); }
    }
}
