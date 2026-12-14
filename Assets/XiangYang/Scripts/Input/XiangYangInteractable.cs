using UnityEngine;

namespace XiangYang.Input
{
    public enum InteractableKind
    {
        None = 0,
        BtnCity = 1,
        BtnOrientation = 2,
        BtnOcclusion = 3,
        BtnAutoPlay = 4,
        BtnToggleSpace = 5,
        BtnTermWinter = 6,
        BtnTermSpring = 7,
        BtnTermSummer = 8,
        BtnTermAutumn = 9,
        DateScrubber = 10,
        TimeScrubber = 11,
        GrabHudHandle = 12,
        BtnSolsticeToggle = 13
    }

    public sealed class XiangYangInteractable : MonoBehaviour
    {
        public InteractableKind kind;
    }
}
