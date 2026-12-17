# UX Audit — Roads of the Pharaohs (CSC-317 Baseline v1.0.0)

**Project Root:** `roads-of-the-pharaohs-csc317/` (isolated CSC-317 directory)  
**Isolated Remote:** `https://github.com/Hossam77i/roads-of-the-pharaohs.git` (`main`, baseline commit `b5c2777113fc374fd4061411d0b59dcbab0c3360`)  
**Grand Strategy Status:** Untouched and strictly isolated outside this repository (`WorldScene.unity`, `v1.4.1 b1443`).  
**Baseline Captures:** `docs/screenshots/before_hud.png` and `docs/screenshots/before_missions.png` (captured live on Android 14 emulator `civ_verify_34` at `1920x1080`).

---

## Summary of Critical & High Findings

| Area | Priority | Basis | Summary |
| --- | --- | --- | --- |
| Visual Design System | P0 | Runtime + Code | Unused Kenney papyrus/brown UI sprites; flat solid boxes; toast overlaps Mission Tracker (`before_hud.png`) |
| Gameplay HUD & Mission Tracker | P0 | Runtime + Code | Single-line pipe-cramped top stats; non-collapsible tracker; no progress bar; completed mission stays displayed |
| Navigation & Destination Guidance | P0 | Code Inspection | No compass bar, no projected screen markers, no distance to next intermediate step, `GetObjectiveTargetPos` skips Copper/partial progress |
| Contextual Interaction System | P0 | Runtime + Code | Keyboard `[E]` / `[E / F]` / `Close [Esc]` strings shown on Android; `USE`/`BOARD` stay static when out of range |
| Inventory & Cargo Experience | P0 | Code Inspection | No 4-section Satchel/Cart/Boat/Delivered screen; no capacity bars; Market button label `"Buy 1 Grain / Buy 3 Grain"` always buys 3 |
| Mobile & PC Controls | P0 | Code Inspection | No `Screen.safeArea` insets; missing Android `RUN` and `BRAKE` buttons; `BOARD` shown even far from vehicles |
| Main Menu, Pause & Settings | P1 | Code Inspection | Boots straight into gameplay with no Main Menu, no save/continue journey, no Restart confirmation, mute-only audio (no sliders/camera/quality) |
| Notification & Feedback | P1 | Runtime + Code | Single green-tinted toast overlaps top-left tracker (`before_hud.png`); no error vs success styling; no first-use vehicle hints |
| HUD Performance | P1 | Code Inspection | `RefreshHud()` rebuilds `string` interpolations every frame in `Update()` without dirty checking |
| Travel Overview Map | P2 | Code Inspection | No schematic 4-city map showing current city, road/Nile routes, active mission route, and completed destinations |

---

## Detailed Area-by-Area Audit

### 1. Main Menu & Pause Menu
- **Current Implementation:** `RoadsOfThePharaohsGame.Start()` (`Assets/Scripts/RoadsOfThePharaohsGame.cs:26-80`) spawns the world directly into gameplay without a Main Menu. Pressing `Esc` or `MENU` opens `ModalKind.PauseMenu` (`Assets/Scripts/GameHudController.cs:337-349`).
- **Existing Problems:**
  - No `Main Menu` (`New Journey`, `Continue Journey`, `Settings`, `Controls`, `Quit`).
  - No persisted journey save/load (`Continue Journey` unavailable).
  - `Reset World & Missions` executes `RestartWorld()` immediately (`GameHudController.cs:347`) with no confirmation dialog.
- **Proposed Improvement:** Add a full Main Menu backdrop mode (with slow 3D camera showcase orbit), conditional `Continue Journey` backed by `JourneyPersistence`, confirmation dialogs before Reset/Main Menu, and dedicated Settings & Controls sub-panels.
- **Relevant Files:** `Assets/Scripts/GameHudController.cs:16-26, 337-349`, `Assets/Scripts/RoadsOfThePharaohsGame.cs:26-80, 362-388`
- **Priority:** `P1` | **Verification Basis:** Runtime Verified (`MENU` launch flow inspected on emulator) + Code Inspection.

### 2. Gameplay HUD & Visual Design System
- **Current Implementation:** `GameHudController.BuildUi()` (`Assets/Scripts/GameHudController.cs:353-425`) reads `VisualAssetCatalog.Instance` (`line 355`) and builds flat colored `Image` panels (`CreatePanel(..., null)`). Top stats fill a single `_topStatsText` line (`lines 165-169`).
- **Existing Problems:**
  - 23 bundled Kenney Adventure UI sprites (`VisualAssetCatalog.cs:160-183`) are completely unused.
  - `_topStatsText` (`City: Thebes | Treasury: 260d | Satchel: Empty (0/16) | Cart 0/24 | Boat 0/36 | Missions: 0/6`, observed via OCR in `before_hud.png`) packs 5 unrelated counters into one tiny bar.
  - `_toastBox` (`anchors (0.5, 1)`, `y: -84..-138`, width `620`) overlaps the top-right edge of `ObjectiveBox` (`x: 20..640`, `y: -82..-214`) — confirmed in `before_hud.png` OCR where welcome toast text collides with mission title area.
  - No `Screen.safeArea` wrapper for curved displays or notched phones.
