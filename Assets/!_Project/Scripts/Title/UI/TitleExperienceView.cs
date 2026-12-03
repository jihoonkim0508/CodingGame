using System;
using CodingGame.BlockCoding;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.TitleScreen
{
    // The coding-experience question's view (UI/Modules/Title/TitleExperienceUI.prefab): four cards, the 블록코딩 해봤어요 toggle
    // under them and 시작하기. A card click picks it (its edge turns yellow, a check shows); 시작하기 raises Chosen with the picked
    // level and the toggle as it is.
    public sealed class TitleExperienceView : MonoBehaviour
    {
        [SerializeField, Tooltip("The backdrop and the plate, shown while asking")] GameObject panel;
        [SerializeField, Tooltip("The cards for levels 0 to 3, in order")] Button[] levels = Array.Empty<Button>();
        [SerializeField, Tooltip("Each card's edge; the picked card's takes the picked colour and width, the others keep the prefab's")] CommandProblemFrame[] edges = Array.Empty<CommandProblemFrame>();
        [SerializeField, Tooltip("Each card's check, shown on the picked card")] GameObject[] marks = Array.Empty<GameObject>();
        [SerializeField] Color pickedEdge = new Color32(0xFF, 0xD4, 0x3B, 0xFF);
        [SerializeField] float pickedWidth = 4;
        [SerializeField] Toggle blockCoding;
        [SerializeField, Tooltip("시작하기: opens once a card is picked")] Button start;
        public event Action<int, bool> Chosen;
        public bool IsShowing => panel && panel.activeSelf;
        public Button Level(int level) => levels[level];
        public Toggle BlockCoding => blockCoding;
        public Button StartButton => start;
        public int Picked { get; private set; } = -1;

        bool ready;
        Color edge; float width;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            if (edges.Length > 0 && edges[0]) { edge = edges[0].color; width = edges[0].Width; }
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                levels[i].onClick.AddListener(() => Pick(level));
            }
            if (start) start.onClick.AddListener(() => { if (Picked >= 0) Chosen?.Invoke(Picked, blockCoding && blockCoding.isOn); });
        }
        void Pick(int level)
        {
            Picked = level;
            for (int i = 0; i < edges.Length; i++)
            {
                if (!edges[i]) continue;
                edges[i].color = i == level ? pickedEdge : edge;
                edges[i].Width = i == level ? pickedWidth : width;
                edges[i].SetVerticesDirty();
            }
            for (int i = 0; i < marks.Length; i++) if (marks[i]) marks[i].SetActive(i == level);
            if (start) start.interactable = level >= 0;
        }
        public void Show(bool shown)
        {
            Ready();
            if (shown) { if (blockCoding) blockCoding.isOn = false; Pick(-1); }
            if (panel) panel.SetActive(shown);
        }
    }
}
