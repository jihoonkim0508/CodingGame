using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.StageMap
{
    // The lock badges' view (UI/Modules/StageMap/StageLocksUI.prefab): one badge per island (Parts/StageLock.prefab), Kenney's
    // lock on a rounded plate with a soft glow. It shows a badge where it is told and plays its motion as offsets from the
    // prefab: a slow warm pulse, a shake when a locked island is clicked, and on opening the lock springs open, rises, swells
    // and fades. Sizes, sprites and the plate's colours are the prefab's; the icon's colour is where the pulse starts.
    public sealed class StageLocksView : MonoBehaviour
    {
        [Serializable] public sealed class Badge
        {
            public int stage;
            public RectTransform root;
            public CanvasGroup group;
            public Image glow, icon;
        }
        [SerializeField] Badge[] badges = Array.Empty<Badge>();
        [SerializeField, Tooltip("The lock once it springs open (the prefab's icon is the closed one)")] Sprite openIcon;
        [SerializeField, Tooltip("The colour the icon pulses towards, and the colour it opens to")] Color pulseColor = new Color(1, .74f, .32f), openColor = new Color(1f, .72f, .30f);
        [SerializeField, Tooltip("Size while the unlock cinematic shows its island")] float spotlightScale = 1.75f;
        [SerializeField, Tooltip("Pixels the badge shakes when a locked island is clicked, and rises as it opens")] float shakePixels = 7, risePixels = 45;

        Sprite closedIcon; Color iconColor; Vector3[] scale;
        bool ready;
        void Awake() => Ready();
        void Ready()
        {
            if (ready) return;
            ready = true;
            var first = badges.FirstOrDefault(b => b.icon);
            if (first != null) { closedIcon = first.icon.sprite; iconColor = first.icon.color; }
            scale = badges.Select(b => b.root ? b.root.localScale : Vector3.one).ToArray();
        }

        // release: how far the lock has opened (0 to 1); rejection: how much of a refused click's shake is left (1 to 0).
        public void Show(int stage, bool shown, Vector2 at, float release, float rejection, bool opening, bool spotlight)
        {
            Ready();
            int i = 0; // no lambda: this runs per island per frame
            while (i < badges.Length && !(badges[i].stage == stage && badges[i].root)) i++;
            if (i == badges.Length) return;
            var badge = badges[i];
            badge.root.gameObject.SetActive(shown);
            if (!shown) return; // everything below is rewritten when it shows again
            float now = GameClock.Now;
            badge.root.anchoredPosition = at + new Vector2(Mathf.Sin(now * 65) * rejection * shakePixels, release * risePixels);
            badge.root.localScale = scale[i] * ((spotlight ? spotlightScale : 1) * (1 + Mathf.Sin(release * Mathf.PI) * .16f));
            if (badge.group) badge.group.alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, release));
            var tint = Color.Lerp(iconColor, pulseColor, .15f + .1f * Mathf.Sin(now * 2));
            if (opening) tint = Color.Lerp(tint, openColor, release);
            if (badge.icon)
            {
                badge.icon.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Sin(release * Mathf.PI) * 14); // a shake as it opens
                badge.icon.color = tint;
                badge.icon.sprite = release > .2f && openIcon ? openIcon : closedIcon; // it springs open as the shake starts
            }
            if (badge.glow) badge.glow.color = new Color(tint.r, tint.g, tint.b, .4f + .15f * Mathf.Sin(now * 2) + release * .4f);
        }
    }
}
