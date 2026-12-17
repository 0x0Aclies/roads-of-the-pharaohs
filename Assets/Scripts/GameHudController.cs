using System;
using System.Collections.Generic;
using Game.Presentation.UnityRuntime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadsOfThePharaohs
{
    public struct InteractionContext
    {
        public bool HasAction;
        public string PcPrompt;
        public string TouchVerb;
        public bool CanQuickBoard;
        public string QuickBoardVerb;
    }

    /// <summary>
    /// Complete Ancient Egyptian HUD, adaptive Mission Tracker, 4-hold Inventory & Cargo UI,
    /// Travel Overview map, Main/Pause/Settings/Controls menus, notification queue, and safe-area controls.
    /// Updates HUD widgets via StateVersion dirty checks rather than rebuilding text every frame.
    /// </summary>
    public sealed class GameHudController : MonoBehaviour
    {
        private enum ModalKind
        {
            None = 0,
            MainMenu = 1,
            MissionBoard = 2,
            CityMarket = 3,
            WarehouseDelivery = 4,
            LivestockPen = 5,
            MilitaryPost = 6,
            HarborTransfer = 7,
            Inventory = 8,
            TravelMap = 9,
            Settings = 10,
            ControlsGuide = 11,
            PauseMenu = 12,
            ConfirmRestart = 13,
            ConfirmMainMenu = 14
        }

        private sealed class ToastEntry
        {
            public GameObject Root;
            public Image Bg;
            public Outline Border;
            public Text Label;
            public float RemainingSeconds;
        }

        private sealed class TouchJoystickZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public PlayerInputHandler InputTarget;
            public RectTransform Knob;
            private const float Radius = 74f;
            private int _activePointerId = -1;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_activePointerId != -1 && _activePointerId != eventData.pointerId) return;
                _activePointerId = eventData.pointerId;
                UpdateStick(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (_activePointerId != eventData.pointerId) return;
                UpdateStick(eventData);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (_activePointerId != eventData.pointerId) return;
                ResetStick();
            }

            private void OnDisable() => ResetStick();

            private void ResetStick()
            {
                _activePointerId = -1;
                InputTarget?.SetTouchMove(Vector2.zero);
                if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            }

            private void UpdateStick(PointerEventData eventData)
            {
                var rt = (RectTransform)transform;
                Camera cam = eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, cam, out Vector2 local))
                {
                    Vector2 clamped = Vector2.ClampMagnitude(local, Radius);
                    if (Knob != null) Knob.anchoredPosition = clamped;
                    InputTarget?.SetTouchMove(clamped / Radius);
                }
            }
        }

        private sealed class TouchCameraDragZone : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IPointerUpHandler
        {
            public PlayerInputHandler InputTarget;
            private int _activePointerId = -1;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_activePointerId == -1) _activePointerId = eventData.pointerId;
            }

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (_activePointerId == -1) _activePointerId = eventData.pointerId;
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (_activePointerId == -1) _activePointerId = eventData.pointerId;
                if (_activePointerId != eventData.pointerId) return;
                InputTarget?.AddTouchLook(eventData.delta);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (_activePointerId == eventData.pointerId) _activePointerId = -1;
            }

            private void OnDisable() => _activePointerId = -1;
        }

        private sealed class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action<bool> OnHoldChanged;
            private int _activePointerId = -1;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_activePointerId != -1 && _activePointerId != eventData.pointerId) return;
                _activePointerId = eventData.pointerId;
                OnHoldChanged?.Invoke(true);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (_activePointerId != eventData.pointerId) return;
                _activePointerId = -1;
                OnHoldChanged?.Invoke(false);
            }

            private void OnDisable()
            {
                if (_activePointerId != -1)
                {
                    _activePointerId = -1;
                    OnHoldChanged?.Invoke(false);
                }
            }
        }

        private RoadsOfThePharaohsGame _game;
        private PlayerInputHandler _input;
        private VisualAssetCatalog _catalog;
        private CardVisualCatalog _cardArt;
        private Font _font;
        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _safeRoot;
        private Rect _lastSafeArea;
        private int _lastScreenW;
        private int _lastScreenH;

        // Top Bar
        private GameObject _hudGameplayRoot;
        private Text _cityBadgeText;
        private Text _treasuryText;
        private RectTransform _topHoldFillRt;
        private Image _topHoldFillImg;
        private Text _topHoldBarText;
        private Text _btnCargoLabel;
        private Text _btnMapLabel;

        // Collapsible Mission Tracker
        private RectTransform _trackerRect;
        private GameObject _trackerBodyGo;
        private GameObject _trackerArtGo;
        private Image _trackerArtImg;
        private RectTransform _trackerRouteRt;
        private RectTransform _trackerStepRt;
        private Text _trackerTitleText;
        private Text _trackerToggleBtnText;
        private Text _trackerRouteText;
        private Text _trackerStepText;
        private RectTransform _trackerFillRt;
        private Image _trackerFillImg;
        private Text _trackerBarText;
        private bool _trackerCollapsed;

        // Contextual prompt & stacked notifications
        private GameObject _pcPromptBox;
        private Text _pcPromptText;
        private readonly List<ToastEntry> _toastSlots = new List<ToastEntry>(2);

        // Modal framework
        private GameObject _modalBackdrop;
        private GameObject _modalRoot;
        private Text _modalTitleText;
        private Text _modalBodyText;
        private RectTransform _modalListScrollRect;
        private Transform _modalListContainer;
        private RectTransform _modalCustomContainer;
        private readonly List<GameObject> _modalDynamicItems = new List<GameObject>();

        // Touch Controls
        private GameObject _touchRoot;
        private GameObject _touchFootRoot;
        private GameObject _touchVehicleRoot;
        private RectTransform _touchJoystickRt;
        private Button _touchInteractBtn;
        private Text _touchInteractText;
        private GameObject _touchQuickBoardGo;
        private Text _touchQuickBoardText;
        private RectTransform _touchQuickBoardRt;
        private RectTransform _touchExitVehicleRt;

        // Top bar spotlight references
        private RectTransform _btnCargoRt;
        private RectTransform _btnMapRt;
        private RectTransform _btnMissionsRt;

        // Pharaoh's Guide UI & Spotlight
        private UiSpotlightController _spotlight;
        private RectTransform _modalRootRt;
        private RectTransform _guidePanelRt;
        private GameObject _guideBodyGo;
        private Text _guideStageText;
        private Text _guideStepBadgeText;
        private Text _guideInstructionText;
        private Text _guideActionText;
        private Button _guideSkipBtn;
        private Text _guideCollapseBtnText;
        private bool _guideCollapsed;
        private bool _cachedGuideDocked;
        private readonly Dictionary<GuideUiControlId, RectTransform> _modalSpotlightTargets = new Dictionary<GuideUiControlId, RectTransform>();

        // Dirty-check caches
        private ModalKind _activeModal = ModalKind.MainMenu;
        private ModalKind _settingsReturnModal = ModalKind.MainMenu;
        private CityId _modalCity = CityId.Thebes;
        private int _cachedStateVersion = -1;
        private CityId _cachedCity = (CityId)(-1);
        private TransportMode _cachedMode = (TransportMode)(-1);
        private int _cachedTimerSec = -1;
        private bool _cachedTouchMode;
        private string _cachedPcPrompt = string.Empty;
        private string _cachedTouchVerb = string.Empty;
        private bool _cachedHasAction;
        private bool _cachedCanQuickBoard;
        private string _cachedQuickVerb = string.Empty;

        public NavigationGuideUi Navigation { get; private set; }
        public bool IsModalOpen => _activeModal != ModalKind.None;
        public bool IsInMainMenu => _activeModal == ModalKind.MainMenu;
        public bool IsMarketOpen => _activeModal == ModalKind.CityMarket;
        public bool IsInventoryOpen => _activeModal == ModalKind.Inventory;
        public bool IsMissionBoardOpen => _activeModal == ModalKind.MissionBoard;
        public bool IsWarehouseOpen => _activeModal == ModalKind.WarehouseDelivery;
        public bool IsStationDialogOpen => _activeModal == ModalKind.LivestockPen || _activeModal == ModalKind.MilitaryPost || _activeModal == ModalKind.HarborTransfer;

        public void Initialize(RoadsOfThePharaohsGame game, PlayerInputHandler input)
        {
            _game = game;
            _input = input;
            _catalog = VisualAssetCatalog.Instance;
            _cardArt = CardVisualCatalog.Instance;
            if (_cardArt != null)
            {
                Debug.Log($"[CardVisualCatalog] Loaded {_cardArt.CountLoadedSprites()}/20 card illustrations.");
            }
            _font = EgyptianUiTheme.ResolveFont();
            bool touchPref = _input != null && _input.TouchControlsEnabled;
            bool largePref = _game != null && _game.Settings != null && _game.Settings.LargeText;
            EgyptianUiTheme.FontSizeBoost = (touchPref ? 5 : 2) + (largePref ? 4 : 0);
            EnsureEventSystem();
            BuildUi();
            ApplySettings(_game.Settings);
            OpenMainMenu();
        }

        public void RefreshGuideUi(in GuideActiveInstruction guide)
        {
            if (_guidePanelRt == null) return;

            bool systemMenu = _activeModal == ModalKind.MainMenu
                || _activeModal == ModalKind.PauseMenu
                || _activeModal == ModalKind.Settings
                || _activeModal == ModalKind.ControlsGuide
                || _activeModal == ModalKind.ConfirmRestart
                || _activeModal == ModalKind.ConfirmMainMenu
                || (_activeModal == ModalKind.TravelMap && _settingsReturnModal == ModalKind.MainMenu);

            bool showPanel = guide.IsVisible && !systemMenu;
            if (_guidePanelRt.gameObject.activeSelf != showPanel)
            {
                _guidePanelRt.gameObject.SetActive(showPanel);
            }

            if (showPanel)
            {
                bool dockedAboveModal = IsModalOpen;
                if (_cachedGuideDocked != dockedAboveModal || _guidePanelRt.gameObject.activeSelf)
                {
                    _cachedGuideDocked = dockedAboveModal;
                    UpdateGuidePanelLayout(dockedAboveModal);
                }

                string badge = guide.IsTutorialActive && guide.TotalSteps > 0
                    ? $"Step {guide.StepNumber}/{guide.TotalSteps}"
                    : (guide.Mode == GuidanceMode.Hint ? "HINT" : "GUIDE");

                if (_guideStageText != null)
                {
                    _guideStageText.text = _guideCollapsed ? guide.InstructionText : guide.StageTitle;
                }
                if (_guideStepBadgeText != null) _guideStepBadgeText.text = badge;
                if (_guideInstructionText != null) _guideInstructionText.text = guide.InstructionText;
                if (_guideActionText != null)
                {
                    string extra = string.IsNullOrEmpty(guide.ActionHintText) ? guide.WhyItMattersText : guide.ActionHintText;
                    string controlBadge = FormatGuideControlSummary(in guide);
                    _guideActionText.text = string.IsNullOrEmpty(controlBadge)
                        ? extra
                        : $"CONTROL: {controlBadge}\n{extra}";
                }
                if (_guideSkipBtn != null)
                {
                    _guideSkipBtn.gameObject.SetActive(guide.IsTutorialActive && !guide.IsPaused);
                }
            }

            bool showSpotlight = guide.UseSpotlight && !systemMenu && !guide.IsPaused;
            RectTransform targetRt = showSpotlight ? ResolveSpotlightTarget(guide.SpotlightControl) : null;
            _spotlight?.SetTarget(showSpotlight && targetRt != null, targetRt, dimBackdrop: IsModalOpen);
        }

        private string FormatGuideControlSummary(in GuideActiveInstruction guide)
        {
            if (_input == null) return string.Empty;
            var b = _input.GetCurrentBindingLabels();
            return guide.SpotlightControl switch
            {
                GuideUiControlId.MoveControls => $"{b.MoveLabel} + {b.CameraLabel}",
                GuideUiControlId.InteractAction => b.InteractKey,
                GuideUiControlId.VehicleToggleAction => b.VehicleKey,
                GuideUiControlId.HudCargoButton => b.CargoKey,
                GuideUiControlId.HudMapButton => b.MapKey,
                GuideUiControlId.HudMissionsButton => "MISSIONS button",
                GuideUiControlId.MarketBuyPrimary => "Highlighted +1 Buy button",
                GuideUiControlId.InventoryTransferToCart => "Highlighted -> Cart button",
                GuideUiControlId.InventoryTransferToBoat => "Highlighted -> Boat button",
                GuideUiControlId.StationDeliverButton => "Highlighted Deliver / Travel button",
                GuideUiControlId.StationCollectButton => "Highlighted Collect / Muster button",
                GuideUiControlId.MissionBoardAccept => "Highlighted Accept Contract button",
                _ => guide.TargetKind == GuideTargetKind.OxCart || guide.TargetKind == GuideTargetKind.NileBoat
                    ? $"{b.MoveLabel} · Brake: {b.BrakeKey}"
                    : $"{b.MoveLabel} · Interact: {b.InteractKey}"
            };
        }

        private void UpdateGuidePanelLayout(bool dockedAboveModal)
        {
            if (_guidePanelRt == null) return;
            if (dockedAboveModal)
            {
                // Dock horizontally centered above shifted modal dialog
                _guidePanelRt.anchorMin = new Vector2(0.5f, 1f);
                _guidePanelRt.anchorMax = new Vector2(0.5f, 1f);
                _guidePanelRt.offsetMin = new Vector2(-540f, _guideCollapsed ? -72f : -126f);
                _guidePanelRt.offsetMax = new Vector2(540f, -12f);
            }
            else
            {
                // Dock cleanly at Top-Right below TopBar during active 3D gameplay
                _guidePanelRt.anchorMin = new Vector2(1f, 1f);
                _guidePanelRt.anchorMax = new Vector2(1f, 1f);
                _guidePanelRt.offsetMin = new Vector2(-516f, _guideCollapsed ? -130f : -280f);
                _guidePanelRt.offsetMax = new Vector2(-18f, -74f);
            }

            if (_guideBodyGo != null)
            {
                _guideBodyGo.SetActive(!_guideCollapsed);
            }
            if (_guideCollapseBtnText != null)
            {
                _guideCollapseBtnText.text = _guideCollapsed ? "+" : "-";
            }
        }

        private void ToggleGuideCollapsed()
        {
            _guideCollapsed = !_guideCollapsed;
            UpdateGuidePanelLayout(IsModalOpen);
            _game?.PlayUiClick();
        }

        private RectTransform ResolveSpotlightTarget(GuideUiControlId id)
        {
            if (id == GuideUiControlId.None) return null;
            if (_modalSpotlightTargets.TryGetValue(id, out var modalRt) && modalRt != null && modalRt.gameObject.activeInHierarchy)
            {
                return modalRt;
            }

            return id switch
            {
                GuideUiControlId.HudCargoButton => _btnCargoRt,
                GuideUiControlId.HudMapButton => _btnMapRt,
                GuideUiControlId.HudMissionsButton => _btnMissionsRt,
                GuideUiControlId.MoveControls => _touchJoystickRt,
                GuideUiControlId.InteractAction => _input != null && _input.TouchControlsEnabled && _touchInteractBtn != null
                    ? _touchInteractBtn.GetComponent<RectTransform>()
                    : (_pcPromptBox != null && _pcPromptBox.activeInHierarchy ? _pcPromptBox.GetComponent<RectTransform>() : null),
                GuideUiControlId.VehicleToggleAction => (_touchQuickBoardGo != null && _touchQuickBoardGo.activeInHierarchy)
                    ? _touchQuickBoardRt
                    : (_touchExitVehicleRt != null && _touchExitVehicleRt.gameObject.activeInHierarchy ? _touchExitVehicleRt : null),
                _ => null
            };
        }

        public void ApplySettings(GameSettingsData settings)
        {
            if (settings == null || _scaler == null) return;
            float s = Mathf.Clamp(settings.UiScale, 0.85f, 1.15f);
            _scaler.referenceResolution = new Vector2(1920f / s, 1080f / s);

            int boost = ((_input != null && _input.TouchControlsEnabled) ? 5 : 2) + (settings.LargeText ? 4 : 0);
            EgyptianUiTheme.FontSizeBoost = boost;
            SetTextMaxSize(_trackerStepText, 16 + boost);
            SetTextMaxSize(_guideInstructionText, 16 + boost);
            SetTextMaxSize(_guideActionText, 14 + boost);
            SetTextMaxSize(_modalTitleText, 25 + boost);
            SetTextMaxSize(_modalBodyText, 17 + boost);
            SetTextMaxSize(_pcPromptText, 20 + boost);
        }

        private static void SetTextMaxSize(Text t, int maxSize)
        {
            if (t == null) return;
            t.fontSize = maxSize;
            t.resizeTextMaxSize = maxSize;
            t.resizeTextMinSize = Mathf.Max(12, maxSize - 6);
        }

        public void ShowToast(string msg, float seconds = 3.2f) => ShowToast(msg, ToastKind.Info, seconds);

        public void ShowToast(string msg, ToastKind kind, float seconds = 3.2f)
        {
            if (string.IsNullOrEmpty(msg) || _toastSlots.Count == 0) return;

            ToastEntry slot = null;
            for (int i = 0; i < _toastSlots.Count; i++)
            {
                if (!_toastSlots[i].Root.activeSelf)
                {
                    slot = _toastSlots[i];
                    break;
                }
            }
            if (slot == null)
            {
                // Shift slot 1 -> slot 0 and reuse slot 1
                var top = _toastSlots[0];
                var bottom = _toastSlots[1];
                top.Label.text = bottom.Label.text;
                top.Bg.color = bottom.Bg.color;
                top.Border.effectColor = bottom.Border.effectColor;
                top.RemainingSeconds = bottom.RemainingSeconds;
                top.Root.SetActive(true);
                slot = bottom;
            }

            Color bgTint = kind switch
            {
                ToastKind.Success => new Color(0.14f, 0.30f, 0.16f, 0.95f),
                ToastKind.Warning => new Color(0.40f, 0.15f, 0.11f, 0.95f),
                _ => EgyptianUiTheme.DarkBrownBg
            };
            Color border = kind switch
            {
                ToastKind.Success => new Color(0.44f, 0.85f, 0.48f, 1f),
                ToastKind.Warning => new Color(0.95f, 0.46f, 0.30f, 1f),
                _ => EgyptianUiTheme.GoldAccent
            };

            slot.Bg.color = bgTint;
            slot.Border.effectColor = border;
            slot.Label.text = msg;
            slot.RemainingSeconds = seconds;
            slot.Root.SetActive(true);
        }

        public void OpenMainMenu()
        {
            _activeModal = ModalKind.MainMenu;
            _settingsReturnModal = ModalKind.MainMenu;
            _game?.SetShowcaseMode(true);
            RefreshModal();
        }

        public void OpenStationModal(CityId city, StationKind kind)
        {
            _modalCity = city;
            _activeModal = kind switch
            {
                StationKind.MissionBoard => ModalKind.MissionBoard,
                StationKind.CityMarket => ModalKind.CityMarket,
                StationKind.WarehouseDelivery => ModalKind.WarehouseDelivery,
                StationKind.LivestockPen => ModalKind.LivestockPen,
                StationKind.MilitaryPost => ModalKind.MilitaryPost,
                StationKind.HarborTransfer => ModalKind.HarborTransfer,
                _ => ModalKind.MissionBoard
            };
            _game?.SetShowcaseMode(false);
            RefreshModal();
        }

        public void OpenMissionBoard()
        {
            _modalCity = _game != null ? _game.GetCurrentCity() : CityId.Thebes;
            _activeModal = ModalKind.MissionBoard;
            RefreshModal();
        }

        public void ToggleInventoryModal()
        {
            if (IsInMainMenu) return;
            _activeModal = _activeModal == ModalKind.Inventory ? ModalKind.None : ModalKind.Inventory;
            RefreshModal();
        }

        public void ToggleTravelMapModal()
        {
            if (_activeModal == ModalKind.TravelMap)
            {
                _activeModal = _settingsReturnModal == ModalKind.MainMenu && IsInMainMenu ? ModalKind.MainMenu : ModalKind.None;
                RefreshModal();
                return;
            }
            _settingsReturnModal = IsInMainMenu ? ModalKind.MainMenu : ModalKind.None;
            _activeModal = ModalKind.TravelMap;
            RefreshModal();
        }

        public void HandleEscapeOrPause()
        {
            if (_activeModal == ModalKind.MainMenu) return;
            if (_activeModal == ModalKind.Settings || _activeModal == ModalKind.ControlsGuide || _activeModal == ModalKind.TravelMap)
            {
                _activeModal = _settingsReturnModal;
                RefreshModal();
                return;
            }
            if (_activeModal == ModalKind.ConfirmRestart || _activeModal == ModalKind.ConfirmMainMenu)
            {
                _activeModal = ModalKind.PauseMenu;
                RefreshModal();
                return;
            }
            if (_activeModal != ModalKind.None)
            {
                CloseModal();
                return;
            }
            _settingsReturnModal = ModalKind.PauseMenu;
            _activeModal = ModalKind.PauseMenu;
            RefreshModal();
        }

        public void CloseModal()
        {
            _activeModal = ModalKind.None;
            _game?.SetShowcaseMode(false);
            RefreshModal();
        }

        public void ForceHudRefresh()
        {
            _cachedStateVersion = -1;
        }

        public void RefreshHud(
            PharaohRoadSession session,
            CityId currentCity,
            TransportMode mode,
            InteractionContext ctx)
        {
            if (session == null) return;

            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH || Screen.safeArea != _lastSafeArea)
            {
                _lastScreenW = Screen.width;
                _lastScreenH = Screen.height;
                _lastSafeArea = Screen.safeArea;
                EgyptianUiTheme.ApplySafeArea(_safeRoot);
            }

            bool showHudRoot = !IsInMainMenu && !(_settingsReturnModal == ModalKind.MainMenu && IsModalOpen);
            bool inGameplay = !IsModalOpen;
            if (_hudGameplayRoot != null && _hudGameplayRoot.activeSelf != showHudRoot)
            {
                _hudGameplayRoot.SetActive(showHudRoot);
            }

            Navigation?.SetVisible(inGameplay);

            // Timed toast decay
            float dt = UnityEngine.Time.deltaTime;
            for (int i = 0; i < _toastSlots.Count; i++)
            {
                var t = _toastSlots[i];
                if (!t.Root.activeSelf) continue;
                t.RemainingSeconds -= dt;
                if (t.RemainingSeconds <= 0f) t.Root.SetActive(false);
            }

            // Touch vs PC adaptive top bar labels + touch root state
            bool touchOn = _input.TouchControlsEnabled;
            if (_cachedTouchMode != touchOn)
            {
                _cachedTouchMode = touchOn;
                if (_btnCargoLabel != null) _btnCargoLabel.text = touchOn ? "CARGO" : "CARGO [I]";
                if (_btnMapLabel != null) _btnMapLabel.text = touchOn ? "MAP" : "MAP [M]";
            }

            if (_touchRoot != null)
            {
                bool showTouch = touchOn && inGameplay;
                if (_touchRoot.activeSelf != showTouch) _touchRoot.SetActive(showTouch);
                if (showTouch)
                {
                    bool onFoot = mode == TransportMode.OnFoot;
                    if (_touchFootRoot.activeSelf != onFoot) _touchFootRoot.SetActive(onFoot);
                    if (_touchVehicleRoot.activeSelf != !onFoot) _touchVehicleRoot.SetActive(!onFoot);
                }
            }

            // Contextual interaction UI (only update on change)
            if (_pcPromptBox != null)
            {
                bool showPc = !touchOn && inGameplay && ctx.HasAction && !string.IsNullOrEmpty(ctx.PcPrompt);
                if (_pcPromptBox.activeSelf != showPc) _pcPromptBox.SetActive(showPc);
                if (showPc && _cachedPcPrompt != ctx.PcPrompt)
                {
                    _cachedPcPrompt = ctx.PcPrompt;
                    _pcPromptText.text = ctx.PcPrompt;
                }
            }

            if (_touchInteractBtn != null &&
                (_cachedHasAction != ctx.HasAction || _cachedTouchVerb != ctx.TouchVerb || _cachedMode != mode))
            {
                _cachedHasAction = ctx.HasAction;
                _cachedTouchVerb = ctx.TouchVerb;
                bool activeUse = mode == TransportMode.OnFoot && ctx.HasAction;
                _touchInteractBtn.interactable = activeUse;
                _touchInteractText.text = activeUse && !string.IsNullOrEmpty(ctx.TouchVerb) ? ctx.TouchVerb : "USE";
                _touchInteractBtn.gameObject.SetActive(mode == TransportMode.OnFoot);
            }

            if (_touchQuickBoardGo != null &&
                (_cachedCanQuickBoard != ctx.CanQuickBoard || _cachedQuickVerb != ctx.QuickBoardVerb || _cachedMode != mode))
            {
                _cachedCanQuickBoard = ctx.CanQuickBoard;
                _cachedQuickVerb = ctx.QuickBoardVerb;
                bool showQuick = mode == TransportMode.OnFoot && ctx.CanQuickBoard;
                _touchQuickBoardGo.SetActive(showQuick);
                if (showQuick && _touchQuickBoardText != null)
                {
                    _touchQuickBoardText.text = ctx.QuickBoardVerb;
                }
            }

            // Countdown timer check (integer seconds only)
            var activeSt = session.ActiveMissionState;
            var activeDef = session.ActiveMissionDef;
            int timerSec = (activeDef != null && activeSt != null && activeDef.TimeLimitSeconds > 0f && activeSt.Status == MissionStatus.Active)
                ? Mathf.CeilToInt(activeSt.RemainingSeconds)
                : -1;

            // Dirty-check HUD data widgets so steady frames perform zero string allocations
            if (_cachedStateVersion != session.StateVersion ||
                _cachedCity != currentCity ||
                _cachedMode != mode ||
                _cachedTimerSec != timerSec)
            {
                _cachedStateVersion = session.StateVersion;
                _cachedCity = currentCity;
                _cachedMode = mode;
                _cachedTimerSec = timerSec;

                UpdateTopBarStats(session, currentCity, mode);
                UpdateMissionTracker(session, currentCity, timerSec);
            }

            _input.BlockGameplayInput = IsModalOpen;
        }

        private void UpdateTopBarStats(PharaohRoadSession session, CityId currentCity, TransportMode mode)
        {
            if (_cityBadgeText != null)
            {
                _cityBadgeText.text = KingdomCatalog.GetCity(currentCity).DisplayName.ToUpperInvariant();
            }
            if (_treasuryText != null)
            {
                _treasuryText.text = $"{session.MoneyDeben} Deben";
            }

            CargoHold activeHold = mode switch
            {
                TransportMode.DrivingCart => session.CartHold,
                TransportMode.SailingBoat => session.BoatHold,
                _ => session.Satchel
            };
            string holdPrefix = mode switch
            {
                TransportMode.DrivingCart => "OX-CART",
                TransportMode.SailingBoat => "NILE BOAT",
                _ => "SATCHEL"
            };
            int pct = activeHold.MaxCapacityUnits > 0
                ? Mathf.RoundToInt((activeHold.UsedCapacityUnits * 100f) / activeHold.MaxCapacityUnits)
                : 0;
            Color barColor = pct >= 95
                ? EgyptianUiTheme.WarningTerracotta
                : (mode == TransportMode.SailingBoat ? EgyptianUiTheme.NileBlue : EgyptianUiTheme.GoldAccent);

            EgyptianUiTheme.SetProgressBar(
                _topHoldFillRt, _topHoldFillImg, _topHoldBarText,
                activeHold.UsedCapacityUnits, activeHold.MaxCapacityUnits,
                $"{holdPrefix}: {activeHold.UsedCapacityUnits}/{activeHold.MaxCapacityUnits} ({pct}%)",
                barColor);
        }

        private void UpdateMissionTracker(PharaohRoadSession session, CityId currentCity, int timerSec)
        {
            ObjectiveStepInfo step = session.GetActiveObjectiveStep(currentCity);

            if (!step.HasActiveMission)
            {
                if (_trackerArtGo != null) _trackerArtGo.SetActive(false);
                if (_trackerRouteRt != null) _trackerRouteRt.offsetMin = Vector2.zero;
                if (_trackerStepRt != null) _trackerStepRt.offsetMin = Vector2.zero;

                _trackerTitleText.text = step.AllMissionsCompleted
                    ? "ALL 6 CONTRACTS COMPLETE"
                    : "NO ACTIVE CONTRACT";
                _trackerRouteText.text = $"COMPLETED: {session.CompletedMissionCount} / {MissionBoardCatalog.All.Count}";
                _trackerRouteText.color = EgyptianUiTheme.GoldAccent;
                _trackerStepText.text = step.StepText;
                EgyptianUiTheme.SetProgressBar(
                    _trackerFillRt, _trackerFillImg, _trackerBarText,
                    session.CompletedMissionCount, MissionBoardCatalog.All.Count,
                    $"{session.CompletedMissionCount} / {MissionBoardCatalog.All.Count} Missions Done",
                    EgyptianUiTheme.SuccessGreen);
                return;
            }

            Sprite missionSprite = _cardArt != null ? _cardArt.GetMissionSprite(step.MissionId) : null;
            bool hasThumb = missionSprite != null;
            if (_trackerArtGo != null) _trackerArtGo.SetActive(hasThumb);
            if (_trackerArtImg != null && hasThumb) _trackerArtImg.sprite = missionSprite;
            float leftInset = hasThumb ? 68f : 0f;
            if (_trackerRouteRt != null) _trackerRouteRt.offsetMin = new Vector2(leftInset, 0f);
            if (_trackerStepRt != null) _trackerStepRt.offsetMin = new Vector2(leftInset, 0f);

            string timerBadge = step.IsTimed && timerSec >= 0 ? $"  ·  {timerSec}s" : string.Empty;
            _trackerTitleText.text = $"MISSION: {step.MissionTitle}";
            _trackerRouteText.text = $"{step.RouteLabel}   |   +{step.RewardDeben}d{timerBadge}";
            _trackerRouteText.color = (step.IsFailed || (step.IsTimed && timerSec <= 30))
                ? new Color(1f, 0.45f, 0.32f, 1f)
                : EgyptianUiTheme.GoldAccent;

            string secSuffix = string.IsNullOrEmpty(step.SecondaryProgressText)
                ? string.Empty
                : $"\n{step.SecondaryProgressText}";
            _trackerStepText.text = $"{step.StepText}{secSuffix}";

            Color fillCol = step.IsFailed ? EgyptianUiTheme.WarningTerracotta : EgyptianUiTheme.SuccessGreen;
            EgyptianUiTheme.SetProgressBar(
                _trackerFillRt, _trackerFillImg, _trackerBarText,
                step.CurrentProgress, Mathf.Max(1, step.TargetProgress),
                $"{step.CurrentProgress} / {step.TargetProgress}",
                fillCol);
        }

        private void ToggleTrackerCollapsed()
        {
            _trackerCollapsed = !_trackerCollapsed;
            if (_trackerBodyGo != null) _trackerBodyGo.SetActive(!_trackerCollapsed);
            if (_trackerToggleBtnText != null) _trackerToggleBtnText.text = _trackerCollapsed ? "+" : "-";
            if (_trackerRect != null)
            {
                _trackerRect.offsetMin = new Vector2(18f, _trackerCollapsed ? -126f : -270f);
                _trackerRect.offsetMax = new Vector2(450f, -74f);
            }
            _game?.PlayUiClick();
        }

        public void RefreshModal()
        {
            if (_modalRoot == null) return;
            for (int i = 0; i < _modalDynamicItems.Count; i++) Destroy(_modalDynamicItems[i]);
            _modalDynamicItems.Clear();
            _modalSpotlightTargets.Clear();

            if (_activeModal == ModalKind.None)
            {
                if (_modalBackdrop != null) _modalBackdrop.SetActive(false);
                _modalRoot.SetActive(false);
                ForceHudRefresh();
                _game?.NotifyGuideImmediateRefresh();
                return;
            }

            if (_modalBackdrop != null) _modalBackdrop.SetActive(true);
            _modalRoot.SetActive(true);

            bool gameplayModal = _activeModal != ModalKind.MainMenu
                && _activeModal != ModalKind.PauseMenu
                && _activeModal != ModalKind.Settings
                && _activeModal != ModalKind.ControlsGuide
                && _activeModal != ModalKind.ConfirmRestart
                && _activeModal != ModalKind.ConfirmMainMenu;
            if (_modalRootRt != null)
            {
                float shiftY = gameplayModal && _game != null && _game.IsGuideBannerVisible ? -60f : 0f;
                _modalRootRt.offsetMin = new Vector2(-540f, -390f + shiftY);
                _modalRootRt.offsetMax = new Vector2(540f, 390f + shiftY);
            }

            bool useCustom = _activeModal == ModalKind.Inventory || _activeModal == ModalKind.TravelMap;
            _modalListScrollRect.gameObject.SetActive(!useCustom);
            _modalCustomContainer.gameObject.SetActive(useCustom);

            var session = _game.Session;
            string cityName = KingdomCatalog.GetCity(_modalCity).DisplayName;

            switch (_activeModal)
            {
                case ModalKind.MainMenu:
                    _modalTitleText.text = "ROADS OF THE PHARAOHS";
                    _modalBodyText.text =
                        "Bronze Age Nile Merchant Adventure (CSC-317)\n" +
                        "Deliver grain, timber, copper, royal livestock, and Nile garrisons across Edfu, Thebes, Abydos, and Memphis.";
                    if (JourneyPersistence.HasSavedJourney())
                    {
                        AddPrimaryButton("Continue Journey", () => { _game.ContinueSavedJourney(); });
                    }
                    AddPrimaryButton("New Journey", () => { _game.StartNewJourney(); });
                    AddSecondaryButton("Travel Overview", () => { _settingsReturnModal = ModalKind.MainMenu; _activeModal = ModalKind.TravelMap; RefreshModal(); });
                    AddSecondaryButton("Settings", () => { _settingsReturnModal = ModalKind.MainMenu; _activeModal = ModalKind.Settings; RefreshModal(); });
                    AddSecondaryButton("Controls Guide", () => { _settingsReturnModal = ModalKind.MainMenu; _activeModal = ModalKind.ControlsGuide; RefreshModal(); });
                    AddSecondaryButton("Quit", () => Application.Quit());
                    break;

                case ModalKind.MissionBoard:
                    _modalTitleText.text = $"{cityName} Mission Board ({session.CompletedMissionCount}/{MissionBoardCatalog.All.Count})";
                    _modalBodyText.text = "Royal contracts across the Nile corridor. Select a mission card to accept or retry:";
                    BuildMissionBoardGrid(session);
                    AddPrimaryButton("Close", CloseModal);
                    break;

                case ModalKind.CityMarket:
                    int bG = KingdomCatalog.GetBuyPrice(_modalCity, CargoType.Grain);
                    int bT = KingdomCatalog.GetBuyPrice(_modalCity, CargoType.Timber);
                    int bC = KingdomCatalog.GetBuyPrice(_modalCity, CargoType.Copper);
                    int sG = KingdomCatalog.GetSellPrice(_modalCity, CargoType.Grain);
                    int sT = KingdomCatalog.GetSellPrice(_modalCity, CargoType.Timber);
                    int sC = KingdomCatalog.GetSellPrice(_modalCity, CargoType.Copper);
                    _modalTitleText.text = $"{cityName} Royal Market  ·  {session.MoneyDeben} Deben";
                    _modalBodyText.text =
                        $"Buy — Grain {bG}d · Timber {bT}d · Copper {bC}d   |   Sell — Grain {sG}d · Timber {sT}d · Copper {sC}d\n" +
                        $"Satchel: {session.Satchel.FormatCompactSummary()} ({session.Satchel.UsedCapacityUnits}/{session.Satchel.MaxCapacityUnits})   ·   Ox-Cart: {session.CartHold.FormatCompactSummary()} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})";
                    AddStationPortraitBanner(
                        _cardArt != null ? _cardArt.GetMerchantSprite(_modalCity, StationKind.CityMarket) : null,
                        GetMerchantTitle(_modalCity, StationKind.CityMarket),
                        KingdomCatalog.GetCity(_modalCity).Specialty);
                    AddMarketBuyRow("Emmer Grain", CargoType.Grain, bG);
                    AddMarketBuyRow("Cedar Timber", CargoType.Timber, bT);
                    AddMarketBuyRow("Copper Ingots", CargoType.Copper, bC);
                    if (session.ActiveMissionDef?.Type == MissionType.TimberCopperTrade &&
                        session.GetNextNeededMarketCargo(_modalCity) == null &&
                        _modalCity != session.ActiveMissionDef.DestinationCity)
                    {
                        var goMemBtn = CreateTrackedPrimaryButton("Travel to Memphis Market (Sell Cargo)", () => { _game.FastTravelToCity(CityId.Memphis); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = goMemBtn.GetComponent<RectTransform>();
                    }
                    else if (session.ActiveMissionDef?.Type == MissionType.MarketProcurement &&
                             _modalCity != session.ActiveMissionDef.DestinationCity)
                    {
                        string pDest = KingdomCatalog.GetCity(session.ActiveMissionDef.DestinationCity).DisplayName;
                        var goProcBtn = CreateTrackedPrimaryButton($"Travel to {pDest} Market (Buy Here)", () => { _game.FastTravelToCity(session.ActiveMissionDef.DestinationCity); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = goProcBtn.GetComponent<RectTransform>();
                    }
                    else if (session.ActiveMissionDef != null &&
                             (session.ActiveMissionDef.Type == MissionType.AgriculturalSupply || session.ActiveMissionDef.Type == MissionType.UrgentDelivery) &&
                             session.GetNextNeededMarketCargo(_modalCity) == null &&
                             _modalCity != session.ActiveMissionDef.DestinationCity)
                    {
                        string wDest = KingdomCatalog.GetCity(session.ActiveMissionDef.DestinationCity).DisplayName;
                        var goWhBtn = CreateTrackedPrimaryButton($"Travel to {wDest} (Deliver Cargo)", () => { _game.FastTravelToCity(session.ActiveMissionDef.DestinationCity); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = goWhBtn.GetComponent<RectTransform>();
                    }
                    var sellBtn = CreateTrackedPrimaryButton($"Sell All Market Cargo at {cityName}", () => { _game.UiSellAllAtCity(_modalCity); RefreshModal(); });
                    if (session.ActiveMissionDef?.Type == MissionType.TimberCopperTrade && _modalCity == session.ActiveMissionDef.DestinationCity)
                    {
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = sellBtn.GetComponent<RectTransform>();
                    }
                    AddSecondaryButton("Load All Satchel -> Ox-Cart", () => { _game.UiTransferSatchelToCart(); RefreshModal(); });
                    var marketCargoBtn = CreateTrackedSecondaryButton("Open Cargo & Holds", () => { _activeModal = ModalKind.Inventory; RefreshModal(); });
                    _modalSpotlightTargets[GuideUiControlId.HudCargoButton] = marketCargoBtn.GetComponent<RectTransform>();
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.WarehouseDelivery:
                    _modalTitleText.text = $"{cityName} Warehouse & Granary";
                    _modalBodyText.text =
                        $"Active Contract: {session.ActiveMissionDef?.Title ?? "None"}\n" +
                        $"Total Owned — Grain: {session.GetTotalOwnedCount(CargoType.Grain)}  ·  Timber: {session.GetTotalOwnedCount(CargoType.Timber)}  ·  Copper: {session.GetTotalOwnedCount(CargoType.Copper)}  ·  Livestock: {session.GetTotalOwnedCount(CargoType.Livestock)}";
                    AddStationPortraitBanner(
                        _cardArt != null ? _cardArt.GetCitySprite(_modalCity) : null,
                        $"{cityName} Royal Warehouse Steward",
                        "Inspect deliveries arriving by Ox-Cart and Nile boat for active contracts.");
                    bool whDestMatches = session.ActiveMissionDef == null || session.ActiveMissionDef.DestinationCity == _modalCity;
                    if (whDestMatches)
                    {
                        var deliverWhBtn = CreateTrackedPrimaryButton($"Deliver Mission Supplies to {cityName}", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = deliverWhBtn.GetComponent<RectTransform>();
                    }
                    else
                    {
                        CityId whDest = session.ActiveMissionDef.DestinationCity;
                        var travelWhBtn = CreateTrackedPrimaryButton($"Travel to {KingdomCatalog.GetCity(whDest).DisplayName} (Deliver)", () => { _game.FastTravelToCity(whDest); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = travelWhBtn.GetComponent<RectTransform>();
                    }
                    AddSecondaryButton("Transfer Satchel -> Ox-Cart", () => { _game.UiTransferSatchelToCart(); RefreshModal(); });
                    AddSecondaryButton("Open Cargo & Holds", () => { _activeModal = ModalKind.Inventory; RefreshModal(); });
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.LivestockPen:
                    _modalTitleText.text = $"{cityName} Livestock Yard";
                    _modalBodyText.text =
                        $"Livestock occupies 3 capacity units per animal and renders visibly in wooden pens.\n" +
                        $"Ox-Cart Animals: {session.CartHold.GetQuantity(CargoType.Livestock)} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})   ·   Nile Boat Animals: {session.BoatHold.GetQuantity(CargoType.Livestock)} ({session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits})";
                    AddStationPortraitBanner(
                        _cardArt != null ? _cardArt.GetMerchantSprite(_modalCity, StationKind.LivestockPen) : null,
                        $"{cityName} Herdsman Overseer",
                        _modalCity == CityId.Edfu
                            ? "Royal Edfu Livestock Destination — unload your herd here to complete the contract!"
                            : "Collect livestock here at Thebes Pen, then escort or fast-travel south to Edfu Yard.");
                    AddLivestockPreviewRow();
                    var lvState = session.GetMissionState("m_livestock_edfu");
                    if (_modalCity == CityId.Thebes && lvState != null && lvState.Status == MissionStatus.Available)
                    {
                        AddPrimaryButton("Accept Contract: Royal Herd to Edfu (+110d)", () => { _game.UiAcceptMission("m_livestock_edfu"); RefreshModal(); });
                    }
                    AddPrimaryButton("Load 1 Animal onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Livestock, 1, session.CartHold); RefreshModal(); });
                    var load2LvBtn = CreateTrackedPrimaryButton("Load 2 Animals onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Livestock, 2, session.CartHold); RefreshModal(); });
                    _modalSpotlightTargets[GuideUiControlId.StationCollectButton] = load2LvBtn.GetComponent<RectTransform>();
                    AddSecondaryButton("Transfer Cargo Ox-Cart -> Nile Boat", () => { _game.UiTransferCartToBoat(); RefreshModal(); });
                    bool isLivestockDest = _modalCity == CityId.Edfu || (session.ActiveMissionDef?.DestinationCity == _modalCity && session.ActiveMissionDef.PrimaryCargo == CargoType.Livestock);
                    if (isLivestockDest)
                    {
                        var deliverLvBtn = CreateTrackedPrimaryButton($"Deliver Livestock to {cityName} Yard", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = deliverLvBtn.GetComponent<RectTransform>();
                    }
                    else
                    {
                        var trEdfuBtn = CreateTrackedSecondaryButton("Travel South to Edfu Yard (Deliver)", () => { _game.FastTravelToCity(CityId.Edfu); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = trEdfuBtn.GetComponent<RectTransform>();
                    }
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.MilitaryPost:
                    _modalTitleText.text = $"{cityName} Military Garrison";
                    _modalBodyText.text =
                        $"Soldiers board visibly onto your Ox-Cart or Nile Felucca (2 capacity units each).\n" +
                        $"Cart Escort: {session.CartHold.GetQuantity(CargoType.Soldiers)}   ·   Boat Garrison: {session.BoatHold.GetQuantity(CargoType.Soldiers)}";
                    AddStationPortraitBanner(
                        _cardArt != null ? _cardArt.GetMissionSprite("m_military_memphis") : null,
                        $"{cityName} Garrison Commander",
                        _modalCity == CityId.Memphis
                            ? "Memphis Northern Garrison — deploy reinforced Nile troops here!"
                            : "Muster Nile spearmen here at Thebes Barracks, then deploy north at Memphis Garrison.");
                    var milState = session.GetMissionState("m_military_memphis");
                    if (_modalCity == CityId.Thebes && milState != null && milState.Status == MissionStatus.Available)
                    {
                        AddPrimaryButton("Accept Contract: Garrison Reinforcement (+140d)", () => { _game.UiAcceptMission("m_military_memphis"); RefreshModal(); });
                    }
                    AddPrimaryButton("Muster 2 Soldiers onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Soldiers, 2, session.CartHold); RefreshModal(); });
                    var muster4Btn = CreateTrackedPrimaryButton("Muster 4 Soldiers onto Nile Boat", () => { _game.UiCollectSpecial(CargoType.Soldiers, 4, session.BoatHold); RefreshModal(); });
                    _modalSpotlightTargets[GuideUiControlId.StationCollectButton] = muster4Btn.GetComponent<RectTransform>();
                    bool isMilitaryDest = _modalCity == CityId.Memphis || (session.ActiveMissionDef?.DestinationCity == _modalCity && session.ActiveMissionDef.PrimaryCargo == CargoType.Soldiers);
                    if (isMilitaryDest)
                    {
                        var deployMilBtn = CreateTrackedPrimaryButton($"Deploy Garrison at {cityName}", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = deployMilBtn.GetComponent<RectTransform>();
                    }
                    else
                    {
                        var trMemBtn = CreateTrackedSecondaryButton("Travel North to Memphis Garrison (Deploy)", () => { _game.FastTravelToCity(CityId.Memphis); });
                        _modalSpotlightTargets[GuideUiControlId.StationDeliverButton] = trMemBtn.GetComponent<RectTransform>();
                    }
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.HarborTransfer:
                    _modalTitleText.text = $"{cityName} Nile Harbor";
                    _modalBodyText.text =
                        $"Ox-Cart: {session.CartHold.FormatCompactSummary()} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})\n" +
                        $"Nile Boat: {session.BoatHold.FormatCompactSummary()} ({session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits})\n" +
                        $"Satchel: {session.Satchel.FormatCompactSummary()} ({session.Satchel.UsedCapacityUnits}/{session.Satchel.MaxCapacityUnits})";
                    AddStationPortraitBanner(
                        _cardArt != null ? _cardArt.GetMissionSprite("m_urgent_abydos") : null,
                        $"{cityName} Harbor Master",
                        "Transfer cargo between Ox-Cart, Satchel, and Nile Cargo Boat before sailing.");
                    var loadBoatBtn = CreateTrackedPrimaryButton("Load All (Satchel + Cart) -> Nile Boat", () => { _game.UiTransferAllToBoat(); RefreshModal(); });
                    _modalSpotlightTargets[GuideUiControlId.InventoryTransferToBoat] = loadBoatBtn.GetComponent<RectTransform>();
                    AddSecondaryButton("Unload Nile Boat -> Ox-Cart", () => { _game.UiTransferBoatToCart(); RefreshModal(); });
                    AddSecondaryButton("Open Cargo & Holds", () => { _activeModal = ModalKind.Inventory; RefreshModal(); });
                    AddPrimaryButton("Board Nile Boat", () => { CloseModal(); _game.EnterBoat(); });
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.Inventory:
                    BuildInventoryModalView(session);
                    break;

                case ModalKind.TravelMap:
                    BuildTravelMapView(session);
                    break;

                case ModalKind.Settings:
                    BuildSettingsView();
                    break;

                case ModalKind.ControlsGuide:
                    _modalTitleText.text = "Controls & Navigation Guide";
                    var bindings = _input.GetCurrentBindingLabels();
                    string activePlat = bindings.TouchMode ? "Android Touch (Active)" : "Windows PC Keyboard & Mouse (Active)";
                    _modalBodyText.text = $"Active Input Profile: {activePlat}  —  Pharaoh's Guide updates automatically to match your device.";
                    BuildControlsGuideCards(bindings);
                    AddPrimaryButton("Back", () => { _activeModal = _settingsReturnModal; RefreshModal(); });
                    break;

                case ModalKind.PauseMenu:
                    _modalTitleText.text = "Journey Paused";
                    _modalBodyText.text =
                        $"City: {cityName}   ·   Treasury: {session.MoneyDeben} Deben   ·   Contracts: {session.CompletedMissionCount}/{MissionBoardCatalog.All.Count}";
                    AddPrimaryButton("Resume Journey", CloseModal);
                    if (_game.Guide != null && !_game.Guide.TutorialCompleted)
                    {
                        bool paused = _game.Guide.TutorialPaused;
                        AddSecondaryButton(paused ? "Resume Pharaoh's Guide" : "Pause Pharaoh's Guide", () =>
                        {
                            if (paused) _game.Guide.ResumeTutorial();
                            else _game.Guide.PauseTutorial();
                            RefreshModal();
                        });
                        AddSecondaryButton("Skip All Guide Steps", () => { _game.Guide.SkipTutorialAll(); CloseModal(); });
                    }
                    AddSecondaryButton("Replay Pharaoh's Guide", () => { _game.ReplayTutorial(); CloseModal(); });
                    AddSecondaryButton($"Free Play (Unlimited Capacity): {(_game.Settings.FreePlayUnlimitedCapacity ? "ON" : "OFF")}", () =>
                    {
                        _game.Settings.FreePlayUnlimitedCapacity = !_game.Settings.FreePlayUnlimitedCapacity;
                        _game.Settings.Save();
                        _game.ApplySettings();
                        RefreshModal();
                    });
                    AddSecondaryButton("Grant +500 Deben (Free Play)", () =>
                    {
                        _game.Session.GrantDebugDeben(500);
                        RefreshModal();
                    });
                    AddSecondaryButton("Cargo & Inventory", () => { _activeModal = ModalKind.Inventory; RefreshModal(); });
                    AddSecondaryButton("Travel Overview", () => { _settingsReturnModal = ModalKind.PauseMenu; _activeModal = ModalKind.TravelMap; RefreshModal(); });
                    AddSecondaryButton("Controls Guide", () => { _settingsReturnModal = ModalKind.PauseMenu; _activeModal = ModalKind.ControlsGuide; RefreshModal(); });
                    AddSecondaryButton("Settings", () => { _settingsReturnModal = ModalKind.PauseMenu; _activeModal = ModalKind.Settings; RefreshModal(); });
                    AddSecondaryButton("Restart Journey...", () => { _activeModal = ModalKind.ConfirmRestart; RefreshModal(); });
                    AddSecondaryButton("Save & Return to Main Menu...", () => { _activeModal = ModalKind.ConfirmMainMenu; RefreshModal(); });
                    break;

                case ModalKind.ConfirmRestart:
                    _modalTitleText.text = "Restart Journey?";
                    _modalBodyText.text = "All current cargo, Deben, and mission progress for this run will reset to Thebes start. Continue?";
                    AddPrimaryButton("Confirm Restart", () => { CloseModal(); _game.RestartWorld(); });
                    AddSecondaryButton("Cancel", () => { _activeModal = ModalKind.PauseMenu; RefreshModal(); });
                    break;

                case ModalKind.ConfirmMainMenu:
                    _modalTitleText.text = "Return to Main Menu?";
                    _modalBodyText.text = "Your active contracts, cargo holds, and Deben will be saved so you can resume via Continue Journey.";
                    AddPrimaryButton("Save & Main Menu", () => { _game.SaveCurrentJourney(); OpenMainMenu(); });
                    AddSecondaryButton("Cancel", () => { _activeModal = ModalKind.PauseMenu; RefreshModal(); });
                    break;
            }
            _game?.NotifyGuideImmediateRefresh();
        }

        private void BuildMissionBoardGrid(PharaohRoadSession session)
        {
            var missions = MissionBoardCatalog.All;
            for (int i = 0; i < missions.Count; i += 2)
            {
                var row = CreateHorizontalRow(246f);
                row.GetComponent<Image>().color = Color.clear;

                BuildMissionCard(row.transform, missions[i], session, new Vector2(0f, 0f), new Vector2(0.492f, 1f));
                if (i + 1 < missions.Count)
                {
                    BuildMissionCard(row.transform, missions[i + 1], session, new Vector2(0.508f, 0f), new Vector2(1f, 1f));
                }
            }
        }

        private void BuildMissionCard(Transform parent, MissionDefinition def, PharaohRoadSession session, Vector2 aMin, Vector2 aMax)
        {
            var st = session.GetMissionState(def.Id);
            Color border = st.Status switch
            {
                MissionStatus.Active => EgyptianUiTheme.GoldAccent,
                MissionStatus.Completed => EgyptianUiTheme.SuccessGreen,
                MissionStatus.Failed => EgyptianUiTheme.WarningTerracotta,
                _ => EgyptianUiTheme.CopperAccent
            };

            var card = EgyptianUiTheme.CreateFramedPanel(parent, $"MissionCard_{def.Id}", aMin, aMax, Vector2.zero, Vector2.zero,
                EgyptianUiTheme.PapyrusBg, border, _catalog != null ? _catalog.uiPanelBeigeLight : null, true);

            // Top 46%: Framed Mission Illustration + status & reward overlay badges
            Sprite missionArt = _cardArt != null ? _cardArt.GetMissionSprite(def.Id) : null;
            var artFrame = EgyptianUiTheme.CreateCardArtwork(card.transform, "Art", missionArt,
                EgyptianUiTheme.WarmBrownPanel, border,
                new Vector2(0.02f, 0.54f), new Vector2(0.98f, 0.97f), Vector2.zero, Vector2.zero, preserveAspect: false);

            string statusLabel = st.Status switch
            {
                MissionStatus.Active => "ACTIVE",
                MissionStatus.Completed => "DONE",
                MissionStatus.Failed => "RETRY",
                _ => "AVAILABLE"
            };
            Color statusBg = st.Status switch
            {
                MissionStatus.Active => EgyptianUiTheme.SuccessGreen,
                MissionStatus.Completed => EgyptianUiTheme.NileBlue,
                MissionStatus.Failed => EgyptianUiTheme.WarningTerracotta,
                _ => EgyptianUiTheme.DarkBrownBg
            };
            var statusChip = EgyptianUiTheme.CreateFramedPanel(artFrame.transform, "StatusChip",
                new Vector2(0.03f, 0.72f), new Vector2(0.36f, 0.94f), Vector2.zero, Vector2.zero,
                statusBg, EgyptianUiTheme.GoldAccent, null, false);
            EgyptianUiTheme.CreateText(statusChip.transform, "Lbl", _font, statusLabel, 12,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);

            string timedPart = def.TimeLimitSeconds > 0f ? $" · {Mathf.RoundToInt(def.TimeLimitSeconds)}s" : string.Empty;
            var rewardChip = EgyptianUiTheme.CreateFramedPanel(artFrame.transform, "RewardChip",
                new Vector2(0.60f, 0.72f), new Vector2(0.97f, 0.94f), Vector2.zero, Vector2.zero,
                EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent, null, false);
            EgyptianUiTheme.CreateText(rewardChip.transform, "Lbl", _font, $"+{def.RewardDeben}d{timedPart}", 12,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);

            // Bottom 54%: Small Cargo icon + Title, Route, Concise Objective, Action Button
            Sprite cargoSprite = _cardArt != null ? _cardArt.GetCargoSprite(def.PrimaryCargo) : null;
            EgyptianUiTheme.CreateCardArtwork(card.transform, "CargoThumb", cargoSprite,
                EgyptianUiTheme.PapyrusInset, EgyptianUiTheme.CopperAccent,
                new Vector2(0.025f, 0.25f), new Vector2(0.155f, 0.50f), Vector2.zero, Vector2.zero, preserveAspect: true);

            string orig = KingdomCatalog.GetCity(def.OriginCity).DisplayName;
            string dest = KingdomCatalog.GetCity(def.DestinationCity).DisplayName;
            EgyptianUiTheme.CreateText(card.transform, "Title", _font, $"{def.Title}  ({orig} -> {dest})", 15,
                EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0.17f, 0.40f), new Vector2(0.98f, 0.52f), Vector2.zero, Vector2.zero, FontStyle.Bold);

            EgyptianUiTheme.CreateText(card.transform, "Desc", _font, def.Description, 13,
                new Color(0.26f, 0.19f, 0.13f, 1f), TextAnchor.UpperLeft,
                new Vector2(0.17f, 0.22f), new Vector2(0.98f, 0.40f), Vector2.zero, Vector2.zero);

            string actionLabel = st.Status switch
            {
                MissionStatus.Active => "Active Contract",
                MissionStatus.Completed => "Completed (+Reward Paid)",
                MissionStatus.Failed => "Retry Contract",
                _ => "Accept Contract"
            };
            Action onClick = () =>
            {
                if (st.Status == MissionStatus.Completed) ShowToast($"{def.Title} is already completed!", ToastKind.Info);
                else { _game.UiAcceptMission(def.Id); RefreshModal(); }
            };
            if (st.Status == MissionStatus.Active || st.Status == MissionStatus.Completed)
            {
                EgyptianUiTheme.CreateSecondaryButton(card.transform, "ActionBtn", _font, actionLabel,
                    new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.20f), Vector2.zero, Vector2.zero, 14, onClick, _catalog);
            }
            else
            {
                var acceptBtn = EgyptianUiTheme.CreatePrimaryButton(card.transform, "ActionBtn", _font, actionLabel,
                    new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.20f), Vector2.zero, Vector2.zero, 14, onClick, _catalog);
                if (!_modalSpotlightTargets.ContainsKey(GuideUiControlId.MissionBoardAccept))
                {
                    _modalSpotlightTargets[GuideUiControlId.MissionBoardAccept] = acceptBtn.GetComponent<RectTransform>();
                }
            }
        }

        private void AddStationPortraitBanner(Sprite portrait, string title, string specialtyText)
        {
            var banner = CreateHorizontalRow(102f);
            banner.GetComponent<Image>().color = new Color(0.19f, 0.13f, 0.09f, 0.94f);
            var outline = banner.AddComponent<Outline>();
            outline.effectColor = EgyptianUiTheme.GoldAccent;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            EgyptianUiTheme.CreateCardArtwork(banner.transform, "Portrait", portrait,
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.GoldAccent,
                new Vector2(0.01f, 0.07f), new Vector2(0.14f, 0.93f), Vector2.zero, Vector2.zero, preserveAspect: true);

            EgyptianUiTheme.CreateText(banner.transform, "BannerTitle", _font, title, 18,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleLeft,
                new Vector2(0.16f, 0.54f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            EgyptianUiTheme.CreateText(banner.transform, "BannerDesc", _font, specialtyText, 14,
                EgyptianUiTheme.ParchmentText, TextAnchor.UpperLeft,
                new Vector2(0.16f, 0.08f), new Vector2(0.98f, 0.52f), Vector2.zero, Vector2.zero);
        }

        private void AddLivestockPreviewRow()
        {
            var row = CreateHorizontalRow(78f);
            row.GetComponent<Image>().color = new Color(0.20f, 0.15f, 0.10f, 0.90f);

            Sprite goatsArt = _cardArt != null ? _cardArt.GetCargoSprite(CargoType.Livestock, alternateCattle: false) : null;
            Sprite cattleArt = _cardArt != null ? _cardArt.GetCargoSprite(CargoType.Livestock, alternateCattle: true) : null;

            EgyptianUiTheme.CreateCardArtwork(row.transform, "GoatsIcon", goatsArt,
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.CopperAccent,
                new Vector2(0.02f, 0.08f), new Vector2(0.11f, 0.92f), Vector2.zero, Vector2.zero, preserveAspect: true);
            EgyptianUiTheme.CreateText(row.transform, "GoatsLbl", _font, "Egyptian Goats (Pen Transport)", 15,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleLeft,
                new Vector2(0.13f, 0f), new Vector2(0.49f, 1f), Vector2.zero, Vector2.zero, FontStyle.Bold);

            EgyptianUiTheme.CreateCardArtwork(row.transform, "CattleIcon", cattleArt,
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.CopperAccent,
                new Vector2(0.51f, 0.08f), new Vector2(0.60f, 0.92f), Vector2.zero, Vector2.zero, preserveAspect: true);
            EgyptianUiTheme.CreateText(row.transform, "CattleLbl", _font, "Horned Nile Cattle (Pen Transport)", 15,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleLeft,
                new Vector2(0.62f, 0f), new Vector2(0.98f, 1f), Vector2.zero, Vector2.zero, FontStyle.Bold);
        }

        private static string GetMerchantTitle(CityId city, StationKind kind)
        {
            MerchantSpecialty spec = CardArtKeys.GetMerchantSpecialty(city, kind == StationKind.LivestockPen);
            string cName = KingdomCatalog.GetCity(city).DisplayName;
            return spec switch
            {
                MerchantSpecialty.GrainAgriculture => $"{cName} Grain & Harvest Steward",
                MerchantSpecialty.TimberCopper => $"{cName} Cedar & Copper Trader",
                MerchantSpecialty.Livestock => $"{cName} Livestock Overseer",
                _ => $"{cName} Royal Bazaar Merchant"
            };
        }

        private void AddMarketBuyRow(string cargoName, CargoType type, int unitPrice)
        {
            var row = CreateHorizontalRow(56f);
            Sprite icon = _cardArt != null ? _cardArt.GetCargoSprite(type) : null;
            EgyptianUiTheme.CreateCardArtwork(row.transform, "Icon", icon,
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.GoldAccent,
                new Vector2(0.01f, 0.08f), new Vector2(0.08f, 0.92f), Vector2.zero, Vector2.zero, preserveAspect: true);
            CargoType? targetCargo = _game?.Session?.GetNextNeededMarketCargo(_modalCity);
            string labelText = $"{cargoName} ({unitPrice}d)";
            if (targetCargo.HasValue && type == targetCargo.Value && _game?.Session?.ActiveMissionDef != null)
            {
                var def = _game.Session.ActiveMissionDef;
                var st = _game.Session.ActiveMissionState;
                if (def.Type == MissionType.MarketProcurement)
                {
                    labelText = $"{cargoName} ({unitPrice}d) [{st?.DeliveredPrimary ?? 0}/{def.PrimaryTargetQty}]";
                }
                else
                {
                    int req = (def.SecondaryCargo.HasValue && def.SecondaryCargo.Value == type) ? def.SecondaryTargetQty : def.PrimaryTargetQty;
                    int cur = _game.Session.GetTotalOwnedCount(type);
                    labelText = $"{cargoName} ({unitPrice}d) [{cur}/{req}]";
                }
            }
            EgyptianUiTheme.CreateText(row.transform, "Name", _font, labelText, 17,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleLeft,
                new Vector2(0.095f, 0f), new Vector2(0.46f, 1f), new Vector2(4f, 0f), Vector2.zero, FontStyle.Bold);
            var buy1Btn = EgyptianUiTheme.CreatePrimaryButton(row.transform, "Buy1", _font, $"+1 ({unitPrice}d)",
                new Vector2(0.47f, 0.08f), new Vector2(0.72f, 0.92f), Vector2.zero, Vector2.zero, 16,
                () => { _game.PlayUiClick(); _game.UiBuy(_modalCity, type, 1); RefreshModal(); }, _catalog);
            if (targetCargo.HasValue && type == targetCargo.Value)
            {
                _modalSpotlightTargets[GuideUiControlId.MarketBuyPrimary] = buy1Btn.GetComponent<RectTransform>();
            }
            EgyptianUiTheme.CreatePrimaryButton(row.transform, "Buy3", _font, $"+3 ({unitPrice * 3}d)",
                new Vector2(0.74f, 0.08f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero, 16,
                () => { _game.PlayUiClick(); _game.UiBuy(_modalCity, type, 3); RefreshModal(); }, _catalog);
        }

        private void BuildInventoryModalView(PharaohRoadSession session)
        {
            _modalTitleText.text = $"Cargo & Inventory  ·  {session.MoneyDeben} Deben";
            _modalBodyText.text = "Real inventory synced with visible 3D sacks, timber, copper crates, livestock pens, and soldier passengers.";

            // Top row: Player Satchel (left) | Ox Cart (right)
            BuildHoldCard(session.Satchel, "1. PLAYER SATCHEL", new Vector2(0f, 0.52f), new Vector2(0.49f, 1f), "-> Cart", session.CartHold);
            BuildHoldCard(session.CartHold, "2. OX-CART CARGO", new Vector2(0.51f, 0.52f), new Vector2(1f, 1f), "-> Boat", session.BoatHold);

            // Bottom row: Nile Boat (left) | Delivered Goods (right)
            BuildHoldCard(session.BoatHold, "3. NILE BOAT HOLD", new Vector2(0f, 0.12f), new Vector2(0.49f, 0.50f), "-> Cart", session.CartHold);
            BuildDeliveredCard(session, new Vector2(0.51f, 0.12f), new Vector2(1f, 0.50f));

            var closeBtn = EgyptianUiTheme.CreatePrimaryButton(_modalCustomContainer, "InvCloseBtn", _font, "Close",
                new Vector2(0.32f, 0f), new Vector2(0.68f, 0.10f), Vector2.zero, Vector2.zero, 18,
                () => { _game.PlayUiClick(); CloseModal(); }, _catalog);
            _modalDynamicItems.Add(closeBtn.gameObject);
        }

        private void BuildHoldCard(CargoHold hold, string title, Vector2 aMin, Vector2 aMax, string moveVerb, CargoHold moveTarget)
        {
            var card = EgyptianUiTheme.CreatePapyrusCard(_modalCustomContainer, title, aMin, aMax, Vector2.zero, Vector2.zero, _catalog);
            _modalDynamicItems.Add(card);

            int used = hold.UsedCapacityUnits;
            int max = hold.MaxCapacityUnits;
            int rem = hold.RemainingCapacityUnits;
            int pct = max > 0 ? Mathf.RoundToInt((used * 100f) / max) : 0;

            EgyptianUiTheme.CreateText(card.transform, "Header", _font, title, 16, EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.82f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -4f), FontStyle.Bold);

            EgyptianUiTheme.CreateProgressBar(card.transform, "CapBar", _font,
                new Vector2(0.03f, 0.67f), new Vector2(0.97f, 0.82f), Vector2.zero, Vector2.zero,
                pct >= 95 ? EgyptianUiTheme.WarningTerracotta : EgyptianUiTheme.SuccessGreen, _catalog,
                out var fillRt, out var fillImg, out var barLbl);
            EgyptianUiTheme.SetProgressBar(fillRt, fillImg, barLbl, used, max,
                hold.UnlimitedCapacity ? $"{used}u · UNLIMITED CAP" : $"{used} / {max} ({pct}% FULL · {rem} free)");

            float rowTop = 0.64f;
            float rowH = 0.12f;
            int shown = 0;
            for (int i = 0; i < 5; i++)
            {
                var type = (CargoType)i;
                int qty = hold.GetQuantity(type);
                if (qty <= 0) continue;

                var info = KingdomCatalog.GetCargoInfo(type);
                float yMax = rowTop - shown * rowH;
                float yMin = yMax - rowH + 0.01f;
                shown++;

                Sprite icon = _cardArt != null ? _cardArt.GetCargoSprite(type) : null;
                EgyptianUiTheme.CreateCardArtwork(card.transform, $"Icon_{type}", icon,
                    EgyptianUiTheme.PapyrusInset, EgyptianUiTheme.CopperAccent,
                    new Vector2(0.03f, yMin), new Vector2(0.14f, yMax), Vector2.zero, Vector2.zero, preserveAspect: true);

                EgyptianUiTheme.CreateText(card.transform, $"Row_{type}", _font,
                    $"{info.DisplayName}: {qty} ({qty * info.WeightUnits}u)", 15,
                    EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                    new Vector2(0.16f, yMin), new Vector2(0.56f, yMax), Vector2.zero, Vector2.zero, FontStyle.Bold);

                CargoType capturedType = type;
                var mvBtn = EgyptianUiTheme.CreatePrimaryButton(card.transform, $"Move_{type}", _font, $"{moveVerb}",
                    new Vector2(0.57f, yMin), new Vector2(0.79f, yMax), Vector2.zero, Vector2.zero, 13,
                    () => { _game.PlayUiClick(); _game.UiTransferSingle(hold, moveTarget, capturedType, 1); RefreshModal(); }, _catalog);
                _modalDynamicItems.Add(mvBtn.gameObject);

                var dropBtn = EgyptianUiTheme.CreateSecondaryButton(card.transform, $"Drop_{type}", _font, "Drop",
                    new Vector2(0.80f, yMin), new Vector2(0.97f, yMax), Vector2.zero, Vector2.zero, 13,
                    () => { _game.PlayUiClick(); _game.UiDiscardSingle(hold, capturedType, 1); RefreshModal(); }, _catalog);
                _modalDynamicItems.Add(dropBtn.gameObject);

                var guideCargo = _game?.Session?.ActiveMissionDef?.PrimaryCargo ?? CargoType.Grain;
                if (hold == _game?.Session?.Satchel && moveTarget == _game?.Session?.CartHold &&
                    (type == guideCargo || !_modalSpotlightTargets.ContainsKey(GuideUiControlId.InventoryTransferToCart)))
                {
                    _modalSpotlightTargets[GuideUiControlId.InventoryTransferToCart] = mvBtn.GetComponent<RectTransform>();
                }
                else if (hold == _game?.Session?.CartHold && moveTarget == _game?.Session?.BoatHold &&
                    (type == guideCargo || !_modalSpotlightTargets.ContainsKey(GuideUiControlId.InventoryTransferToBoat)))
                {
                    _modalSpotlightTargets[GuideUiControlId.InventoryTransferToBoat] = mvBtn.GetComponent<RectTransform>();
                }
            }

            if (shown == 0)
            {
                EgyptianUiTheme.CreateText(card.transform, "EmptyMsg", _font, "Empty hold — buy commodities or muster units.",
                    15, new Color(0.42f, 0.34f, 0.25f, 1f), TextAnchor.MiddleCenter,
                    new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.60f), Vector2.zero, Vector2.zero);
            }
        }

        private void BuildDeliveredCard(PharaohRoadSession session, Vector2 aMin, Vector2 aMax)
        {
            var card = EgyptianUiTheme.CreatePapyrusCard(_modalCustomContainer, "DeliveredCard", aMin, aMax, Vector2.zero, Vector2.zero, _catalog);
            _modalDynamicItems.Add(card);

            EgyptianUiTheme.CreateText(card.transform, "Header", _font, "4. DELIVERED & TRADED GOODS", 16, EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.82f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -4f), FontStyle.Bold);

            string summary =
                $"Total Delivered: {session.TotalDeliveredUnits}   ·   Sold: {session.TotalSoldUnits}   ·   Earned: {session.TotalEarnedDeben} Deben";
            EgyptianUiTheme.CreateText(card.transform, "DeliveredSummary", _font, summary, 14,
                EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.80f), Vector2.zero, Vector2.zero, FontStyle.Bold);

            CargoType[] types = { CargoType.Grain, CargoType.Timber, CargoType.Copper, CargoType.Livestock, CargoType.Soldiers };
            string[] shortNames = { "Grain", "Timber", "Copper", "Animals", "Troops" };
            for (int i = 0; i < types.Length; i++)
            {
                float x0 = 0.03f + i * 0.19f;
                float x1 = x0 + 0.175f;
                Sprite sp = _cardArt != null ? _cardArt.GetCargoSprite(types[i]) : null;
                EgyptianUiTheme.CreateCardArtwork(card.transform, $"DelIcon_{types[i]}", sp,
                    EgyptianUiTheme.PapyrusInset, EgyptianUiTheme.CopperAccent,
                    new Vector2(x0, 0.24f), new Vector2(x1, 0.58f), Vector2.zero, Vector2.zero, preserveAspect: true);
                EgyptianUiTheme.CreateText(card.transform, $"DelCnt_{types[i]}", _font,
                    $"{shortNames[i]}\n{session.GetDeliveredCount(types[i])}", 12,
                    EgyptianUiTheme.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(x0, 0.03f), new Vector2(x1, 0.24f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            }
        }

        private void BuildTravelMapView(PharaohRoadSession session)
        {
            CityId curCity = _game.GetCurrentCity();
            var def = session.ActiveMissionDef;
            var st = session.ActiveMissionState;
            bool hasRoute = def != null && st != null && st.Status == MissionStatus.Active;

            _modalTitleText.text = "Egypt & Nile Valley — Travel Overview";
            _modalBodyText.text = hasRoute
                ? $"Current: {KingdomCatalog.GetCity(curCity).DisplayName}   ·   Active Contract: {KingdomCatalog.GetCity(def.OriginCity).DisplayName} -> {KingdomCatalog.GetCity(def.DestinationCity).DisplayName}"
                : $"Current City: {KingdomCatalog.GetCity(curCity).DisplayName}   ·   Follow King's Road (West) or Nile Channel (East) between cities.";

            // Corridor bars: West King's Road (Sandstone) + East Nile Channel (Blue)
            var roadBar = EgyptianUiTheme.CreateFramedPanel(_modalCustomContainer, "RoadCorridor",
                new Vector2(0.10f, 0.14f), new Vector2(0.14f, 0.96f), Vector2.zero, Vector2.zero,
                EgyptianUiTheme.CopperAccent, EgyptianUiTheme.GoldAccent, null, false);
            _modalDynamicItems.Add(roadBar);
            var nileBar = EgyptianUiTheme.CreateFramedPanel(_modalCustomContainer, "NileCorridor",
                new Vector2(0.86f, 0.14f), new Vector2(0.90f, 0.96f), Vector2.zero, Vector2.zero,
                EgyptianUiTheme.NileBlue, EgyptianUiTheme.ParchmentText, null, false);
            _modalDynamicItems.Add(nileBar);

            // Ordered North -> South: Memphis, Abydos, Thebes, Edfu
            CityId[] order = { CityId.Memphis, CityId.Abydos, CityId.Thebes, CityId.Edfu };
            for (int i = 0; i < order.Length; i++)
            {
                var cMeta = KingdomCatalog.GetCity(order[i]);
                float yMax = 0.96f - i * 0.21f;
                float yMin = yMax - 0.18f;

                bool isHere = curCity == order[i];
                bool isDest = hasRoute && def.DestinationCity == order[i];
                bool isOrig = hasRoute && def.OriginCity == order[i];
                bool isDone = session.HasCompletedDestination(order[i]);

                Color border = isDest ? EgyptianUiTheme.GoldAccent : (isHere ? EgyptianUiTheme.SuccessGreen : EgyptianUiTheme.CopperAccent);
                var card = EgyptianUiTheme.CreateFramedPanel(_modalCustomContainer, $"CityCard_{order[i]}",
                    new Vector2(0.17f, yMin), new Vector2(0.83f, yMax), Vector2.zero, Vector2.zero,
                    EgyptianUiTheme.PapyrusBg, border, _catalog != null ? _catalog.uiPanelBeigeLight : null, true);
                _modalDynamicItems.Add(card);

                Sprite cityArt = _cardArt != null ? _cardArt.GetCitySprite(order[i]) : null;
                EgyptianUiTheme.CreateCardArtwork(card.transform, "CityVista", cityArt,
                    EgyptianUiTheme.WarmBrownPanel, border,
                    new Vector2(0.015f, 0.08f), new Vector2(0.32f, 0.92f), Vector2.zero, Vector2.zero, preserveAspect: false);

                string tags = "";
                if (isHere) tags += " [YOU ARE HERE]";
                if (isOrig) tags += " [ORIGIN]";
                if (isDest) tags += " [DESTINATION]";
                if (isDone) tags += " [DELIVERED]";

                int cg = KingdomCatalog.GetBuyPrice(order[i], CargoType.Grain);
                int sg = KingdomCatalog.GetSellPrice(order[i], CargoType.Grain);
                int cc = KingdomCatalog.GetBuyPrice(order[i], CargoType.Copper);
                int sc = KingdomCatalog.GetSellPrice(order[i], CargoType.Copper);

                bool showFastTravel = !IsInMainMenu && _settingsReturnModal != ModalKind.MainMenu && !isHere;
                float textRight = showFastTravel ? 0.76f : 0.98f;
                EgyptianUiTheme.CreateText(card.transform, "CityName", _font, $"{cMeta.DisplayName.ToUpperInvariant()}{tags}", 16,
                    EgyptianUiTheme.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0.34f, 0.56f), new Vector2(textRight, 0.93f), Vector2.zero, Vector2.zero, FontStyle.Bold);
                EgyptianUiTheme.CreateText(card.transform, "Specialty", _font,
                    $"{cMeta.Specialty}\nMarket: Grain {cg}/{sg}d · Copper {cc}/{sc}d", 13,
                    new Color(0.28f, 0.21f, 0.14f, 1f), TextAnchor.UpperLeft,
                    new Vector2(0.34f, 0.06f), new Vector2(textRight, 0.56f), Vector2.zero, Vector2.zero);

                if (showFastTravel)
                {
                    CityId capturedCity = order[i];
                    var goBtn = EgyptianUiTheme.CreatePrimaryButton(card.transform, $"FastTravel_{capturedCity}", _font, "Travel Here",
                        new Vector2(0.77f, 0.18f), new Vector2(0.98f, 0.82f), Vector2.zero, Vector2.zero, 14,
                        () => { _game.PlayUiClick(); _game.FastTravelToCity(capturedCity); }, _catalog);
                    _modalDynamicItems.Add(goBtn.gameObject);
                }
            }

            var backBtn = EgyptianUiTheme.CreatePrimaryButton(_modalCustomContainer, "MapBackBtn", _font, "Back",
                new Vector2(0.34f, 0f), new Vector2(0.66f, 0.10f), Vector2.zero, Vector2.zero, 18,
                () => { _game.PlayUiClick(); _activeModal = _settingsReturnModal == ModalKind.MainMenu && IsInMainMenu ? ModalKind.MainMenu : ModalKind.None; RefreshModal(); }, _catalog);
            _modalDynamicItems.Add(backBtn.gameObject);
        }

        private void BuildSettingsView()
        {
            var s = _game.Settings;
            _modalTitleText.text = "Settings & Accessibility";
            _modalBodyText.text = "All preferences save automatically to PlayerPrefs and apply immediately:";

            AddStepperRow($"Master Volume: {Mathf.RoundToInt(s.MasterVolume * 100)}%",
                () => { s.MasterVolume = Mathf.Clamp01(s.MasterVolume - 0.1f); ApplyAndRefreshSettings(); },
                () => { s.MasterVolume = Mathf.Clamp01(s.MasterVolume + 0.1f); ApplyAndRefreshSettings(); });

            AddStepperRow($"Music Volume: {Mathf.RoundToInt(s.MusicVolume * 100)}%",
                () => { s.MusicVolume = Mathf.Clamp01(s.MusicVolume - 0.1f); ApplyAndRefreshSettings(); },
                () => { s.MusicVolume = Mathf.Clamp01(s.MusicVolume + 0.1f); ApplyAndRefreshSettings(); });

            AddStepperRow($"SFX & Ambience: {Mathf.RoundToInt(s.SfxVolume * 100)}%",
                () => { s.SfxVolume = Mathf.Clamp01(s.SfxVolume - 0.1f); ApplyAndRefreshSettings(); },
                () => { s.SfxVolume = Mathf.Clamp01(s.SfxVolume + 0.1f); ApplyAndRefreshSettings(); });

            AddStepperRow($"Camera Sensitivity: {s.CameraSensitivity:F1}x",
                () => { s.CameraSensitivity = Mathf.Clamp(s.CameraSensitivity - 0.2f, 0.4f, 2.0f); ApplyAndRefreshSettings(); },
                () => { s.CameraSensitivity = Mathf.Clamp(s.CameraSensitivity + 0.2f, 0.4f, 2.0f); ApplyAndRefreshSettings(); });

            AddStepperRow($"UI Scale: {Mathf.RoundToInt(s.UiScale * 100)}%",
                () => { s.UiScale = Mathf.Clamp(s.UiScale - 0.05f, 0.85f, 1.15f); ApplyAndRefreshSettings(); },
                () => { s.UiScale = Mathf.Clamp(s.UiScale + 0.05f, 0.85f, 1.15f); ApplyAndRefreshSettings(); });

            string qName = s.QualityLevel == 0 ? "Fast (30fps)" : (s.QualityLevel == 2 ? "High (60fps)" : "Balanced (60fps)");
            AddSecondaryButton($"Graphics Quality: {qName}", () => { s.QualityLevel = (s.QualityLevel + 1) % 3; ApplyAndRefreshSettings(); });
            AddSecondaryButton($"Invert Camera Y: {(s.InvertCameraY ? "ON" : "OFF")}",
                () => { s.InvertCameraY = !s.InvertCameraY; ApplyAndRefreshSettings(); });
            AddSecondaryButton($"Text Size: {(s.LargeText ? "LARGE" : "NORMAL")}",
                () => { s.LargeText = !s.LargeText; ApplyAndRefreshSettings(); });
            AddSecondaryButton($"Android Vibration: {(s.VibrationEnabled ? "ON" : "OFF")}",
                () => { s.VibrationEnabled = !s.VibrationEnabled; ApplyAndRefreshSettings(); });
            AddSecondaryButton($"On-Screen Touch Controls: {(_input.TouchControlsEnabled ? "ON" : "OFF")}",
                () => { _input.TouchControlsEnabled = !_input.TouchControlsEnabled; ApplyAndRefreshSettings(); });
            string gModeName = (GuidanceMode)s.GuidanceMode switch
            {
                GuidanceMode.Hint => "Hint (Compass & Markers)",
                GuidanceMode.Off => "Off",
                _ => "Guided (Full Tutorial & Spotlight)"
            };
            AddSecondaryButton($"Pharaoh's Guide Mode: {gModeName}",
                () => { s.GuidanceMode = (s.GuidanceMode + 1) % 3; ApplyAndRefreshSettings(); });
            AddSecondaryButton($"Free Play (Unlimited Capacity): {(s.FreePlayUnlimitedCapacity ? "ON" : "OFF")}",
                () => { s.FreePlayUnlimitedCapacity = !s.FreePlayUnlimitedCapacity; ApplyAndRefreshSettings(); });

            AddPrimaryButton("Save & Back", () => { s.Save(); _activeModal = _settingsReturnModal; RefreshModal(); });
            _game?.NotifyGuideImmediateRefresh();
        }

        private void BuildControlsGuideCards(InputBindingLabels bindings)
        {
            var desk = InputBindingLabels.DesktopDefault;
            AddControlGuideCard(
                "ANDROID TOUCH — ON FOOT",
                "• MOVE (Lower-Left Joystick): Drag thumb to walk; push toward outer ring to sprint (or hold RUN).\n" +
                "• Camera Orbit: Drag anywhere on the right half of the screen smoothly.\n" +
                "• USE / TRADE / WAREHOUSE (Lower-Right): Tap when beside a merchant, harbor, warehouse, or board.\n" +
                "• MOUNT CART / BOARD BOAT: Appears automatically beside bottom-right action button when in range.",
                highlight: bindings.TouchMode);

            AddControlGuideCard(
                "ANDROID TOUCH — OX-CART & NILE BOAT",
                "• Steering Pedals (Lower-Left): Hold < LEFT or RIGHT > to steer wheels or felucca rudder.\n" +
                "• Throttles (Lower-Right): Hold GO / SAIL to advance, REV to back up, BRAKE to slow smoothly.\n" +
                "• EXIT VEHICLE: Tap to dismount the Ox-Cart or disembark cleanly at any glowing Nile pier.",
                highlight: bindings.TouchMode);

            AddControlGuideCard(
                "WINDOWS PC — KEYBOARD & MOUSE",
                $"• Movement & Vehicles: {desk.MoveLabel} (hold {desk.RunKey} to sprint on foot, {desk.BrakeKey} to brake vehicles).\n" +
                $"• Camera Orbit: Hold Right Mouse Button + Drag.\n" +
                $"• Interact / Mount: {desk.InteractKey} (station interact / dismount) · {desk.VehicleKey} (quick mount / exit vehicle).\n" +
                $"• Shortcuts: {desk.CargoKey} / Tab = Cargo & Inventory   ·   {desk.MapKey} = Travel Overview   ·   Esc = Pause / Back.",
                highlight: !bindings.TouchMode);
        }

        private void AddControlGuideCard(string title, string details, bool highlight)
        {
            var card = EgyptianUiTheme.CreateFramedPanel(_modalListContainer, "CtrlCard", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                EgyptianUiTheme.PapyrusBg, highlight ? EgyptianUiTheme.GoldAccent : EgyptianUiTheme.CopperAccent,
                _catalog != null ? _catalog.uiPanelBeigeLight : null, true);
            var le = card.AddComponent<LayoutElement>();
            le.minHeight = 134f;
            le.preferredHeight = 138f;
            _modalDynamicItems.Add(card);

            string tag = highlight ? $"{title}  [ACTIVE]" : title;
            EgyptianUiTheme.CreateText(card.transform, "CtrlTitle", _font, tag, 17,
                EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.72f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -4f), FontStyle.Bold);

            EgyptianUiTheme.CreateText(card.transform, "CtrlBody", _font, details, 15,
                new Color(0.20f, 0.14f, 0.09f, 1f), TextAnchor.UpperLeft,
                new Vector2(0f, 0.04f), new Vector2(1f, 0.72f), new Vector2(14f, 4f), new Vector2(-14f, 0f));
        }

        private Button CreateTrackedPrimaryButton(string label, Action onClick)
        {
            var btn = EgyptianUiTheme.CreatePrimaryButton(_modalListContainer, "ModalPrimary", _font, label,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 18,
                () => { _game?.PlayUiClick(); onClick?.Invoke(); }, _catalog);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 48f;
            le.preferredHeight = 50f;
            _modalDynamicItems.Add(btn.gameObject);
            return btn;
        }

        private Button CreateTrackedSecondaryButton(string label, Action onClick)
        {
            var btn = EgyptianUiTheme.CreateSecondaryButton(_modalListContainer, "ModalSecondary", _font, label,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 17,
                () => { _game?.PlayUiClick(); onClick?.Invoke(); }, _catalog);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 48f;
            _modalDynamicItems.Add(btn.gameObject);
            return btn;
        }

        private void ApplyAndRefreshSettings()
        {
            _game.Settings.Save();
            _game.ApplySettings();
            RefreshModal();
        }

        private void AddStepperRow(string label, Action onMinus, Action onPlus)
        {
            var row = CreateHorizontalRow(44f);
            EgyptianUiTheme.CreateText(row.transform, "Lbl", _font, label, 17, EgyptianUiTheme.ParchmentText, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.66f, 1f), new Vector2(6f, 0f), Vector2.zero, FontStyle.Bold);
            EgyptianUiTheme.CreateSecondaryButton(row.transform, "Minus", _font, " - ",
                new Vector2(0.68f, 0.06f), new Vector2(0.83f, 0.94f), Vector2.zero, Vector2.zero, 18,
                () => { _game.PlayUiClick(); onMinus?.Invoke(); }, _catalog);
            EgyptianUiTheme.CreatePrimaryButton(row.transform, "Plus", _font, " + ",
                new Vector2(0.85f, 0.06f), new Vector2(1f, 0.94f), Vector2.zero, Vector2.zero, 18,
                () => { _game.PlayUiClick(); onPlus?.Invoke(); }, _catalog);
        }

        private GameObject CreateHorizontalRow(float minHeight)
        {
            var row = EgyptianUiTheme.CreatePanel(_modalListContainer, "ModalRow", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.24f, 0.17f, 0.11f, 0.72f), null, false);
            var le = row.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;
            _modalDynamicItems.Add(row);
            return row;
        }

        private void AddPrimaryButton(string label, Action onClick)
        {
            var btn = EgyptianUiTheme.CreatePrimaryButton(_modalListContainer, "ModalPrimary", _font, label,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 18,
                () => { _game?.PlayUiClick(); onClick?.Invoke(); }, _catalog);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 48f;
            le.preferredHeight = 50f;
            _modalDynamicItems.Add(btn.gameObject);
        }

        private void AddSecondaryButton(string label, Action onClick)
        {
            var btn = EgyptianUiTheme.CreateSecondaryButton(_modalListContainer, "ModalSecondary", _font, label,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 17,
                () => { _game?.PlayUiClick(); onClick?.Invoke(); }, _catalog);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 48f;
            _modalDynamicItems.Add(btn.gameObject);
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("PharaohsCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            _scaler = canvasGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920f, 1080f);
            _scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            _safeRoot = safeGo.AddComponent<RectTransform>();
            EgyptianUiTheme.ApplySafeArea(_safeRoot);

            _hudGameplayRoot = new GameObject("GameplayHudRoot");
            _hudGameplayRoot.transform.SetParent(_safeRoot, false);
            var gRt = _hudGameplayRoot.AddComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero; gRt.anchorMax = Vector2.one; gRt.offsetMin = Vector2.zero; gRt.offsetMax = Vector2.zero;

            // Touch Controls go under GameplayHudRoot before TopBar so buttons remain unblocked
            BuildTouchControls(_hudGameplayRoot.transform);

            // Top Bar (City | Treasury | Active Hold Capacity Bar | CARGO | MAP | MISSIONS | MENU)
            var topBar = EgyptianUiTheme.CreateFramedPanel(_hudGameplayRoot.transform, "TopBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -66f), new Vector2(-18f, -12f),
                EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent,
                _catalog != null ? _catalog.uiPanelBrown : null, true);

            _cityBadgeText = EgyptianUiTheme.CreateText(topBar.transform, "CityBadge", _font, "THEBES", 20,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.14f, 1f), new Vector2(16f, 0f), Vector2.zero, FontStyle.Bold);

            _treasuryText = EgyptianUiTheme.CreateText(topBar.transform, "TreasuryText", _font, "260 Deben", 19,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleLeft,
                new Vector2(0.14f, 0f), new Vector2(0.28f, 1f), new Vector2(6f, 0f), Vector2.zero, FontStyle.Bold);

            EgyptianUiTheme.CreateProgressBar(topBar.transform, "ActiveHoldBar", _font,
                new Vector2(0.28f, 0.16f), new Vector2(0.56f, 0.84f), Vector2.zero, Vector2.zero,
                EgyptianUiTheme.GoldAccent, _catalog,
                out _topHoldFillRt, out _topHoldFillImg, out _topHoldBarText);

            var cargoBtn = EgyptianUiTheme.CreateSecondaryButton(topBar.transform, "BtnCargo", _font, "CARGO",
                new Vector2(0.58f, 0.10f), new Vector2(0.68f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); ToggleInventoryModal(); }, _catalog);
            _btnCargoLabel = cargoBtn.GetComponentInChildren<Text>();
            _btnCargoRt = cargoBtn.GetComponent<RectTransform>();

            var mapBtn = EgyptianUiTheme.CreateSecondaryButton(topBar.transform, "BtnMap", _font, "MAP",
                new Vector2(0.69f, 0.10f), new Vector2(0.78f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); ToggleTravelMapModal(); }, _catalog);
            _btnMapLabel = mapBtn.GetComponentInChildren<Text>();
            _btnMapRt = mapBtn.GetComponent<RectTransform>();

            var missionsBtn = EgyptianUiTheme.CreatePrimaryButton(topBar.transform, "BtnMissions", _font, "MISSIONS",
                new Vector2(0.79f, 0.10f), new Vector2(0.90f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); OpenMissionBoard(); }, _catalog);
            _btnMissionsRt = missionsBtn.GetComponent<RectTransform>();

            EgyptianUiTheme.CreateSecondaryButton(topBar.transform, "BtnPause", _font, "MENU",
                new Vector2(0.91f, 0.10f), new Vector2(0.99f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); HandleEscapeOrPause(); }, _catalog);

            // Collapsible Mission Tracker (Top-Left: width 432px, never touches centered Compass)
            var trackerGo = EgyptianUiTheme.CreateFramedPanel(_hudGameplayRoot.transform, "MissionTrackerCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -270f), new Vector2(450f, -74f),
                EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent,
                _catalog != null ? _catalog.uiPanelBrown : null, true);
            _trackerRect = trackerGo.GetComponent<RectTransform>();

            _trackerTitleText = EgyptianUiTheme.CreateText(trackerGo.transform, "TrackerTitle", _font, "MISSION", 18,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -40f), new Vector2(-56f, -6f), FontStyle.Bold);

            var collapseBtn = EgyptianUiTheme.CreateSecondaryButton(trackerGo.transform, "BtnCollapseTracker", _font, "-",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-50f, -40f), new Vector2(-8f, -8f), 18,
                ToggleTrackerCollapsed, _catalog);
            _trackerToggleBtnText = collapseBtn.GetComponentInChildren<Text>();

            _trackerBodyGo = new GameObject("TrackerBody");
            _trackerBodyGo.transform.SetParent(trackerGo.transform, false);
            var bodyRt = _trackerBodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = Vector2.zero; bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(12f, 8f); bodyRt.offsetMax = new Vector2(-12f, -42f);

            _trackerArtGo = EgyptianUiTheme.CreateCardArtwork(_trackerBodyGo.transform, "TrackerArt", null,
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.GoldAccent,
                new Vector2(0f, 0.30f), new Vector2(0f, 0.96f), new Vector2(0f, 0f), new Vector2(60f, 0f), preserveAspect: false);
            _trackerArtImg = _trackerArtGo.transform.Find("ArtImage")?.GetComponent<Image>();

            _trackerRouteText = EgyptianUiTheme.CreateText(_trackerBodyGo.transform, "TrackerRoute", _font, "THEBES -> ABYDOS", 15,
                EgyptianUiTheme.GoldAccent, TextAnchor.UpperLeft,
                new Vector2(0f, 0.78f), new Vector2(1f, 1f), new Vector2(68f, 0f), Vector2.zero, FontStyle.Bold);
            _trackerRouteRt = _trackerRouteText.rectTransform;

            _trackerStepText = EgyptianUiTheme.CreateText(_trackerBodyGo.transform, "TrackerStep", _font, "Loading...", 16,
                EgyptianUiTheme.ParchmentText, TextAnchor.UpperLeft,
                new Vector2(0f, 0.28f), new Vector2(1f, 0.78f), new Vector2(68f, 0f), Vector2.zero);
            _trackerStepRt = _trackerStepText.rectTransform;

            EgyptianUiTheme.CreateProgressBar(_trackerBodyGo.transform, "TrackerBar", _font,
                new Vector2(0f, 0f), new Vector2(1f, 0.24f), Vector2.zero, Vector2.zero,
                EgyptianUiTheme.SuccessGreen, _catalog,
                out _trackerFillRt, out _trackerFillImg, out _trackerBarText);

            // Navigation Guide (Compass Strip + Pooled Screen Markers)
            var navGo = new GameObject("NavigationGuideUi");
            navGo.transform.SetParent(_hudGameplayRoot.transform, false);
            var navRt = navGo.AddComponent<RectTransform>();
            navRt.anchorMin = Vector2.zero; navRt.anchorMax = Vector2.one; navRt.offsetMin = Vector2.zero; navRt.offsetMax = Vector2.zero;
            Navigation = navGo.AddComponent<NavigationGuideUi>();
            Navigation.Initialize(_safeRoot, _canvas, _font, _catalog);

            // Stacked non-blocking toast notifications centered cleanly below Compass (y: -138..-186, -192..-240)
            for (int i = 0; i < 2; i++)
            {
                float yTop = -138f - i * 54f;
                float yBot = yTop - 48f;
                var toastGo = EgyptianUiTheme.CreateFramedPanel(_safeRoot, $"ToastSlot_{i}",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-280f, yBot), new Vector2(280f, yTop),
                    EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent, null, raycast: false);
                var lbl = EgyptianUiTheme.CreateText(toastGo.transform, "ToastText", _font, "", 17,
                    EgyptianUiTheme.ParchmentText, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f), FontStyle.Bold, false);
                toastGo.SetActive(false);
                _toastSlots.Add(new ToastEntry
                {
                    Root = toastGo,
                    Bg = toastGo.GetComponent<Image>(),
                    Border = toastGo.GetComponent<Outline>(),
                    Label = lbl
                });
            }

            // Desktop PC Contextual Prompt Pill
            _pcPromptBox = EgyptianUiTheme.CreateFramedPanel(_hudGameplayRoot.transform, "PcPromptBox",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-260f, 36f), new Vector2(260f, 92f),
                EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent,
                _catalog != null ? _catalog.uiPanelBrown : null, raycast: false);
            _pcPromptText = EgyptianUiTheme.CreateText(_pcPromptBox.transform, "PcPromptText", _font, "E — Interact", 20,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f), FontStyle.Bold, false);
            _pcPromptBox.SetActive(false);

            // Modal Backdrop + Responsive Center Modal
            _modalBackdrop = EgyptianUiTheme.CreatePanel(_safeRoot, "ModalBackdrop",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.05f, 0.04f, 0.03f, 0.58f), null, raycast: true);
            _modalBackdrop.SetActive(false);

            _modalRoot = EgyptianUiTheme.CreateFramedPanel(_safeRoot, "ModalRoot",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-540f, -390f), new Vector2(540f, 390f),
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.GoldAccent,
                _catalog != null ? _catalog.uiPanelBrown : null, true);
            _modalRootRt = _modalRoot.GetComponent<RectTransform>();

            _modalTitleText = EgyptianUiTheme.CreateText(_modalRoot.transform, "ModalTitle", _font, "Title", 25,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.87f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-20f, -8f), FontStyle.Bold);

            _modalBodyText = EgyptianUiTheme.CreateText(_modalRoot.transform, "ModalBody", _font, "Body", 17,
                EgyptianUiTheme.ParchmentText, TextAnchor.UpperLeft,
                new Vector2(0f, 0.72f), new Vector2(1f, 0.87f), new Vector2(24f, 0f), new Vector2(-24f, -4f));

            var scrollGo = EgyptianUiTheme.CreatePanel(_modalRoot.transform, "ModalListScroll",
                new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.70f), Vector2.zero, Vector2.zero,
                new Color(0.11f, 0.08f, 0.05f, 0.45f), null, true);
            scrollGo.AddComponent<RectMask2D>();
            var sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f); contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero; contentRt.offsetMax = Vector2.zero;
            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = contentRt;

            _modalListScrollRect = scrollGo.GetComponent<RectTransform>();
            _modalListContainer = contentGo.transform;

            var customGo = new GameObject("ModalCustomRoot");
            customGo.transform.SetParent(_modalRoot.transform, false);
            _modalCustomContainer = customGo.AddComponent<RectTransform>();
            _modalCustomContainer.anchorMin = new Vector2(0.04f, 0.04f);
            _modalCustomContainer.anchorMax = new Vector2(0.96f, 0.71f);
            _modalCustomContainer.offsetMin = Vector2.zero;
            _modalCustomContainer.offsetMax = Vector2.zero;
            customGo.SetActive(false);

            _modalRoot.SetActive(false);

            // UI Spotlight Overlay placed right above modals/HUD, strictly below Royal Advisor card
            _spotlight = gameObject.AddComponent<UiSpotlightController>();
            _spotlight.Initialize(_safeRoot);

            BuildPharaohGuidePanel(_safeRoot);
            for (int i = 0; i < _toastSlots.Count; i++)
            {
                if (_toastSlots[i].Root != null) _toastSlots[i].Root.transform.SetAsLastSibling();
            }
        }

        private void BuildPharaohGuidePanel(Transform parent)
        {
            var panel = EgyptianUiTheme.CreateFramedPanel(parent, "PharaohGuidePanel",
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-516f, -280f), new Vector2(-18f, -74f),
                EgyptianUiTheme.DarkBrownBg, EgyptianUiTheme.GoldAccent,
                _catalog != null ? _catalog.uiPanelBrown : null, true);
            _guidePanelRt = panel.GetComponent<RectTransform>();

            _guideStageText = EgyptianUiTheme.CreateText(panel.transform, "GuideStage", _font, "PHARAOH'S GUIDE", 15,
                EgyptianUiTheme.GoldAccent, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -36f), new Vector2(-216f, -6f), FontStyle.Bold);

            _guideStepBadgeText = EgyptianUiTheme.CreateText(panel.transform, "GuideStepBadge", _font, "Step 1/12", 14,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-212f, -36f), new Vector2(-104f, -6f), FontStyle.Bold);

            _guideSkipBtn = EgyptianUiTheme.CreateSecondaryButton(panel.transform, "BtnGuideSkip", _font, "Skip",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-96f, -36f), new Vector2(-46f, -8f), 13,
                () => { _game?.PlayUiClick(); _game?.SkipGuideStep(); }, _catalog);

            var colBtn = EgyptianUiTheme.CreateSecondaryButton(panel.transform, "BtnGuideCollapse", _font, "-",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-42f, -36f), new Vector2(-8f, -8f), 17,
                ToggleGuideCollapsed, _catalog);
            _guideCollapseBtnText = colBtn.GetComponentInChildren<Text>();

            _guideBodyGo = new GameObject("GuideBody");
            _guideBodyGo.transform.SetParent(panel.transform, false);
            var bodyRt = _guideBodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = Vector2.zero; bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(12f, 8f); bodyRt.offsetMax = new Vector2(-12f, -40f);

            _guideInstructionText = EgyptianUiTheme.CreateText(_guideBodyGo.transform, "GuideInstruction", _font, "", 16,
                EgyptianUiTheme.ParchmentText, TextAnchor.UpperLeft,
                new Vector2(0f, 0.44f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, FontStyle.Bold);

            _guideActionText = EgyptianUiTheme.CreateText(_guideBodyGo.transform, "GuideActionHint", _font, "", 13,
                EgyptianUiTheme.GoldAccent, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.44f), Vector2.zero, Vector2.zero);

            panel.SetActive(false);
        }

        private void BuildTouchControls(Transform parent)
        {
            _touchRoot = new GameObject("TouchControlsRoot");
            _touchRoot.transform.SetParent(parent, false);
            var trt = _touchRoot.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            // Camera drag zone rendered FIRST so higher-sibling action buttons consume touches without dragging camera
            var dragGo = new GameObject("CameraDragZone");
            dragGo.transform.SetParent(_touchRoot.transform, false);
            var drt = dragGo.AddComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.36f, 0f);
            drt.anchorMax = new Vector2(1f, 0.88f);
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            dragGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            dragGo.AddComponent<TouchCameraDragZone>().InputTarget = _input;

            // ON-FOOT CONTROLS (Lower-Left Joystick + Sprint, Lower-Right Contextual Action + Quick Board)
            _touchFootRoot = new GameObject("TouchFootRoot");
            _touchFootRoot.transform.SetParent(_touchRoot.transform, false);
            var frt = _touchFootRoot.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;

            var joyBg = EgyptianUiTheme.CreateFramedPanel(_touchFootRoot.transform, "JoystickBase",
                Vector2.zero, Vector2.zero, new Vector2(28f, 26f), new Vector2(256f, 254f),
                new Color(0.14f, 0.10f, 0.07f, 0.70f), EgyptianUiTheme.CopperAccent, null, true);
            EgyptianUiTheme.CreateText(joyBg.transform, "JoyLabel", _font, "MOVE", 14,
                EgyptianUiTheme.ParchmentText, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0f, 8f), Vector2.zero, FontStyle.Bold, false);
            var knob = EgyptianUiTheme.CreateFramedPanel(joyBg.transform, "JoystickKnob",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-38f, -38f), new Vector2(38f, 38f),
                EgyptianUiTheme.GoldAccent, EgyptianUiTheme.InkDark, null, false);
            var jc = joyBg.AddComponent<TouchJoystickZone>();
            jc.InputTarget = _input;
            jc.Knob = knob.GetComponent<RectTransform>();
            _touchJoystickRt = joyBg.GetComponent<RectTransform>();

            CreateHoldButton(_touchFootRoot.transform, "BtnTouchRun", "RUN", Vector2.zero, Vector2.zero,
                new Vector2(272f, 38f), new Vector2(372f, 134f),
                EgyptianUiTheme.SecondaryButtonFill, EgyptianUiTheme.ParchmentText,
                held => _input.SetTouchRun(held));

            _touchInteractBtn = EgyptianUiTheme.CreatePrimaryButton(_touchFootRoot.transform, "BtnTouchInteract", _font, "USE",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-212f, 44f), new Vector2(-32f, 146f), 20,
                () => _input.TriggerTouchInteract(), _catalog);
            _touchInteractText = _touchInteractBtn.GetComponentInChildren<Text>();

            var boardBtn = EgyptianUiTheme.CreateButton(_touchFootRoot.transform, "BtnQuickBoard", _font, "MOUNT CART",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-396f, 44f), new Vector2(-224f, 146f),
                EgyptianUiTheme.NileBlue, EgyptianUiTheme.GoldAccent, EgyptianUiTheme.ParchmentText, 18,
                () => _input.TriggerTouchVehicle(), _catalog != null ? _catalog.uiButtonBlue : null);
            _touchQuickBoardGo = boardBtn.gameObject;
            _touchQuickBoardRt = _touchQuickBoardGo.GetComponent<RectTransform>();
            _touchQuickBoardText = boardBtn.GetComponentInChildren<Text>();
            _touchQuickBoardGo.SetActive(false);

            // VEHICLE CONTROLS (Steering Pedals Left, GO / REV / BRAKE / EXIT Right)
            _touchVehicleRoot = new GameObject("TouchVehicleRoot");
            _touchVehicleRoot.transform.SetParent(_touchRoot.transform, false);
            var vrt = _touchVehicleRoot.AddComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;

            CreateHoldButton(_touchVehicleRoot.transform, "BtnSteerLeft", "< LEFT", Vector2.zero, Vector2.zero,
                new Vector2(32f, 40f), new Vector2(166f, 146f),
                EgyptianUiTheme.SecondaryButtonFill, EgyptianUiTheme.ParchmentText, held => _input.SetTouchLeft(held));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnSteerRight", "RIGHT >", Vector2.zero, Vector2.zero,
                new Vector2(180f, 40f), new Vector2(314f, 146f),
                EgyptianUiTheme.SecondaryButtonFill, EgyptianUiTheme.ParchmentText, held => _input.SetTouchRight(held));

            CreateHoldButton(_touchVehicleRoot.transform, "BtnBrake", "BRAKE", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-468f, 40f), new Vector2(-342f, 134f),
                new Color(0.44f, 0.28f, 0.14f, 0.92f), EgyptianUiTheme.ParchmentText, held => _input.SetTouchBrake(held));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnReverse", "REV", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-328f, 40f), new Vector2(-198f, 134f),
                EgyptianUiTheme.WarningTerracotta, EgyptianUiTheme.ParchmentText, held => _input.SetTouchReverse(held));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnAccel", "GO / SAIL", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-184f, 40f), new Vector2(-32f, 152f),
                EgyptianUiTheme.SuccessGreen, EgyptianUiTheme.ParchmentText, held => _input.SetTouchForward(held));

            var exitBtn = EgyptianUiTheme.CreateButton(_touchVehicleRoot.transform, "BtnExitVehicle", _font, "EXIT VEHICLE",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-214f, 168f), new Vector2(-32f, 256f),
                EgyptianUiTheme.NileBlue, EgyptianUiTheme.GoldAccent, EgyptianUiTheme.ParchmentText, 18,
                () => _input.TriggerTouchVehicle(), _catalog != null ? _catalog.uiButtonBlue : null);
            _touchExitVehicleRt = exitBtn.GetComponent<RectTransform>();
        }

        private void CreateHoldButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bg, Color textCol, Action<bool> onHold)
        {
            var go = EgyptianUiTheme.CreateFramedPanel(parent, name, aMin, aMax, oMin, oMax, bg, EgyptianUiTheme.CopperAccent, null, true);
            go.AddComponent<TouchHoldButton>().OnHoldChanged = onHold;
            EgyptianUiTheme.CreateText(go.transform, "Label", _font, label, 18, textCol, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-6f, -4f), FontStyle.Bold, false);
        }

        private static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }
}
