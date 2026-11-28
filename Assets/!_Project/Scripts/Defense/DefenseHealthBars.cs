using UnityEngine;

namespace CodingGame.Defense
{
    // The bars' shared colours. Every health bar is a world object since 2026-11-28 (DefenseWorldBar: robots, the tank's guard,
    // enemies); the enemies' pooled UI bars that lived here trailed their enemies by a frame while the camera panned.
    // ponytail: kept by this name because DefensePlayerHUD.cs uses KnockedColor and is being rewritten on another branch; fold
    // these into DefenseWorldBar once that lands.
    public static class DefenseHealthBars
    {
        // The tank's guard bar (2026-11-26, DefenseActorView.ShowTank) and its knocked-back red.
        public static readonly Color GuardColor = new Color(.78f, .62f, 1), KnockedColor = new Color(.95f, .38f, .34f);
    }
}
