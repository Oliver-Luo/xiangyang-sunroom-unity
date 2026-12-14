using ByteDance.PICO.SpatialAdapter;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using XiangYang.Sim;
using XiangYang.Visual;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace XiangYang.Input
{
    /// <summary>
    /// Zero-GC SpatialAdapter EnhancedTouch + SpatialInputSupport input controller for 《向阳》.
    /// Handles 3D glass button taps, continuous Date (1..365) & Time (06:00..19:00) pinch-scrubbing,
    /// and floating HUD deck repositioning.
    /// </summary>
    public sealed class XiangYangInputController : MonoBehaviour
    {
        public XiangYangController controller;

        private struct ActiveDrag
        {
            public bool active;
            public int interactionId;
            public XiangYangInteractable target;
            public Vector3 startPointerWorld;
            public Vector3 startHudWorldPos;
            public bool movedPastTapThreshold;
        }

        private const int MaxSimultaneousDrags = 8;
        private const float TapDragThresholdMeters = 0.026f;

        private readonly ActiveDrag[] _drags = new ActiveDrag[MaxSimultaneousDrags];

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            CancelAllDrags();
            EnhancedTouchSupport.Disable();
        }

        private void Update()
        {
            if (controller == null || !controller.IsInitialized)
                return;

            var activeTouches = Touch.activeTouches;
            int touchCount = activeTouches.Count;
            for (int i = 0; i < touchCount; ++i)
            {
                SpatialInputState state = SpatialInputSupport.GetInputState(activeTouches[i]);
                int id = state.interactionId;
                if (id < 0) continue;

                switch (state.phase)
                {
                    case TouchPhase.Began:
                        HandleBegan(state, id);
                        break;
                    case TouchPhase.Moved:
                        HandleMoved(state, id);
                        break;
                    case TouchPhase.Ended:
                        HandleEnded(state, id, canceled: false);
                        break;
                    case TouchPhase.Canceled:
                    case TouchPhase.None:
                        HandleEnded(state, id, canceled: true);
                        break;
                }
            }
        }

        private int FindDragSlot(int interactionId)
        {
            for (int i = 0; i < MaxSimultaneousDrags; ++i)
            {
                if (_drags[i].active && _drags[i].interactionId == interactionId)
                    return i;
            }
            return -1;
        }

        private int AllocateDragSlot()
        {
            for (int i = 0; i < MaxSimultaneousDrags; ++i)
            {
                if (!_drags[i].active)
                    return i;
            }
            return -1;
        }

        private void HandleBegan(in SpatialInputState state, int interactionId)
        {
            GameObject hitGo = state.targetObject;
            if (hitGo == null)
                hitGo = SpatialInputSupport.GetTargetObject(interactionId);

            if (hitGo == null)
                return;

            XiangYangInteractable interactable = hitGo.GetComponentInParent<XiangYangInteractable>();
            if (interactable == null || !interactable.enabled)
                return;

            int existing = FindDragSlot(interactionId);
            if (existing >= 0)
                HandleEnded(state, interactionId, canceled: true);

            int slot = AllocateDragSlot();
            if (slot < 0)
                return;

            Vector3 hudStart = controller.hudRoot != null ? controller.hudRoot.position : Vector3.zero;
            _drags[slot] = new ActiveDrag
            {
                active = true,
                interactionId = interactionId,
                target = interactable,
                startPointerWorld = state.currentPosition,
                startHudWorldPos = hudStart,
                movedPastTapThreshold = false
            };

            // Immediate tap-to-seek responsiveness on Date / Time scrubber rails (0 B GC continuous drag path!)
            if (interactable.kind == InteractableKind.DateScrubber)
            {
                controller.SetAutoPlay(false);
                controller.BeginScrubDrag();
                ScrubDateFromWorldPoint(state.currentPosition);
            }
            else if (interactable.kind == InteractableKind.TimeScrubber)
            {
                controller.SetAutoPlay(false);
                controller.BeginScrubDrag();
                ScrubTimeFromWorldPoint(state.currentPosition);
            }
        }

        private void HandleMoved(in SpatialInputState state, int interactionId)
        {
            int slot = FindDragSlot(interactionId);
            if (slot < 0 || _drags[slot].target == null)
                return;

            ref ActiveDrag drag = ref _drags[slot];
            Vector3 delta = state.currentPosition - drag.startPointerWorld;
            if (delta.magnitude >= TapDragThresholdMeters)
                drag.movedPastTapThreshold = true;

            switch (drag.target.kind)
            {
                case InteractableKind.DateScrubber:
                    ScrubDateFromWorldPoint(state.currentPosition);
                    break;

                case InteractableKind.TimeScrubber:
                    ScrubTimeFromWorldPoint(state.currentPosition);
                    break;

                case InteractableKind.GrabHudHandle:
                    controller.MoveHudPanel(drag.startHudWorldPos + delta);
                    break;
            }
        }

        private void HandleEnded(in SpatialInputState state, int interactionId, bool canceled)
        {
            int slot = FindDragSlot(interactionId);
            if (slot < 0)
                return;

            ActiveDrag drag = _drags[slot];
            _drags[slot].active = false;
            _drags[slot].target = null;

            if (drag.target != null &&
                (drag.target.kind == InteractableKind.DateScrubber || drag.target.kind == InteractableKind.TimeScrubber))
            {
                if (!HasAnyActiveScrubberDrag())
                    controller.EndScrubDrag();
                return;
            }

            if (canceled || drag.target == null || drag.movedPastTapThreshold)
                return;

            switch (drag.target.kind)
            {
                case InteractableKind.BtnCity:
                    controller.CycleCity();
                    break;
                case InteractableKind.BtnOrientation:
                    controller.CycleOrientation();
                    break;
                case InteractableKind.BtnOcclusion:
                    controller.CycleOcclusion();
                    break;
                case InteractableKind.BtnAutoPlay:
                    controller.ToggleAutoPlay();
                    break;
                case InteractableKind.BtnToggleSpace:
                    controller.ToggleSpaceMode("ui_button");
                    break;
                case InteractableKind.BtnTermWinter:
                    controller.SetAutoPlay(false);
                    controller.SetDayOfYear(XiangYangConstants.DayWinterSolstice);
                    break;
                case InteractableKind.BtnTermSpring:
                    controller.SetAutoPlay(false);
                    controller.SetDayOfYear(XiangYangConstants.DaySpringEquinox);
                    break;
                case InteractableKind.BtnTermSummer:
                    controller.SetAutoPlay(false);
                    controller.SetDayOfYear(XiangYangConstants.DaySummerSolstice);
                    break;
                case InteractableKind.BtnTermAutumn:
                    controller.SetAutoPlay(false);
                    controller.SetDayOfYear(XiangYangConstants.DayAutumnEquinox);
                    break;
                case InteractableKind.BtnSolsticeToggle:
                    controller.ToggleSolsticeCompare();
                    break;
            }
        }

        private void ScrubDateFromWorldPoint(Vector3 worldPos)
        {
            if (controller.dateTrackTr == null) return;
            Vector3 local = controller.dateTrackTr.InverseTransformPoint(worldPos);
            float u = Mathf.Clamp01(local.x + 0.5f);
            int day = Mathf.Clamp(Mathf.RoundToInt(1f + u * (XiangYangConstants.DaysInYear - 1)), 1, XiangYangConstants.DaysInYear);
            controller.SetDayOfYear(day);
        }

        private void ScrubTimeFromWorldPoint(Vector3 worldPos)
        {
            if (controller.timeTrackTr == null) return;
            Vector3 local = controller.timeTrackTr.InverseTransformPoint(worldPos);
            float u = Mathf.Clamp01(local.x + 0.5f);
            float hour = Mathf.Lerp(XiangYangConstants.MinScrubHour, XiangYangConstants.MaxScrubHour, u);
            controller.SetBeijingHour(hour);
        }

        private bool HasAnyActiveScrubberDrag()
        {
            for (int i = 0; i < MaxSimultaneousDrags; ++i)
            {
                if (_drags[i].active && _drags[i].target != null &&
                    (_drags[i].target.kind == InteractableKind.DateScrubber || _drags[i].target.kind == InteractableKind.TimeScrubber))
                    return true;
            }
            return false;
        }

        private void CancelAllDrags()
        {
            bool hadScrubber = HasAnyActiveScrubberDrag();
            for (int i = 0; i < MaxSimultaneousDrags; ++i)
            {
                _drags[i].active = false;
                _drags[i].target = null;
            }
            if (hadScrubber && controller != null)
                controller.EndScrubDrag();
        }
    }
}
