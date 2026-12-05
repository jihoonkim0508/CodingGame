using System;
using UnityEngine;

namespace CodingGame.Defense
{
    // The battle's feedback controller, on the FeedbackUI module in Defense.unity (UI.unity holds one with no battle, for
    // editing). Every attack the code makes shows its result over the enemy: the damage (a hit well above the usual, the
    // running average, pops bigger and golden), a reflector's 반사, a tank's 붙잡음 and 가드 붕괴!, a centipede's 막힘; a kill
    // in the player's campaign flies its coins into the header's count (CoinLanded: the HUD bumps it). An enemy reaching the
    // core glows the screen's edges red, so a leak is felt while the player looks at the other end of the road; a robot that
    // cannot go where it was dropped says why. DefenseBattle reaches it through DefensePlayerHUD.ShowCombatText and
    // ShowPlacementError; switched off, it shows nothing.
    public sealed class FeedbackController : MonoBehaviour
    {
        [SerializeField] FeedbackView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The battle's camera: the numbers and coins start over the enemies on screen")] Camera battleCamera;
        [SerializeField, Tooltip("The header's coin count the kill coins fly into")] RectTransform coinTarget;

        public event Action CoinLanded;
        const float EnemyHeadHeight = 1.8f;
        float usualHit;
        int shownCoreHealth = -1;

        public void ShowCombatText(CombatEvent evt)
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view || !isActiveAndEnabled || !sim.Options.hitEffects) return;
            var head = DefenseViews.World(evt.Position, EnemyHeadHeight);
            if ((evt.Kind == "hit" || evt.Kind == "projectile-hit") && evt.AppliedAmount > 0)
            {
                if (!GraphicsOptions.DamageEffects) return; // 데미지 이펙트 끔 (the Esc menu)
                float amount = evt.AppliedAmount; usualHit = usualHit <= 0 ? amount : Mathf.Lerp(usualHit, amount, .08f);
                view.Hit(evt.Target, head, amount, amount >= 6 && amount >= usualHit * 1.6f);
            }
            else if (evt.Kind == "reflect") // a reflector sent the hit back: over the robot that made it (knocked down, no damage)
                view.Say(head, "반사", new Color(1, .42f, .36f), 32, .8f, 60);
            else if (evt.Kind == "reflect-on")
                view.Say(head, "반사!", new Color(.8f, .97f, 1), 28, .7f, 50);
            else if (evt.Kind == "hold") // a tank's shield stopped an enemy on the road
                view.Say(head, "붙잡음", new Color(.86f, .74f, 1), 26, .6f, 44);
            else if (evt.Kind == "guard-break") // the guard is gone: the tank is knocked back, the ones it held walk on
                view.Say(head, "가드 붕괴!", DefenseHealthBars.KnockedColor, 36, 1.1f, 70, .8f);
            else if (evt.Kind == "blocked") // a centipede segment that is not its open end
                view.Say(head, "막힘", new Color(.62f, .7f, .82f), 28, .6f, 46);
            else if (evt.Kind == "killed" && sim.Setup.PlayerFlow && sim.KillCoins > 0 && battleCamera)
                view.FlyCoin(battleCamera.WorldToScreenPoint(head), sim.KillCoins); // a coin with "+n" flies into the header's coin count
        }
        public void ShowPlacementError(string reason) { if (view && isActiveAndEnabled) view.ShowToast("설치 불가능!\n" + reason); }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            if (shownCoreHealth >= 0 && sim.BaseHealth < shownCoreHealth) view.Flash();
            shownCoreHealth = sim.BaseHealth;
            view.AnimateFlash();
            view.AnimateFloaters(battleCamera);
            if (coinTarget && view.AnimateCoins(RectTransformUtility.WorldToScreenPoint(null, coinTarget.position))) CoinLanded?.Invoke();
        }
    }
}
