using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The deck's view (UI/Modules/DeckUI.prefab): the dock at the bottom (placed count, a card per robot kind,
    // 전투 시작), the action menu over the selected robot (레벨업 and 개발 above its head, 이동 and 회수 below its feet) and a
    // Play button under each robot with code. It shows what its controller gives it and raises an event per control; layout,
    // colours, fonts and sprites are the prefab's. The menu and the Play buttons follow their robots on screen; the Play
    // buttons' running look (a small "···" pill) is set over the prefab's look and put back from it.
    public sealed class DeckView : MonoBehaviour
    {
        [SerializeField, Tooltip("A card per robot kind, in the battle's robot order")] Button[] robotButtons = Array.Empty<Button>();
        [SerializeField] TMP_Text[] robotLabels = Array.Empty<TMP_Text>();
        [SerializeField] TMP_Text placed;
        [SerializeField, Tooltip("Placed count while there is room, and at the limit")] Color placedColor = new Color(.1f, .28f, .36f), fullColor = new Color(.64f, .2f, .14f);
        [SerializeField] Button start;
        [SerializeField] RectTransform actions;
        [SerializeField] Button upgrade, develop, recall, move;
        [SerializeField] TMP_Text upgradeLabel;
        [SerializeField, Tooltip("Room between the robot and the menu's rows")] float actionGap = 6;
        [SerializeField, Tooltip("How close the menu's middle comes to the screen's sides, and its rows to the top and bottom")] Vector2 actionMargin = new Vector2(160, 90);
        [SerializeField, Tooltip("Play buttons; more are copied from the first when more robots have code")] List<Button> plays = new List<Button>();
        [SerializeField, Tooltip("From the robot's foot on screen")] Vector2 playOffset = new Vector2(0, -30);
        [SerializeField, Tooltip("The running pill: size, scale and the dots' size")] Vector2 runningSize = new Vector2(64, 22);
        [SerializeField] float runningScale = .7f, runningDotsSize = 36;

        public event Action<int> RobotChosen, PlayClicked; // a robot kind's index; a Play button's slot
        public event Action StartClicked, UpgradeClicked, DevelopClicked, RecallClicked, MoveClicked;
        public Button[] RobotButtons => robotButtons;
        public TMP_Text[] RobotLabels => robotLabels;
        public IReadOnlyList<Button> Plays => plays;

        sealed class PlayLook { public TextMeshProUGUI label; public Image icon; public HorizontalLayoutGroup row; public ContentSizeFitter fit; public string text; public float size; public TextAlignmentOptions align; public RectOffset padding; public Vector3 scale; public ContentSizeFitter.FitMode h, v; public int running = -1; }
        readonly List<PlayLook> looks = new List<PlayLook>();
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            for (int i = 0; i < robotButtons.Length; i++) { int index = i; if (robotButtons[i]) robotButtons[i].onClick.AddListener(() => RobotChosen?.Invoke(index)); }
            if (start) start.onClick.AddListener(() => StartClicked?.Invoke());
            // Its arrow dims with it when pressed or switched off (ButtonTintFollower).
            if (start) foreach (var image in start.GetComponentsInChildren<Image>(true)) if (image != start.targetGraphic) UI.ButtonTintFollower.Follow(image, start);
            if (upgrade) upgrade.onClick.AddListener(() => UpgradeClicked?.Invoke());
            if (develop) develop.onClick.AddListener(() => DevelopClicked?.Invoke());
            if (recall) recall.onClick.AddListener(() => RecallClicked?.Invoke());
            if (move) move.onClick.AddListener(() => MoveClicked?.Invoke());
            // Emptied first: AddPlay's slot is the list's count, and re-adding in place gave every button the last slot (실행 called nothing).
            var baked = plays.Where(b => b).ToArray(); plays.Clear();
            foreach (var b in baked) AddPlay(b);
        }

        public void ShowPlaced(string text, bool full) { if (!placed) return; placed.text = text; placed.color = full ? fullColor : placedColor; }
        public void ShowStart(bool interactable) { if (start) start.interactable = interactable; }

        public void ShowActions(bool shown) { if (actions) actions.gameObject.SetActive(shown); }
        // The menu's middle between the robot's foot and head (screen points), its upper row above the head and lower row
        // below the feet, kept on screen.
        public void PlaceActions(Vector2 footScreen, Vector2 headScreen)
        {
            Ready();
            if (!actions || !upgrade || !develop || !recall || !move) return;
            var area = (RectTransform)actions.parent;
            Vector2 foot = Local(area, footScreen), head = Local(area, headScreen), point = (foot + head) / 2;
            float above = head.y - point.y + actionGap, below = point.y - foot.y + actionGap;
            point.x = Mathf.Clamp(point.x, area.rect.xMin + actionMargin.x, area.rect.xMax - actionMargin.x);
            point.y = Mathf.Clamp(point.y, area.rect.yMin + below + actionMargin.y, area.rect.yMax - above - actionMargin.y);
            Put(actions, point);
            var high = (RectTransform)upgrade.transform; Put(high, new Vector2(high.anchoredPosition.x, above + high.rect.height / 2));
            high = (RectTransform)develop.transform; Put(high, new Vector2(high.anchoredPosition.x, above + high.rect.height / 2));
            var low = (RectTransform)move.transform; Put(low, new Vector2(((RectTransform)upgrade.transform).anchoredPosition.x, -below - low.rect.height / 2));
            low = (RectTransform)recall.transform; Put(low, new Vector2(((RectTransform)develop.transform).anchoredPosition.x, -below - low.rect.height / 2));
        }
        // The menu follows the robot every frame; a robot that stands still costs no transform write.
        static void Put(RectTransform rect, Vector2 at) { if (rect.anchoredPosition != at) rect.anchoredPosition = at; }
        public void ShowActionState(bool upgradeOn, bool recallOn, string upgradeText)
        {
            if (upgrade) upgrade.interactable = upgradeOn;
            if (recall) recall.interactable = recallOn;
            if (move) move.interactable = recallOn;
            if (upgradeLabel) upgradeLabel.text = upgradeText;
        }

        // The slot's Play button under a robot's foot (a screen point): "실행" with the triangle, or while its function runs a
        // flat "···" pill (the chip's top and bottom cut off, its corners still round), so it says busy without competing with
        // the robots (play feedback 2026-11-12).
        public RectTransform ShowPlay(int slot, Vector2 footScreen, bool running, bool interactable)
        {
            Ready();
            if (plays.Count == 0) return null;
            while (slot >= plays.Count) AddPlay(Instantiate(plays[0], plays[0].transform.parent), looks[0]);
            var button = plays[slot]; var look = looks[slot];
            button.interactable = interactable;
            if (running) look.label.text = RunningDots();
            if (look.running != (running ? 1 : 0))
            {
                look.running = running ? 1 : 0;
                look.label.text = running ? RunningDots() : look.text;
                look.label.fontSize = running ? runningDotsSize : look.size;
                // The dots sit at the font's middle, above the line's centre: in the whole pill, centred by their shape and
                // lowered 0.14 em (measured on screen: they showed 3.5 px high).
                look.label.alignment = running ? TextAlignmentOptions.CenterGeoAligned : look.align;
                if (look.row) look.row.padding = running ? new RectOffset(look.padding.left, look.padding.left, 0, 0) : new RectOffset(look.padding.left, look.padding.right, look.padding.top, look.padding.bottom);
                if (look.icon) look.icon.gameObject.SetActive(!running);
                button.transform.localScale = running ? look.scale * runningScale : look.scale;
                if (look.fit) { look.fit.horizontalFit = running ? ContentSizeFitter.FitMode.Unconstrained : look.h; look.fit.verticalFit = running ? ContentSizeFitter.FitMode.Unconstrained : look.v; }
                if (running) ((RectTransform)button.transform).sizeDelta = runningSize;
            }
            var rect = (RectTransform)button.transform;
            Put(rect, Local((RectTransform)rect.parent, footScreen) + playOffset);
            if (!rect.gameObject.activeSelf) rect.gameObject.SetActive(true);
            return rect;
        }
        public void HidePlays(int from) { for (int i = from; i < plays.Count; i++) plays[i].gameObject.SetActive(false); }
        // A copy made at run time takes the first button's look as the prefab has it, not as it shows now.
        void AddPlay(Button button, PlayLook like = null)
        {
            int slot = plays.Count; plays.Add(button);
            button.onClick.AddListener(() => PlayClicked?.Invoke(slot));
            var label = button.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            var row = button.GetComponent<HorizontalLayoutGroup>(); var fit = button.GetComponent<ContentSizeFitter>();
            looks.Add(like != null ? new PlayLook { label = label, icon = button.transform.Find("Icon")?.GetComponent<Image>(), row = row, fit = fit,
                text = like.text, size = like.size, align = like.align, padding = like.padding, scale = like.scale, h = like.h, v = like.v } : new PlayLook
            {
                label = label, icon = button.transform.Find("Icon")?.GetComponent<Image>(), row = row, fit = fit,
                text = label ? label.text : "", size = label ? label.fontSize : 22, align = label ? label.alignment : TextAlignmentOptions.Center,
                padding = row ? new RectOffset(row.padding.left, row.padding.right, row.padding.top, row.padding.bottom) : new RectOffset(),
                scale = button.transform.localScale, h = fit ? fit.horizontalFit : default, v = fit ? fit.verticalFit : default,
            });
        }
        static Vector2 Local(RectTransform area, Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, null, out var p); return p; }

        // The running pill's dots light one after another (a function at work).
        static readonly string[] Dots =
        {
            "<voffset=-0.14em><alpha=#FF>·<alpha=#77>··</voffset>", "<voffset=-0.14em><alpha=#77>·<alpha=#FF>·<alpha=#77>·</voffset>",
            "<voffset=-0.14em><alpha=#77>··<alpha=#FF>·</voffset>",
        };
        static string RunningDots() => Dots[(int)(Time.unscaledTime * 5) % 3];
    }
}