- **Proposed Improvement:** Introduce `EgyptianUiTheme.cs` binding papyrus, warm-brown, gold, copper, and progress-bar sprites, safe-area layout root, separated City / Treasury / Active Vehicle Capacity pills, and non-overlapping compact notifications.
- **Relevant Files:** `Assets/Scripts/GameHudController.cs:353-425`, `Assets/Scripts/VisualAssetCatalog.cs:160-183`
- **Priority:** `P0` | **Verification Basis:** Runtime Verified (`before_hud.png` OCR + layout inspection).

### 3. Mission Selection & Mission Tracker
- **Current Implementation:** `MissionBoard` modal (`GameHudController.cs:247-270`) and `ObjectiveBox` (`lines 171-200`).
- **Existing Problems:**
  - `ObjectiveBox` cannot be collapsed/expanded.
  - No visual progress bar (`barGreenMid` / `barBackMid`) showing progress toward target units.
  - Completed missions continue displaying `[COMPLETED]` inside the active tracker box instead of clearing or prompting for the next contract (`GameHudController.cs:175-194`).
  - Tracker does not adapt step-by-step between acquisition (`Buy 3 Emmer Grain at Market`), loading (`Load onto Cart/Boat`), and delivery (`Deliver to Abydos Warehouse`).
- **Proposed Improvement:** Add `PharaohRoadSession.GetActiveObjectiveStep(CityId)` in `GameDataModels.cs` returning structured step text, route label (`THEBES -> ABYDOS`), progress ratio, timer, and station target; build a collapsible papyrus Mission Tracker card with live fill bar.
- **Relevant Files:** `Assets/Scripts/GameHudController.cs:171-200, 247-270`, `Assets/Scripts/GameDataModels.cs:436-451, 791-809`
- **Priority:** `P0` | **Verification Basis:** Runtime Verified (`before_missions.png` + `before_hud.png`) + Code Inspection.

### 4. Inventory, Cargo & Merchant Interaction
- **Current Implementation:** Inline modal text summaries (`GameHudController.cs:272-335`) inside `CityMarket`, `WarehouseDelivery`, `LivestockPen`, `MilitaryPost`, and `HarborTransfer`.
- **Existing Problems:**
  - No unified **Inventory & Cargo** screen separating **Satchel**, **Ox-Cart**, **Nile Boat**, and **Delivered Goods**, and no capacity bars with percentage/remaining capacity.
  - `CityMarket` button at `GameHudController.cs:284` says `"Buy 1 Grain ({bG}d) / Buy 3 Grain ({bG * 3}d)"` while its callback unconditionally calls `_game.UiBuy(_modalCity, CargoType.Grain, 3)`.
  - Players can only bulk-transfer (`TransferAll`) between holds, not transfer specific cargo types cleanly (`TryTransferItem`).
  - No visual/auditory feedback distinguishing between buying, loading, capacity-full warning, and earning profits.
- **Proposed Improvement:** Fix Market `+1` / `+3` Buy and `+1` / `Sell All` buttons, add `TryTransferItem` and per-cargo delivered counters in `PharaohRoadSession`, and build a 4-section **Cargo & Inventory** modal (`ModalKind.Inventory`) with capacity bars and real 3D cargo resyncing.
- **Relevant Files:** `Assets/Scripts/GameHudController.cs:272-335`, `Assets/Scripts/GameDataModels.cs:148-230, 622-644`
- **Priority:** `P0` | **Verification Basis:** Code Inspection.

### 5. Navigation, Destination Markers & Arrival Feedback
- **Current Implementation:** Single rotating 3D cube beacon (`UpdateObjectiveBeacon()`, `RoadsOfThePharaohsGame.cs:480-489`) and raw text `| Dist: Nm` (`lines 467-478`).
- **Existing Problems:**
  - No directional compass bar indicating `N / E / S / W` or bearing toward the destination.
  - No screen-projected marker labels showing destination name + distance (`8m`, `152m`) or nearby station icons (Market / Dock / Warehouse / Mission Board).
  - `GetObjectiveTargetPos()` (`RoadsOfThePharaohsGame.cs:431-465`) ignores already-delivered counts (`st.DeliveredPrimary`) and ignores `SecondaryCargo` (Copper) on `TimberCopperTrade`, potentially pointing to the wrong station/city mid-mission.
  - No subtle road milestone cairns or river channel guidance markers between cities.
- **Proposed Improvement:** Add pure `NavigationMath`, add `NavigationGuideUi` (compact compass strip + pooled objective & station screen markers), fix `GetObjectiveTargetPos()` via `GetActiveObjectiveStep`, and add subtle cube milestone cairns & channel buoys along the Nile corridor.
- **Relevant Files:** `Assets/Scripts/RoadsOfThePharaohsGame.cs:431-489`, `Assets/Scripts/NileWorldBuilder.cs:287-316, 857-867`
- **Priority:** `P0` | **Verification Basis:** Runtime Verified (`Dist: 8m` observed in `before_hud.png`) + Code Inspection.

