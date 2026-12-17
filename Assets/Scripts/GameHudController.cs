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
            private const float Radius = 64f;

            public void OnPointerDown(PointerEventData eventData) => UpdateStick(eventData);
            public void OnDrag(PointerEventData eventData) => UpdateStick(eventData);
            public void OnPointerUp(PointerEventData eventData)
            {
                InputTarget?.SetTouchMove(Vector2.zero);
                if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            }

            private void UpdateStick(PointerEventData eventData)
            {
                var rt = (RectTransform)transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out Vector2 local))
                {
                    Vector2 clamped = Vector2.ClampMagnitude(local, Radius);
                    if (Knob != null) Knob.anchoredPosition = clamped;
                    InputTarget?.SetTouchMove(clamped / Radius);
                }
            }
        }

        private sealed class TouchCameraDragZone : MonoBehaviour, IDragHandler
        {
            public PlayerInputHandler InputTarget;
            public void OnDrag(PointerEventData eventData) => InputTarget?.AddTouchLook(eventData.delta);
        }

        private sealed class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            public Action<bool> OnHoldChanged;
            public void OnPointerDown(PointerEventData eventData) => OnHoldChanged?.Invoke(true);
            public void OnPointerUp(PointerEventData eventData) => OnHoldChanged?.Invoke(false);
            public void OnPointerExit(PointerEventData eventData) => OnHoldChanged?.Invoke(false);
        }

        private RoadsOfThePharaohsGame _game;
        private PlayerInputHandler _input;
        private VisualAssetCatalog _catalog;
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
        private Button _touchInteractBtn;
        private Text _touchInteractText;
        private GameObject _touchQuickBoardGo;
        private Text _touchQuickBoardText;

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

        public void Initialize(RoadsOfThePharaohsGame game, PlayerInputHandler input)
        {
            _game = game;
            _input = input;
            _catalog = VisualAssetCatalog.Instance;
            _font = EgyptianUiTheme.ResolveFont();
            EnsureEventSystem();
            BuildUi();
            ApplySettings(_game.Settings);
            OpenMainMenu();
        }

        public void ApplySettings(GameSettingsData settings)
        {
            if (settings == null || _scaler == null) return;
            float s = Mathf.Clamp(settings.UiScale, 0.85f, 1.15f);
            _scaler.referenceResolution = new Vector2(1920f / s, 1080f / s);

            int textBoost = settings.LargeText ? 3 : 0;
            if (_trackerStepText != null) _trackerStepText.fontSize = 16 + textBoost;
            if (_modalBodyText != null) _modalBodyText.fontSize = 17 + textBoost;
            if (_pcPromptText != null) _pcPromptText.fontSize = 20 + textBoost;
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
                _trackerRect.offsetMin = new Vector2(18f, _trackerCollapsed ? -122f : -260f);
                _trackerRect.offsetMax = new Vector2(428f, -74f);
            }
            _game?.PlayUiClick();
        }

        public void RefreshModal()
        {
            if (_modalRoot == null) return;
            for (int i = 0; i < _modalDynamicItems.Count; i++) Destroy(_modalDynamicItems[i]);
            _modalDynamicItems.Clear();

            if (_activeModal == ModalKind.None)
            {
                if (_modalBackdrop != null) _modalBackdrop.SetActive(false);
                _modalRoot.SetActive(false);
                ForceHudRefresh();
                return;
            }

            if (_modalBackdrop != null) _modalBackdrop.SetActive(true);
            _modalRoot.SetActive(true);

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
                    _modalBodyText.text = "Accept any available contract or retry an expired delivery. Rewards are paid once per contract:";
                    foreach (var def in MissionBoardCatalog.All)
                    {
                        var st = session.GetMissionState(def.Id);
                        string orig = KingdomCatalog.GetCity(def.OriginCity).DisplayName;
                        string dest = KingdomCatalog.GetCity(def.DestinationCity).DisplayName;
                        string tag = st.Status switch
                        {
                            MissionStatus.Active => "ACTIVE",
                            MissionStatus.Completed => "DONE",
                            MissionStatus.Failed => "RETRY",
                            _ => "ACCEPT"
                        };
                        string timed = def.TimeLimitSeconds > 0f ? $" [{Mathf.RoundToInt(def.TimeLimitSeconds)}s]" : string.Empty;
                        string label = $"[{tag}] {def.Title} ({orig} -> {dest}, +{def.RewardDeben}d){timed}";
                        AddSecondaryButton(label, () =>
                        {
                            if (st.Status == MissionStatus.Completed) ShowToast($"{def.Title} is already completed!", ToastKind.Info);
                            else { _game.UiAcceptMission(def.Id); RefreshModal(); }
                        });
                    }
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
                        $"Market Prices — Grain: Buy {bG}d / Sell {sG}d  |  Timber: Buy {bT}d / Sell {sT}d  |  Copper: Buy {bC}d / Sell {sC}d\n" +
                        $"Satchel: {session.Satchel.FormatCompactSummary()} ({session.Satchel.UsedCapacityUnits}/{session.Satchel.MaxCapacityUnits})   ·   Ox-Cart: {session.CartHold.FormatCompactSummary()} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})";
                    AddMarketBuyRow("Emmer Grain", CargoType.Grain, bG);
                    AddMarketBuyRow("Cedar Timber", CargoType.Timber, bT);
                    AddMarketBuyRow("Copper Ingots", CargoType.Copper, bC);
                    AddPrimaryButton($"Sell All Market Cargo at {cityName}", () => { _game.UiSellAllAtCity(_modalCity); RefreshModal(); });
                    AddSecondaryButton("Load All Satchel -> Ox-Cart", () => { _game.UiTransferSatchelToCart(); RefreshModal(); });
                    AddSecondaryButton("Open Cargo & Holds", () => { _activeModal = ModalKind.Inventory; RefreshModal(); });
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.WarehouseDelivery:
                    _modalTitleText.text = $"{cityName} Warehouse & Granary";
                    _modalBodyText.text =
                        $"Active Contract: {session.ActiveMissionDef?.Title ?? "None"}\n" +
                        $"Total Owned — Grain: {session.GetTotalOwnedCount(CargoType.Grain)}  ·  Timber: {session.GetTotalOwnedCount(CargoType.Timber)}  ·  Copper: {session.GetTotalOwnedCount(CargoType.Copper)}  ·  Livestock: {session.GetTotalOwnedCount(CargoType.Livestock)}";
                    AddPrimaryButton($"Deliver Mission Supplies to {cityName}", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                    AddSecondaryButton("Transfer Satchel -> Ox-Cart", () => { _game.UiTransferSatchelToCart(); RefreshModal(); });
                    AddSecondaryButton("Open Cargo & Holds", () => { _activeModal = ModalKind.Inventory; RefreshModal(); });
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.LivestockPen:
                    _modalTitleText.text = $"{cityName} Livestock Yard";
                    _modalBodyText.text =
                        $"Livestock occupies 3 capacity units per animal and renders visibly in wooden pens.\n" +
                        $"Ox-Cart Animals: {session.CartHold.GetQuantity(CargoType.Livestock)} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})   ·   Nile Boat Animals: {session.BoatHold.GetQuantity(CargoType.Livestock)} ({session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits})";
                    AddPrimaryButton("Load 1 Animal onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Livestock, 1, session.CartHold); RefreshModal(); });
                    AddPrimaryButton("Load 2 Animals onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Livestock, 2, session.CartHold); RefreshModal(); });
                    AddSecondaryButton("Transfer Cargo Ox-Cart -> Nile Boat", () => { _game.UiTransferCartToBoat(); RefreshModal(); });
                    AddPrimaryButton($"Deliver Livestock to {cityName} Yard", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.MilitaryPost:
                    _modalTitleText.text = $"{cityName} Military Garrison";
                    _modalBodyText.text =
                        $"Soldiers board visibly onto your Ox-Cart or Nile Felucca (2 capacity units each).\n" +
                        $"Cart Escort: {session.CartHold.GetQuantity(CargoType.Soldiers)}   ·   Boat Garrison: {session.BoatHold.GetQuantity(CargoType.Soldiers)}";
                    AddPrimaryButton("Muster 2 Soldiers onto Ox-Cart", () => { _game.UiCollectSpecial(CargoType.Soldiers, 2, session.CartHold); RefreshModal(); });
                    AddPrimaryButton("Muster 4 Soldiers onto Nile Boat", () => { _game.UiCollectSpecial(CargoType.Soldiers, 4, session.BoatHold); RefreshModal(); });
                    AddPrimaryButton($"Deploy Garrison at {cityName}", () => { _game.UiDeliverToCity(_modalCity); RefreshModal(); });
                    AddSecondaryButton("Close", CloseModal);
                    break;

                case ModalKind.HarborTransfer:
                    _modalTitleText.text = $"{cityName} Nile Harbor";
                    _modalBodyText.text =
                        $"Ox-Cart: {session.CartHold.FormatCompactSummary()} ({session.CartHold.UsedCapacityUnits}/{session.CartHold.MaxCapacityUnits})\n" +
                        $"Nile Boat: {session.BoatHold.FormatCompactSummary()} ({session.BoatHold.UsedCapacityUnits}/{session.BoatHold.MaxCapacityUnits})\n" +
                        $"Satchel: {session.Satchel.FormatCompactSummary()} ({session.Satchel.UsedCapacityUnits}/{session.Satchel.MaxCapacityUnits})";
                    AddPrimaryButton("Load All (Satchel + Cart) -> Nile Boat", () => { _game.UiTransferAllToBoat(); RefreshModal(); });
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
                    _modalBodyText.text =
                        "WINDOWS PC:\n" +
                        "  WASD / Arrows: Walk, Drive Ox-Cart, or Sail Boat   |   Shift: Sprint\n" +
                        "  Hold Right-Mouse + Drag: Orbit Camera   |   Space: Vehicle Brake\n" +
                        "  E: Contextual Interact / Talk / Load / Exit   |   F: Quick Mount or Exit Vehicle\n" +
                        "  I or Tab: Cargo & Inventory   |   M: Travel Overview   |   Esc: Pause / Back\n\n" +
                        "ANDROID TOUCH:\n" +
                        "  Bottom-Left: Virtual Joystick (+ RUN button) on foot; Steering Pedals in vehicles\n" +
                        "  Bottom-Right: Contextual Action, MOUNT / BOARD, or GO / REV / BRAKE / EXIT\n" +
                        "  Right Screen Half: Drag smoothly to orbit camera";
                    AddPrimaryButton("Back", () => { _activeModal = _settingsReturnModal; RefreshModal(); });
                    break;

                case ModalKind.PauseMenu:
                    _modalTitleText.text = "Journey Paused";
                    _modalBodyText.text =
                        $"City: {cityName}   ·   Treasury: {session.MoneyDeben} Deben   ·   Contracts: {session.CompletedMissionCount}/{MissionBoardCatalog.All.Count}";
                    AddPrimaryButton("Resume Journey", CloseModal);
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
        }

        private void AddMarketBuyRow(string cargoName, CargoType type, int unitPrice)
        {
            var row = CreateHorizontalRow(48f);
            EgyptianUiTheme.CreateText(row.transform, "Name", _font, $"{cargoName} ({unitPrice}d)", 17,
                EgyptianUiTheme.ParchmentText, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.46f, 1f), new Vector2(6f, 0f), Vector2.zero, FontStyle.Bold);
            EgyptianUiTheme.CreatePrimaryButton(row.transform, "Buy1", _font, $"+1 ({unitPrice}d)",
                new Vector2(0.47f, 0.08f), new Vector2(0.72f, 0.92f), Vector2.zero, Vector2.zero, 16,
                () => { _game.PlayUiClick(); _game.UiBuy(_modalCity, type, 1); RefreshModal(); }, _catalog);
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
            EgyptianUiTheme.SetProgressBar(fillRt, fillImg, barLbl, used, max, $"{used} / {max} ({pct}% FULL · {rem} free)");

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

                string badge = type switch
                {
                    CargoType.Grain => "[GRN]",
                    CargoType.Timber => "[TMB]",
                    CargoType.Copper => "[CPR]",
                    CargoType.Livestock => "[LIV]",
                    _ => "[SOL]"
                };
                EgyptianUiTheme.CreateText(card.transform, $"Row_{type}", _font,
                    $"{badge} {info.DisplayName}: {qty} ({qty * info.WeightUnits}u)", 15,
                    EgyptianUiTheme.InkDark, TextAnchor.MiddleLeft,
                    new Vector2(0.03f, yMin), new Vector2(0.68f, yMax), Vector2.zero, Vector2.zero, FontStyle.Bold);

                CargoType capturedType = type;
                var mvBtn = EgyptianUiTheme.CreatePrimaryButton(card.transform, $"Move_{type}", _font, $"{moveVerb}",
                    new Vector2(0.70f, yMin), new Vector2(0.97f, yMax), Vector2.zero, Vector2.zero, 13,
                    () => { _game.PlayUiClick(); _game.UiTransferSingle(hold, moveTarget, capturedType, 1); RefreshModal(); }, _catalog);
                _modalDynamicItems.Add(mvBtn.gameObject);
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
                $"Total Units Delivered: {session.TotalDeliveredUnits}\n" +
                $"Total Market Units Sold: {session.TotalSoldUnits}\n" +
                $"Total Revenue & Rewards: {session.TotalEarnedDeben} Deben\n" +
                $"Grain: {session.GetDeliveredCount(CargoType.Grain)}  ·  Timber: {session.GetDeliveredCount(CargoType.Timber)}  ·  Copper: {session.GetDeliveredCount(CargoType.Copper)}\n" +
                $"Livestock: {session.GetDeliveredCount(CargoType.Livestock)}  ·  Soldiers: {session.GetDeliveredCount(CargoType.Soldiers)}";

            EgyptianUiTheme.CreateText(card.transform, "DeliveredSummary", _font, summary, 15,
                EgyptianUiTheme.InkDark, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.78f), Vector2.zero, Vector2.zero);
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
                    new Vector2(0.18f, yMin), new Vector2(0.82f, yMax), Vector2.zero, Vector2.zero,
                    EgyptianUiTheme.PapyrusBg, border, _catalog != null ? _catalog.uiPanelBeigeLight : null, true);
                _modalDynamicItems.Add(card);

                string tags = "";
                if (isHere) tags += " [YOU ARE HERE]";
                if (isOrig) tags += " [ORIGIN]";
                if (isDest) tags += " [DESTINATION]";
                if (isDone) tags += " [DELIVERED]";

                EgyptianUiTheme.CreateText(card.transform, "CityName", _font, $"{cMeta.DisplayName.ToUpperInvariant()}{tags}", 17,
                    EgyptianUiTheme.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0.03f, 0.48f), new Vector2(0.97f, 0.94f), Vector2.zero, Vector2.zero, FontStyle.Bold);
                EgyptianUiTheme.CreateText(card.transform, "Specialty", _font, cMeta.Specialty, 14,
                    new Color(0.32f, 0.24f, 0.16f, 1f), TextAnchor.LowerLeft,
                    new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.48f), Vector2.zero, Vector2.zero);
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

            AddPrimaryButton("Save & Back", () => { s.Save(); _activeModal = _settingsReturnModal; RefreshModal(); });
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

            var mapBtn = EgyptianUiTheme.CreateSecondaryButton(topBar.transform, "BtnMap", _font, "MAP",
                new Vector2(0.69f, 0.10f), new Vector2(0.78f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); ToggleTravelMapModal(); }, _catalog);
            _btnMapLabel = mapBtn.GetComponentInChildren<Text>();

            EgyptianUiTheme.CreatePrimaryButton(topBar.transform, "BtnMissions", _font, "MISSIONS",
                new Vector2(0.79f, 0.10f), new Vector2(0.90f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); OpenMissionBoard(); }, _catalog);

            EgyptianUiTheme.CreateSecondaryButton(topBar.transform, "BtnPause", _font, "MENU",
                new Vector2(0.91f, 0.10f), new Vector2(0.99f, 0.90f), Vector2.zero, Vector2.zero, 16,
                () => { _game?.PlayUiClick(); HandleEscapeOrPause(); }, _catalog);

            // Collapsible Mission Tracker (Top-Left: width 410px, never touches centered Compass)
            var trackerGo = EgyptianUiTheme.CreateFramedPanel(_hudGameplayRoot.transform, "MissionTrackerCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -260f), new Vector2(428f, -74f),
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

            _trackerRouteText = EgyptianUiTheme.CreateText(_trackerBodyGo.transform, "TrackerRoute", _font, "THEBES -> ABYDOS", 15,
                EgyptianUiTheme.GoldAccent, TextAnchor.UpperLeft,
                new Vector2(0f, 0.78f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, FontStyle.Bold);

            _trackerStepText = EgyptianUiTheme.CreateText(_trackerBodyGo.transform, "TrackerStep", _font, "Loading...", 16,
                EgyptianUiTheme.ParchmentText, TextAnchor.UpperLeft,
                new Vector2(0f, 0.28f), new Vector2(1f, 0.78f), Vector2.zero, Vector2.zero);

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
                new Vector2(-520f, -380f), new Vector2(520f, 380f),
                EgyptianUiTheme.WarmBrownPanel, EgyptianUiTheme.GoldAccent,
                _catalog != null ? _catalog.uiPanelBrown : null, true);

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
            drt.anchorMin = new Vector2(0.42f, 0f);
            drt.anchorMax = new Vector2(1f, 0.84f);
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            dragGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            dragGo.AddComponent<TouchCameraDragZone>().InputTarget = _input;

            // ON-FOOT CONTROLS (Lower-Left Joystick + Sprint, Lower-Right Contextual Action + Quick Board)
            _touchFootRoot = new GameObject("TouchFootRoot");
            _touchFootRoot.transform.SetParent(_touchRoot.transform, false);
            var frt = _touchFootRoot.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;

            var joyBg = EgyptianUiTheme.CreateFramedPanel(_touchFootRoot.transform, "JoystickBase",
                Vector2.zero, Vector2.zero, new Vector2(36f, 34f), new Vector2(226f, 224f),
                new Color(0.14f, 0.10f, 0.07f, 0.65f), EgyptianUiTheme.CopperAccent, null, true);
            var knob = EgyptianUiTheme.CreateFramedPanel(joyBg.transform, "JoystickKnob",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-36f, -36f), new Vector2(36f, 36f),
                EgyptianUiTheme.GoldAccent, EgyptianUiTheme.InkDark, null, false);
            var jc = joyBg.AddComponent<TouchJoystickZone>();
            jc.InputTarget = _input;
            jc.Knob = knob.GetComponent<RectTransform>();

            CreateHoldButton(_touchFootRoot.transform, "BtnTouchRun", "RUN", Vector2.zero, Vector2.zero,
                new Vector2(242f, 38f), new Vector2(342f, 134f),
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
            _touchQuickBoardText = boardBtn.GetComponentInChildren<Text>();
            _touchQuickBoardGo.SetActive(false);

            // VEHICLE CONTROLS (Steering Pedals Left, GO / REV / BRAKE / EXIT Right)
            _touchVehicleRoot = new GameObject("TouchVehicleRoot");
            _touchVehicleRoot.transform.SetParent(_touchRoot.transform, false);
            var vrt = _touchVehicleRoot.AddComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;

            CreateHoldButton(_touchVehicleRoot.transform, "BtnSteerLeft", "< LEFT", Vector2.zero, Vector2.zero,
                new Vector2(32f, 40f), new Vector2(166f, 146f),
                EgyptianUiTheme.SecondaryButtonFill, EgyptianUiTheme.ParchmentText, held => _input.SetTouchSteer(held ? -1f : 0f));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnSteerRight", "RIGHT >", Vector2.zero, Vector2.zero,
                new Vector2(180f, 40f), new Vector2(314f, 146f),
                EgyptianUiTheme.SecondaryButtonFill, EgyptianUiTheme.ParchmentText, held => _input.SetTouchSteer(held ? 1f : 0f));

            CreateHoldButton(_touchVehicleRoot.transform, "BtnBrake", "BRAKE", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-468f, 40f), new Vector2(-342f, 134f),
                new Color(0.44f, 0.28f, 0.14f, 0.92f), EgyptianUiTheme.ParchmentText, held => _input.SetTouchBrake(held));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnReverse", "REV", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-328f, 40f), new Vector2(-198f, 134f),
                EgyptianUiTheme.WarningTerracotta, EgyptianUiTheme.ParchmentText, held => _input.SetTouchAccel(held ? -1f : 0f));
            CreateHoldButton(_touchVehicleRoot.transform, "BtnAccel", "GO / SAIL", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-184f, 40f), new Vector2(-32f, 152f),
                EgyptianUiTheme.SuccessGreen, EgyptianUiTheme.ParchmentText, held => _input.SetTouchAccel(held ? 1f : 0f));

            EgyptianUiTheme.CreateButton(_touchVehicleRoot.transform, "BtnExitVehicle", _font, "EXIT VEHICLE",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-214f, 168f), new Vector2(-32f, 256f),
                EgyptianUiTheme.NileBlue, EgyptianUiTheme.GoldAccent, EgyptianUiTheme.ParchmentText, 18,
                () => _input.TriggerTouchVehicle(), _catalog != null ? _catalog.uiButtonBlue : null);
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
