using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The next-wave panel's view (UI/Modules/WaveUI.prefab): the tab and its label over up to fifteen enemy cards (picture and
    // count), the row of pause, speed and 웨이브 재시작, and the wave call (the wave's name large over the map on a band that
    // opens and closes). It shows what it is given and raises the buttons' clicks; layout, colours, fonts and sprites are the
    // prefab's. Moving below the goal bar, the row closing up without 웨이브 재시작, and the call's slide, scale and fade, are
    // offsets from where the prefab puts them.
    public sealed class WaveView : MonoBehaviour
    {
        [SerializeField, Tooltip("Tab, label and cards: they move as one below the goal bar")] RectTransform[] nextWave = Array.Empty<RectTransform>();
        [SerializeField] GameObject tab;
        [SerializeField] TMP_Text label;
        [SerializeField] GameObject[] cards = Array.Empty<GameObject>();
        [SerializeField] TMP_Text[] counts = Array.Empty<TMP_Text>();
        [SerializeField, Tooltip("The row of pause, speed and 웨이브 재시작: shown while a wave is fought")] RectTransform combat;
        [SerializeField] Button pause, speed;
        // 웨이브 재시작 in the row, right of speed (2026-12-04, '우측 하단에 있는 버튼을 위로 올려줘': it was alone at the bottom
        // right; again on 2026-12-04, '시안 1이랑 사진으로 준 UI 배치 확인해서 수정해줘', after main had put it back there; back in
        // the row on 2026-12-05, '웨이브 재시작 그냥 1줄로 쭉 해줘 예전처럼', after a day on its own line under it). The
        // row keeps its right end, 24 in from the screen's right edge as the left column is from the left, and is as wide as its
        // buttons: without 웨이브 재시작 it narrows by its slot, pause and speed moving over to the right end, so no hole is left.
        [SerializeField, Tooltip("웨이브 재시작, the row's last button: shown while a wave is fought and can be started over")] Button restart;
        [SerializeField] TMP_Text pauseLabel, speedLabel;
        [SerializeField] TextMeshProUGUI call;
        [SerializeField] Image band;
        [SerializeField, Tooltip("Seconds the call shows")] float callSeconds = 1.4f;

        public event Action PauseClicked, SpeedClicked, RestartClicked;
        // Raised when the panel's cards or the pause/speed buttons show or hide: the goal bar keeps to the room between them.
        public event Action LayoutChanged;
        int shownCards = -1;
        public int CardCount { get { Ready(); return cards.Length; } }
        // Up to 15 enemy cards (2026-12-05, '이번웨이브에 표시가 최대 3마리까지 되는것같아. 15개까지 늘려'): the prefab's row of
        // three comes first, the rest are copies of them, a row of three under the row before.
        const int MaxCards = 15;
        public RectTransform[] NextWave => nextWave;
        public RectTransform[] Combat => combatParts;
        public float NextWaveDrop { get; private set; }
        public float CombatDrop { get; private set; }

        RawImage[] pictures; DefenseHoverInfo[] hovers;
        RectTransform[] combatParts = Array.Empty<RectTransform>();
        Vector2[] nextWaveAt; Vector2 combatAt, callAt; Vector3 callScale, bandScale;
        float combatWidth, restartSlot; // the row as the prefab has it (웨이브 재시작 in), and what it narrows by without it
        float calledAt = -100;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            nextWave = nextWave.Where(r => r).ToArray();
            nextWaveAt = nextWave.Select(r => r.anchoredPosition).ToArray();
            if (combat) { combatParts = new[] { combat }; combatAt = combat.anchoredPosition; combatWidth = combat.sizeDelta.x; }
            // 웨이브 재시작's slot: from the right end of the button before it to the row's right end (its width and the gap).
            if (combat && restart && restart.transform.parent == combat)
            {
                float rest = 0;
                foreach (RectTransform part in combat) if (part != restart.transform) rest = Mathf.Max(rest, part.anchorMax.x * combatWidth + part.offsetMax.x);
                restartSlot = combatWidth - rest;
            }
            int perRow = cards.Length;
            if (perRow > 0 && perRow < MaxCards && cards.All(c => c) && cards[0].transform.parent is RectTransform row)
            {
                float rowHeight = row.rect.height;
                var allCards = cards.ToList(); var allCounts = counts.ToList();
                for (int i = perRow; i < MaxCards; i++)
                {
                    var model = cards[i % perRow];
                    var copy = Instantiate(model, model.transform.parent);
                    copy.name = $"{model.name} {i + 1}";
                    ((RectTransform)copy.transform).anchoredPosition += Vector2.down * rowHeight * (i / perRow);
                    allCards.Add(copy);
                    var count = i % perRow < counts.Length ? counts[i % perRow] : null;
                    allCounts.Add(count ? copy.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == count.name) : null);
                }
                cards = allCards.ToArray(); counts = allCounts.ToArray();
            }
            pictures = cards.Select(c => c ? c.GetComponentInChildren<RawImage>(true) : null).ToArray();
            hovers = cards.Select(c => c ? c.GetComponent<DefenseHoverInfo>() : null).ToArray();
            if (pause) pause.onClick.AddListener(() => PauseClicked?.Invoke());
            if (speed) speed.onClick.AddListener(() => SpeedClicked?.Invoke());
            if (restart) restart.onClick.AddListener(() => RestartClicked?.Invoke());
            // Their icons dim with them when pressed or switched off (ButtonTintFollower).
            foreach (var button in new[] { pause, speed })
                if (button) foreach (var image in button.GetComponentsInChildren<Image>(true)) if (image != button.targetGraphic) UI.ButtonTintFollower.Follow(image, button);
            if (call) { callAt = call.rectTransform.anchoredPosition; callScale = call.rectTransform.localScale; }
            if (band) bandScale = band.rectTransform.localScale;
            FitCombat();
        }

        // The panel's title over the first `shown` cards (none: the tab and label go too).
        public void ShowCards(string title, int shown)
        {
            Ready();
            if (label) { label.gameObject.SetActive(shown > 0); label.text = title; }
            if (tab) tab.SetActive(shown > 0);
            for (int i = 0; i < cards.Length; i++) if (cards[i]) cards[i].SetActive(i < shown);
            if (shown != shownCards) { shownCards = shown; LayoutChanged?.Invoke(); }
        }
        public void ShowEnemy(int card, EnemyDefinition definition, EnemySpec spec, bool boss = false)
        {
            Ready();
            if (card >= cards.Length) return;
            var icon = definition.IconFor(boss);
            if (icon && pictures[card] && pictures[card].texture != Rimmed(icon)) ShowPicture(pictures[card], icon);
            if (hovers[card]) hovers[card].SetEnemy(definition, spec);
        }
        public void ShowCount(int card, string count) { if (card < counts.Length && counts[card]) counts[card].text = count; }
        public void ShowControls(bool shown, bool pauseOn, bool speedOn, string pauseText)
        {
            Ready();
            if (combat && combat.gameObject.activeSelf != shown) { combat.gameObject.SetActive(shown); LayoutChanged?.Invoke(); }
            if (pause) pause.interactable = pauseOn;
            if (speed) speed.interactable = speedOn;
            if (pauseLabel) pauseLabel.text = pauseText;
        }
        public void ShowRestart(bool shown)
        {
            Ready();
            if (!restart || restart.gameObject.activeSelf == shown) return;
            restart.gameObject.SetActive(shown);
            FitCombat();
            LayoutChanged?.Invoke(); // the row narrows or widens: the goal bar's room changes
        }
        // The row's width by whether 웨이브 재시작 shows; its pivot at the right end keeps that end where it is.
        void FitCombat()
        {
            if (!combat || restartSlot <= 0) return;
            combat.sizeDelta = new Vector2(combatWidth - (restart.gameObject.activeSelf ? 0 : restartSlot), combat.sizeDelta.y);
        }
        public void ShowSpeed(string text) { if (speedLabel) speedLabel.text = text; }
        // Down from where the prefab puts them, in canvas units: the next-wave group and the row of pause, speed and 웨이브 재시작.
        public void Lower(float nextWaveDrop, float combatDrop)
        {
            Ready();
            if (nextWaveDrop != NextWaveDrop) { NextWaveDrop = nextWaveDrop; for (int i = 0; i < nextWave.Length; i++) nextWave[i].anchoredPosition = nextWaveAt[i] + Vector2.down * nextWaveDrop; }
            if (combatDrop != CombatDrop && combat) { CombatDrop = combatDrop; combat.anchoredPosition = combatAt + Vector2.down * combatDrop; }
        }

        // The call: in at 1.6x with a slide from the left, a slow grow, then out to the right; the band opens behind it.
        public void Call(string text, Color color)
        {
            Ready();
            if (!call) return;
            call.text = text; call.color = color;
            calledAt = Time.unscaledTime;
        }
        // Each frame; hidden (the Esc menu's shade would show it through) it stays down.
        public void AnimateCall(bool hidden)
        {
            if (!call) return;
            float t = Time.unscaledTime - calledAt;
            bool shown = t < callSeconds && !hidden;
            call.gameObject.SetActive(shown);
            AnimateBand(t, shown, call.color);
            if (t >= callSeconds) return;
            float slide = t < .25f ? -240 * Mathf.Pow(1 - t / .25f, 3) : t > callSeconds - .3f ? 300 * Mathf.Pow((t - (callSeconds - .3f)) / .3f, 2) : 0;
            call.rectTransform.anchoredPosition = callAt + new Vector2(slide, 0);
            call.rectTransform.localScale = callScale * (t < .2f ? Mathf.Lerp(1.6f, 1, Mathf.SmoothStep(0, 1, t / .2f)) : 1 + .02f * (t - .2f));
            call.alpha = t < .2f ? t / .2f : t > callSeconds - .45f ? (callSeconds - t) / .45f : 1;
        }
        void AnimateBand(float t, bool shown, Color accent)
        {
            if (!band) return;
            band.gameObject.SetActive(shown);
            if (!shown) return;
            float open = t < .16f ? Mathf.SmoothStep(0, 1, t / .16f) : t > callSeconds - .3f ? Mathf.SmoothStep(1, 0, (t - (callSeconds - .3f)) / .3f) : 1;
            band.rectTransform.localScale = new Vector3(bandScale.x, bandScale.y * open, bandScale.z);
            for (int i = 0; i < band.transform.childCount; i++) if (band.transform.GetChild(i).TryGetComponent<Image>(out var line)) line.color = new Color(accent.r, accent.g, accent.b, .9f);
        }

        static void ShowPicture(RawImage image, Texture icon)
        {
            image.texture = Rimmed(icon);
            // Existing portraits contain camera padding. Crop only their UVs,
            // then preserve the cropped image's aspect ratio inside the card.
            image.uvRect = icon.name == "EnemyTemp" ? new Rect(.32f, .25f, .36f, .52f) :
                icon.name == "EnemyPortrait" ? new Rect(.18f, .12f, .64f, .76f) : new Rect(0, 0, 1, 1);
            float aspect = icon.width * image.uvRect.width / (icon.height * image.uvRect.height);
            float height = Mathf.Min(78, 72 / aspect);
            image.rectTransform.sizeDelta = new Vector2(height * aspect, height);
        }
        // A thin black rim round each monster's silhouette (2026-11-26: the dark monsters blurred into the dark slot), made once per
        // icon at run time: the icon read back through a RenderTexture (the imported icons are not readable), a chamfer distance
        // from its opaque pixels (3 a step, 4 a diagonal), and a black rim RimWidth texels wide under the picture, its outer edge
        // faded over one texel. In the editor and without a GPU the plain icon stays.
        const float RimWidth = 4.5f; // texels of the 256 px photo: about 1.3 px on the 72 px card
        static readonly Dictionary<Texture, Texture2D> rimmed = new Dictionary<Texture, Texture2D>();
        static Texture Rimmed(Texture icon)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return icon;
            if (rimmed.TryGetValue(icon, out var done) && done) return done;
            int w = icon.width, h = icon.height;
            var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(icon, target); RenderTexture.active = target;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = icon.name + " rimmed", wrapMode = TextureWrapMode.Clamp };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
            var px = copy.GetPixels32();
            const int Far = 1 << 20;
            var d = new int[px.Length];
            for (int i = 0; i < d.Length; i++) d[i] = px[i].a > 127 ? 0 : Far;
            int At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? Far : d[y * w + x];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                d[y * w + x] = Math.Min(d[y * w + x], Math.Min(Math.Min(At(x - 1, y), At(x, y - 1)) + 3, Math.Min(At(x - 1, y - 1), At(x + 1, y - 1)) + 4));
            for (int y = h - 1; y >= 0; y--) for (int x = w - 1; x >= 0; x--)
                d[y * w + x] = Math.Min(d[y * w + x], Math.Min(Math.Min(At(x + 1, y), At(x, y + 1)) + 3, Math.Min(At(x + 1, y + 1), At(x - 1, y + 1)) + 4));
            var rim = new Color32(0, 0, 0, 255);
            for (int i = 0; i < px.Length; i++)
            {
                float sa = px[i].a / 255f, ra = Mathf.Clamp01(RimWidth + .5f - d[i] / 3f) * (1 - sa), a = sa + ra;
                if (a <= 0) continue;
                var c = px[i];
                px[i] = new Color32((byte)((c.r * sa + rim.r * ra) / a), (byte)((c.g * sa + rim.g * ra) / a), (byte)((c.b * sa + rim.b * ra) / a), (byte)(a * 255));
            }
            copy.SetPixels32(px); copy.Apply(true, true);
            return rimmed[icon] = copy;
        }
    }
}