### 6. Contextual Interaction, Loading/Unloading & PC/Android Controls
- **Current Implementation:** `PlayerCharacterController.RefreshNearestInteractable` (`Assets/Scripts/PlayerCharacterController.cs:191-211`) and static touch buttons (`GameHudController.cs:427-478`).
- **Existing Problems:**
  - Prompts hardcode PC key hints (`[E]`, `[E / F]`, `Close [Esc]`) even when `TouchControlsEnabled` is active on Android (`before_missions.png` shows `Close [Esc]`).
  - Android bottom-right `USE` and `BOARD` buttons stay permanently visible and statically labeled even when no station or vehicle is nearby.
  - Android lacks a dedicated `RUN` sprint button and lacks a vehicle `BRAKE` pedal alongside `GO / SAIL` and `REV`.
  - No first-use vehicle control hint when boarding the Ox-Cart or Nile Boat for the first time.
- **Proposed Improvement:** Clean unified action verbs (`Talk / Trade`, `Mount Ox-Cart`, `Board Nile Boat`, `Open Warehouse`, `View Missions`), PC key pill hidden on touch UI, dynamic contextual label + enable/dim state on Android action button, contextual visibility of `MOUNT`/`BOARD`, addition of Android `RUN` & `BRAKE` touch buttons, and `ClearTouchHolds()` on mode/modal transitions.
- **Relevant Files:** `Assets/Scripts/PlayerInputHandler.cs:35-93`, `Assets/Scripts/GameHudController.cs:427-478`, `Assets/Scripts/RoadsOfThePharaohsGame.cs:417-429`, `Assets/Scripts/OxCartVehicle.cs:66`, `Assets/Scripts/NileBoatVehicle.cs:67`
- **Priority:** `P0` | **Verification Basis:** Runtime Verified (`Close [Esc]` on Android in `before_missions.png`) + Code Inspection.

### 7. Player Movement, Camera, Cart & Boat Controls
- **Current Implementation:** `PlayerCharacterController.cs`, `OxCartVehicle.cs`, `NileBoatVehicle.cs`, and `ThirdPersonOrbitCamera.cs`.
- **Existing Problems:**
  - Camera sensitivity and Y-axis inversion cannot be configured.
  - Main menu showcase mode does not exist because the camera always targets the player on foot immediately.
  - `CameraDragZone` (`GameHudController.cs:437-445`) is functional as first sibling behind buttons, but shares vertical bounds up to `0.88f` near top-right controls and needs explicit sensitivity/invert binding.
- **Proposed Improvement:** Expose `Sensitivity`, `InvertY`, and `ShowcaseOrbitMode` in `ThirdPersonOrbitCamera.cs`; restrict drag zone cleanly away from top header (`y: 0..0.82`); keep existing proven vehicle seating, `CheckCapsule` dismount, and forgiving harbor zone physics untouched.
- **Relevant Files:** `Assets/Scripts/ThirdPersonOrbitCamera.cs:12-108`, `Assets/Scripts/PlayerCharacterController.cs:72-254`
- **Priority:** `P1` | **Verification Basis:** Code Inspection.

### 8. Audio Feedback, Settings & Accessibility
- **Current Implementation:** `PharaohAudioManager.cs` plays 14 CC0 clips with binary `ToggleMute()`.
- **Existing Problems:**
  - No separate Master / Music / SFX volume sliders, no persisted audio settings (`PlayerPrefs`), and no distinct softer warning cue or vehicle mount cue.
  - No UI Scale, Large Text toggle, Graphics Quality selector, or Android vibration toggle.
- **Proposed Improvement:** Add `GameSettingsData` (`PlayerPrefs`-persisted), `PharaohAudioManager.ApplySettings`, semantic `ToastKind` banners, and Android vibration option using existing CC0 clips only.
- **Relevant Files:** `Assets/Scripts/PharaohAudioManager.cs:36-191`, `Assets/Scripts/GameHudController.cs:345-346`
- **Priority:** `P1` | **Verification Basis:** Code Inspection.

### 9. HUD Update Performance & Travel Overview
- **Current Implementation:** `GameHudController.RefreshHud()` (`GameHudController.cs:148-207`) unconditionally writes interpolated strings to `_topStatsText`, `_missionTitleText`, and `_missionHintText` every frame.
- **Existing Problems:**
  - Per-frame string allocations create steady GC pressure on mobile Android devices.
  - Players have no strategic overview showing all 4 cities (`Edfu <-> Thebes <-> Abydos <-> Memphis`), connecting road/river routes, active mission corridor, and completed destinations.
- **Proposed Improvement:** Gate HUD text/bar updates behind `PharaohRoadSession.StateVersion` + cached `currentCity`/`mode`/`distMeters` comparisons; add a schematic `ModalKind.TravelMap` (informational only, no teleportation).
- **Relevant Files:** `Assets/Scripts/GameHudController.cs:148-207`, `Assets/Scripts/GameDataModels.cs:416-485`
- **Priority:** `P1` (HUD Caching) / `P2` (Travel Overview) | **Verification Basis:** Code Inspection.
