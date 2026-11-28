using UnityEngine;

namespace CodingGame.StageMap
{
    // The developer keys line's controller (StageDevUI): the line shows in developer mode only (opened on the title; the map's
    // Z and Q keys work then, StageMapController).
    public sealed class StageDevController : MonoBehaviour
    {
        [SerializeField] StageDevView view;
        void Start() { if (view) view.Show(GameFlow.Developer); }
    }
}
