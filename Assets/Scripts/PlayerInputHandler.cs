using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Unified input handler combining Windows PC keyboard/mouse and Android touch controls.
    /// </summary>
    public sealed class PlayerInputHandler : MonoBehaviour
    {
        public Vector2 MoveAxis { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool RunHeld { get; private set; }
        public bool BrakeHeld { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool VehicleTogglePressed { get; private set; }
        public bool PausePressed { get; private set; }
        public bool InventoryPressed { get; private set; }
        public bool MapPressed { get; private set; }

        public bool TouchControlsEnabled { get; set; }
        public bool BlockGameplayInput { get; set; }

        public KeyCode InteractKey { get; set; } = KeyCode.E;
        public KeyCode VehicleKey { get; set; } = KeyCode.F;
        public KeyCode CargoKey { get; set; } = KeyCode.I;
        public KeyCode AltCargoKey { get; set; } = KeyCode.Tab;
        public KeyCode MapKey { get; set; } = KeyCode.M;
        public KeyCode BrakeKey { get; set; } = KeyCode.Space;
        public KeyCode RunKey { get; set; } = KeyCode.LeftShift;

        public InputBindingLabels GetCurrentBindingLabels() => BuildBindingLabels(TouchControlsEnabled);

        public InputBindingLabels BuildBindingLabels(bool touchMode)
        {
            if (touchMode)
            {
                return InputBindingLabels.AndroidTouchDefault;
            }

            return new InputBindingLabels(
                touchMode: false,
                moveLabel: "WASD / Arrows",
                cameraLabel: "Right-Mouse Drag",
                interactKey: FormatKeyLabel(InteractKey),
                vehicleKey: FormatKeyLabel(VehicleKey),
                cargoKey: FormatKeyLabel(CargoKey),
                mapKey: FormatKeyLabel(MapKey),
                brakeKey: FormatKeyLabel(BrakeKey),
                runKey: FormatKeyLabel(RunKey));
        }

        private static string FormatKeyLabel(KeyCode code)
        {
            return code switch
            {
                KeyCode.LeftShift or KeyCode.RightShift => "Shift",
                KeyCode.Space => "Space",
                _ => code.ToString().ToUpperInvariant()
            };
        }

        private Vector2 _touchMove;
        private Vector2 _touchLookQueued;
        private float _touchAccel;
        private float _touchSteer;
        private bool _touchLeftHeld;
        private bool _touchRightHeld;
        private bool _touchForwardHeld;
        private bool _touchReverseHeld;
        private bool _touchBrake;
        private bool _touchRun;
        private bool _touchInteractQueued;
        private bool _touchVehicleQueued;
        private bool _touchPauseQueued;

        private void Awake()
        {
            TouchControlsEnabled = Application.isMobilePlatform || Input.touchSupported;
        }

        private void Update()
        {
            bool esc = Input.GetKeyDown(KeyCode.Escape);
            PausePressed = esc || _touchPauseQueued;
            _touchPauseQueued = false;

            InventoryPressed = !esc && (Input.GetKeyDown(CargoKey) || Input.GetKeyDown(AltCargoKey));
            MapPressed = !esc && Input.GetKeyDown(MapKey);

            if (BlockGameplayInput)
            {
                MoveAxis = Vector2.zero;
                LookDelta = Vector2.zero;
                RunHeld = false;
                BrakeHeld = false;
                InteractPressed = false;
                VehicleTogglePressed = false;
                ClearTouchHolds();
                _touchLookQueued = Vector2.zero;
                _touchInteractQueued = false;
                _touchVehicleQueued = false;
                return;
            }

            float h = 0f;
            float v = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;

            Vector2 kbMove = Vector2.ClampMagnitude(new Vector2(h, v), 1f);
            float steerVal = (_touchRightHeld ? 1f : 0f) - (_touchLeftHeld ? 1f : 0f);
            if (Mathf.Abs(steerVal) < 0.01f) steerVal = _touchSteer;
            float accelVal = (_touchForwardHeld ? 1f : 0f) - (_touchReverseHeld ? 1f : 0f);
            if (Mathf.Abs(accelVal) < 0.01f) accelVal = _touchAccel;
            Vector2 touchVeh = new Vector2(steerVal, accelVal);
            Vector2 combinedTouch = touchVeh.sqrMagnitude > 0.001f ? touchVeh : _touchMove;
            MoveAxis = Vector2.ClampMagnitude(kbMove.sqrMagnitude > 0.001f ? kbMove : combinedTouch, 1f);

            RunHeld = Input.GetKey(RunKey) || Input.GetKey(KeyCode.RightShift) || _touchRun || _touchMove.magnitude > 0.85f;
            BrakeHeld = Input.GetKey(BrakeKey) || _touchBrake;

            Vector2 mouseLook = Vector2.zero;
            if (Input.GetMouseButton(1))
            {
                mouseLook = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2.4f;
            }
            LookDelta = mouseLook + _touchLookQueued;
            _touchLookQueued = Vector2.zero;

            InteractPressed = Input.GetKeyDown(InteractKey) || _touchInteractQueued;
            _touchInteractQueued = false;

            VehicleTogglePressed = Input.GetKeyDown(VehicleKey) || _touchVehicleQueued;
            _touchVehicleQueued = false;
        }

        public void SetTouchMove(Vector2 stick) => _touchMove = Vector2.ClampMagnitude(stick, 1f);
        public void AddTouchLook(Vector2 deltaPixels)
        {
            float norm = 1920f / Mathf.Max(640f, Screen.width);
            _touchLookQueued += deltaPixels * (0.16f * norm);
        }
        public void SetTouchSteer(float steer) => _touchSteer = Mathf.Clamp(steer, -1f, 1f);
        public void SetTouchAccel(float accel) => _touchAccel = Mathf.Clamp(accel, -1f, 1f);
        public void SetTouchLeft(bool held) => _touchLeftHeld = held;
        public void SetTouchRight(bool held) => _touchRightHeld = held;
        public void SetTouchForward(bool held) => _touchForwardHeld = held;
        public void SetTouchReverse(bool held) => _touchReverseHeld = held;
        public void SetTouchBrake(bool held) => _touchBrake = held;
        public void SetTouchRun(bool held) => _touchRun = held;
        public void ClearTouchHolds()
        {
            _touchMove = Vector2.zero;
            _touchAccel = 0f;
            _touchSteer = 0f;
            _touchLeftHeld = false;
            _touchRightHeld = false;
            _touchForwardHeld = false;
            _touchReverseHeld = false;
            _touchBrake = false;
            _touchRun = false;
        }
        public void TriggerTouchInteract() => _touchInteractQueued = true;
        public void TriggerTouchVehicle() => _touchVehicleQueued = true;
        public void TriggerTouchPause() => _touchPauseQueued = true;
    }
}
