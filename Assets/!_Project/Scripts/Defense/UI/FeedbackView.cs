using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The battle's feedback (UI/Modules/FeedbackUI.prefab): numbers over the enemies hit (rising and fading; a small pool
    // reused oldest first), kill coins arcing into the header's coin count, the screen's edges glowing red when an enemy
    // reaches the core, and the placement error toast. It shows what its controller gives it; the labels', coin's, glow's and
    // toast's look are the prefab's (a coin is a copy of the prefab's Coin), and the motion is offsets from them.
    public sealed class FeedbackView : MonoBehaviour
    {
        [SerializeField, Tooltip("The numbers' layer (its own canvas: it changes every frame)")] RectTransform layer;
        [SerializeField] List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        [SerializeField, Tooltip("Copied for each coin in flight")] RectTransform coin;
        [SerializeField] Image leak;
        [SerializeField] Color leakColor = new Color(1, .16f, .12f, .6f);
        [SerializeField] CanvasGroup toast;
        [SerializeField] TMP_Text toastText;
        [SerializeField, Tooltip("Where a coin lands against the count's middle (where the word 코인 ends)")] Vector2 coinLanding = new Vector2(-34, 0);

        // lastAt: the last hit rolled into it (its fade and pop count from there, its rise from born); enemy/total: whose hits it sums.
        sealed class Floater { public TextMeshProUGUI label; public Vector3 world; public float born, lastAt, life, rise, drift, pop = .35f, total; public int enemy; }
        sealed class Coin { public RectTransform rect; public TextMeshProUGUI amount; public Vector2 from; public float born; }
        // One number per enemy: hits on it within RollSeconds of the last add up in the number shown, so a group under several
        // robots reads "12.4" over each enemy, not "4.8 4 2 8.4" (2026-11-26).
        const float RollSeconds = .4f, LeakSeconds = .7f, CoinSeconds = .75f;
        const int MaxCoins = 16;
        readonly List<Floater> floaters = new List<Floater>();
        readonly Dictionary<int, Floater> rolling = new Dictionary<int, Floater>();
        readonly List<TextMeshProUGUI> shown = new List<TextMeshProUGUI>();
        readonly List<Coin> coins = new List<Coin>();
        float leakAt = -100; Vector2 toastAt; Coroutine shaking;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            foreach (var label in labels) if (label) floaters.Add(new Floater { label = label });
            if (toast) { toastAt = ((RectTransform)toast.transform).anchoredPosition; toast.alpha = 0; }
            if (coin) coin.gameObject.SetActive(false);
        }

        // A hit's number over an enemy, rolled into the one shown over it within RollSeconds; big: golden and larger.
        public void Hit(int enemy, Vector3 world, float amount, bool big)
        {
            Ready();
            float now = Time.unscaledTime;
            if (rolling.TryGetValue(enemy, out var had) && had.enemy == enemy && had.label.gameObject.activeSelf && now - had.lastAt < RollSeconds)
            {
                had.total += amount; had.lastAt = now; had.label.text = had.total.ToString("0.#");
                if (big) { had.label.color = new Color(1, .8f, .3f); had.label.fontSize = Mathf.Max(had.label.fontSize, 40); had.pop = .8f; }
                return;
            }
            var floater = Float(world, amount.ToString("0.##"), big ? new Color(1, .8f, .3f) : Color.white, big ? 40 : 30, big ? .8f : .6f, big ? 64 : 46, big ? .8f : .35f);
            if (floater == null) return;
            floater.enemy = enemy; floater.total = amount; rolling[enemy] = floater;
        }
        public void Say(Vector3 world, string text, Color color, float size, float life, float rise, float pop = .35f) { Ready(); Float(world, text, color, size, life, rise, pop); }

        Floater Float(Vector3 world, string text, Color color, float size, float life, float rise, float pop)
        {
            // A resting label, else a new one up to the pool's size, else the oldest (a loop, not a query per hit).
            Floater floater = null, oldest = null;
            foreach (var f in floaters)
            {
                if (!f.label.gameObject.activeSelf) { floater = f; break; }
                if (oldest == null || f.born < oldest.born) oldest = f;
            }
            floater ??= oldest;
            if (floater == null) return null;
            // Scattered round the head and rising at its own pace, so hits landing together read as separate numbers.
            floater.world = world + DefenseHitVisuals.Scatter();
            floater.born = floater.lastAt = Time.unscaledTime; floater.life = life; floater.rise = rise * Random.Range(.85f, 1.15f); floater.enemy = 0;
            // px to the side; a number landing on one just shown over the same enemy goes to its other side, so two hits
            // together never read as one number ("78.4"). ponytail: a third at once may overlap the first; fine at 0.6 s life.
            Floater beside = null;
            foreach (var f in floaters)
                if (f != floater && f.label.gameObject.activeSelf && Time.unscaledTime - f.born < .3f && (f.world - floater.world).sqrMagnitude < 1) beside = f;
            floater.label.text = text; floater.label.fontSize = size; floater.label.color = color; floater.pop = pop;
            floater.drift = Random.Range(-30f, 30f);
            if (beside != null)
            {
                // From the same point as that one, clear of its width (with the pop's 1.35x) on its other side; the world
                // scatter could otherwise undo the side.
                float gap = (beside.label.preferredWidth + floater.label.preferredWidth) * .5f * 1.35f + Random.Range(4f, 16f);
                floater.world = beside.world + Vector3.up * Random.Range(-.1f, .15f);
                floater.drift = beside.drift - (beside.drift < 0 ? -1 : 1) * gap;
            }
            floater.label.gameObject.SetActive(true);
            return floater;
        }
        // Each frame: the numbers placed over the world as `view` sees it.
        public void AnimateFloaters(Camera view)
        {
            if (!layer || !view) return;
            float now = Time.unscaledTime;
            foreach (var f in floaters)
            {
                if (!f.label.gameObject.activeSelf) continue;
                // k: the fade and pop since the last hit rolled in; the rise runs once from the first.
                float k = (now - f.lastAt) / f.life, up = Mathf.Min(1, (now - f.born) / f.life);
                if (k >= 1) { f.label.gameObject.SetActive(false); if (rolling.TryGetValue(f.enemy, out var r) && r == f) rolling.Remove(f.enemy); continue; }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, view.WorldToScreenPoint(f.world), null, out var at);
                // Pops up fast, then drifts; fades over the last half.
                f.label.rectTransform.anchoredPosition = at + new Vector2(f.drift, f.rise * (1 - (1 - up) * (1 - up)));
                f.label.alpha = k < .5f ? 1 : 1 - (k - .5f) * 2;
                f.label.transform.localScale = Vector3.one * (k < .12f ? 1 + f.pop * (1 - k / .12f) : 1);
                shown.Add(f.label);
            }
            // Numbers over a crowd that would overlap: each one (lowest first) moves up clear of those below it.
            shown.Sort((a, b) => a.rectTransform.anchoredPosition.y.CompareTo(b.rectTransform.anchoredPosition.y));
            for (int i = 0; i < shown.Count; i++)
            {
                var upper = shown[i]; var p = upper.rectTransform.anchoredPosition;
                for (int j = 0; j < i; j++)
                {
                    var lower = shown[j]; var q = lower.rectTransform.anchoredPosition;
                    float clear = q.y + (upper.fontSize + lower.fontSize) * .5f + 2;
                    if (Mathf.Abs(p.x - q.x) < (upper.preferredWidth + lower.preferredWidth) * .5f + 4 && p.y < clear) p.y = clear;
                }
                upper.rectTransform.anchoredPosition = p;
            }
            shown.Clear();
        }

        // A gold coin with "+n" pops where the enemy fell (a screen point) and arcs into the coin count.
        public void FlyCoin(Vector2 fromScreen, int amount)
        {
            Ready();
            if (!coin || !layer) return;
            Coin c = null;
            foreach (var x in coins) if (!x.rect.gameObject.activeSelf) { c = x; break; }
            if (c == null && coins.Count < MaxCoins)
            {
                var copy = Instantiate(coin, coin.parent);
                coins.Add(c = new Coin { rect = copy, amount = copy.GetComponentInChildren<TextMeshProUGUI>(true) });
            }
            if (c == null) { c = coins[0]; foreach (var x in coins) if (x.born < c.born) c = x; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, fromScreen, null, out c.from);
            if (c.amount) c.amount.text = "+" + amount;
            c.born = Time.unscaledTime;
            c.rect.anchoredPosition = c.from; c.rect.gameObject.SetActive(true);
        }
        // Each frame, toward the count (a screen point); true in a frame a coin lands.
        public bool AnimateCoins(Vector2 toScreen)
        {
            if (coins.Count == 0 || !layer) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, toScreen, null, out var to);
            to += coinLanding;
            float now = Time.unscaledTime; bool landed = false;
            foreach (var c in coins)
            {
                if (!c.rect.gameObject.activeSelf) continue;
                float k = (now - c.born) / CoinSeconds;
                if (k >= 1) { c.rect.gameObject.SetActive(false); landed = true; continue; }
                // A short hop up where it fell (the first fifth), then an arc into the counter, shrinking.
                float hop = Mathf.Clamp01(k / .2f), fly = Mathf.Clamp01((k - .2f) / .8f), e = fly * fly * (3 - 2 * fly);
                var start = c.from + Vector2.up * (40 * Mathf.Sin(hop * Mathf.PI * .5f));
                var mid = Vector2.Lerp(start, to, .5f) + Vector2.up * 140;
                c.rect.anchoredPosition = Vector2.Lerp(Vector2.Lerp(start, mid, e), Vector2.Lerp(mid, to, e), e);
                c.rect.localScale = coin.localScale * (hop < 1 ? .6f + .6f * hop : Mathf.Lerp(1.2f, .7f, e));
                if (c.amount) c.amount.alpha = 1 - fly;
            }
            return landed;
        }

        // The edges' red glow, from full fading out over LeakSeconds.
        public void Flash() => leakAt = Time.unscaledTime;
        public void AnimateFlash()
        {
            if (!leak) return;
            float k = 1 - Mathf.Clamp01((Time.unscaledTime - leakAt) / LeakSeconds);
            leak.color = new Color(leakColor.r, leakColor.g, leakColor.b, leakColor.a * k * k);
            leak.enabled = k > 0;
        }

        // The toast shakes in, stays, then fades.
        public void ShowToast(string text)
        {
            Ready();
            if (!toast) return;
            if (toastText) toastText.text = text;
            if (shaking != null) StopCoroutine(shaking);
            shaking = StartCoroutine(Shake());
        }
        IEnumerator Shake()
        {
            var rect = (RectTransform)toast.transform;
            for (float elapsed = 0; elapsed < 1.8f; elapsed += Time.unscaledDeltaTime)
            {
                rect.anchoredPosition = toastAt + Vector2.right * (elapsed < .35f ? Mathf.Sin(elapsed * 90) * 9 * (1 - elapsed / .35f) : 0);
                toast.alpha = 1 - Mathf.Clamp01((elapsed - 1.1f) / .7f);
                yield return null;
            }
            rect.anchoredPosition = toastAt; toast.alpha = 0; shaking = null;
        }
        // The HUD hidden mid-toast (PlayerCanvas off while the code editor is open, or in developer mode) ends it: switched off,
        // its shake stops for good, and the toast stood at full when the HUD came back (2026-12-04, '설치 불가능 적 경로에는
        // 탱커만 설치할 수 있습니다. 는 창이 뜨는 도중에 개발 누르면 설치 불가능 UI 계속 남아있대').
        void OnDisable()
        {
            if (shaking == null) return;
            StopCoroutine(shaking); shaking = null;
            if (toast) { ((RectTransform)toast.transform).anchoredPosition = toastAt; toast.alpha = 0; }
        }

        // Clear in the middle, opaque toward the edges (saved as Resources/LearningSkins/LeakEdgeGlow by the editor).
        public static Texture2D EdgeGlowTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                    float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * .6f + Mathf.Sqrt(dx * dx + dy * dy) / 1.414f * .4f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, edge))));
                }
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }
    }
}
