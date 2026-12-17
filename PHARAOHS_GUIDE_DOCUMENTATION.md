# Pharaoh's Guide — Interactive Tutorial & Guidance Documentation

**Project:** *Roads of the Pharaohs* (CSC-317 Standalone 3D Project)  
**Subsystems:** `PharaohGuideModel.cs`, `WorldGuidanceIndicator.cs`, `UiSpotlightController.cs`, `PlayerInputHandler.cs`, `GameHudController.cs`, `RoadsOfThePharaohsGame.cs`

---

## 1. Architecture Overview

**Pharaoh's Guide** separates tutorial/guidance rules from Unity presentation so every progression invariant can be tested deterministically in pure C# while driving real UI spotlights and 3D world beacons:

1. **Pure-C# Guide Engine (`Assets/Scripts/PharaohGuideModel.cs`):**
   - `PharaohGuideEngine`: Evaluates authoritative session state (`PharaohRoadSession`), live world validation flags (`GuideValidationSnapshot`), and live platform control labels (`InputBindingLabels`).
   - Advances steps **only** after real underlying gameplay actions succeed (e.g., actual `GetTotalOwnedCount(CargoType.Grain) >= 3`, actual `CartHold`/`BoatHold` inventory changes, actual vehicle mounting, and actual contract delivery/payment).
   - Emits `OnGuideChanged` when state changes and persists `TutorialCompleted`, `TutorialStepIndex`, and `TutorialPaused` inside `SessionSnapshot`.
2. **World Guidance Indicator (`Assets/Scripts/WorldGuidanceIndicator.cs`):**
   - Displays a single dominant active target in the 3D scene built exclusively with `PrimitiveType.Cube` primitives and Android-safe bundled shader fallbacks (`Custom/MobileCivilizationLit` → URP/Sprites → `VisualAssetCatalog` materials) so IL2CPP stripping never causes runtime exceptions.
   - Components: bobbing/rotating downward golden arrow, pulsing ground ring (transitions gold → emerald inside arrival radius), shrinking distant beam (`< 10m`), and 5 pooled route breadcrumb chevrons (`> 11m`).
3. **UI Spotlight System (`Assets/Scripts/UiSpotlightController.cs`):**
   - Surrounds any active persistent HUD or dynamic modal `RectTransform` with a pulsing gold highlight border (plus 4 non-blocking dark scrim strips when inside modals; scrims stay hidden during live 3D movement so world visibility and camera drag remain unobstructed).
   - Projects `RectTransform.GetWorldCorners` into `SafeAreaRoot` space automatically, adapting cleanly to both standard 16:9 and ultrawide mobile notch cutouts (`CanvasScaler` + `Screen.safeArea`).
4. **Royal Advisor Panel & Dynamic Input Bindings (`GameHudController.cs`, `PlayerInputHandler.cs`):**
   - `PlayerInputHandler.BuildBindingLabels(bool touchMode)` resolves live key bindings (`WASD`, `E`, `F`, `I`, `M`, `Space`, `Shift`) on PC or touch control labels (`Left Joystick`, `USE button`, `DRIVE / BOARD button`, `CARGO button`) on Android—never hardcoding keyboard instructions on mobile devices.
   - Displays the collapsible Papyrus/Gold Royal Advisor card at the top-right during exploration (`Step X/12`, instruction, active `CONTROL:` summary, and `Skip`), and docks horizontally above gameplay modals when Market, Cargo, Mission Board, or Station dialogs open.

---

## 2. Step-by-Step Interactive Tutorial Flow (Stages A–G, 12 Steps)

```mermaid
flowchart TD
    S1["Step 1 (Stage A): Move & Rotate Camera<br/>(Validated by real distance/yaw delta)"] --> S2["Step 2 (Stage B): Approach Thebes Market<br/>(Follow world beam & ground ring)"]
    S2 --> S3["Step 3 (Stage B): Open Merchant Market<br/>(Validated by Market modal open)"]
    S3 --> S4["Step 4 (Stage C): Buy 3 Emmer Grain<br/>(Spotlight MarketBuyPrimary; validated by Grain >= 3)"]
    S4 --> S5["Step 5 (Stage D): Open Cargo & Inventory<br/>(Spotlight HudCargoButton; validated by Inventory open)"]
    S5 --> S6["Step 6 (Stage D): Load Grain onto Ox-Cart<br/>(Spotlight InventoryTransferToCart; validated by Cart+Boat >= 3)"]
    S6 --> S7["Step 7 (Stage E): Mount the Ox-Cart<br/>(Validated by TransportMode == DrivingCart)"]
    S7 --> S8["Step 8 (Stage E): Drive to Thebes Harbor<br/>(Validated by arrival at Thebes Harbor pier)"]
    S8 --> S9["Step 9 (Stage F): Transfer Grain to Nile Boat<br/>(Spotlight InventoryTransferToBoat; validated by Boat >= 3)"]
    S9 --> S10["Step 10 (Stage F): Board the Nile Boat<br/>(Validated by TransportMode == SailingBoat)"]
    S10 --> S11["Step 11 (Stage F): Sail North to Abydos Harbor<br/>(Validated by Abydos harbor basin arrival)"]
    S11 --> S12["Step 12 (Stage G): Deliver at Abydos Warehouse<br/>(Spotlight StationDeliverButton; completes tutorial on reward)"]
```

- **Natural Catch-Up:** If a player already purchased Grain, loaded the Boat, or sailed ahead early, `AdvanceValidatedTutorialSteps` evaluates forward sequentially from real state so the tutorial never deadlocks.
- **Pause Protection:** While `TutorialPaused == true`, live player actions never advance steps prematurely.

---

## 3. Guidance Modes & Open Sandbox Features

Players can switch guidance modes anytime in **Settings** or manage the active tutorial in **Pause Menu**:

| Mode | Advisor Panel | World Guidance Ring/Arrow | UI Spotlight | Intended Use |
|---|---|---|---|---|
| **Guided** *(Default)* | Full Royal Advisor + Step validation | Active for single objective target | Active (non-dimming on HUD, scrim-dimmed on modals) | First-time onboarding & step-by-step teaching |
| **Hint** | Non-blocking objective hint | Active for navigation target | Disabled | Independent players wanting navigation clarity without spotlights |
| **Off** | Hidden | Standard compass/minimal beacon only | Disabled | Experienced players wanting minimal HUD overlays |

### Controls, Capacity & Unrestricted Free-Play Additions
- **Multi-Touch Reliability & Readability:** Pointer-ID-isolated touch handlers (`TouchJoystickZone`, `TouchCameraDragZone`, `TouchHoldButton`), resolution-normalized drag sensitivity, mobile `FontSizeBoost` (`resizeTextForBestFit` across HUD/modals), and clamped viewport markers that stay outside bottom touch buttons.
- **Unrestricted Testing & Fixed Logistics:**
  - `TryBuyCommodityAutoHold` / `TryCollectSpecialAutoHold` spill across Satchel (`16u`) → Ox-Cart (`24u`) → Nile Boat (`36u`), plus `Drop` buttons on every inventory row.
  - Livestock & Military destination auto-matching in `DeliverRelevantCargoAtCity` plus origin-vs-destination station hints so players never hit false destination locks at origin yards.
  - Balanced `0.7×` sailing/cart travel pacing (`MaxForwardSpeed`: Boat `11.55`, Ox-Cart `9.8`), unrestricted boat boarding/shore disembarking, **Free Play (Unlimited Capacity)** toggle, **Grant +500 Deben**, **Skip All Guide Steps**, and one-tap **Travel Here** city fast-travel in **Travel Overview**.

---

## 4. Extending Pharaoh's Guide (CSC-317 Developer Note)

- **Adding a Tutorial Step:** Increment `PharaohGuideEngine.TutorialTotalSteps`, add the validation condition in `AdvanceValidatedTutorialSteps`, and add its UI/control resolution inside `BuildTutorialInstruction`.
- **Supporting New Missions:** Any new `MissionDefinition` added to `MissionBoardCatalog` automatically receives origin → harbor → river → destination world guidance and modal button spotlights from `BuildDynamicMissionInstruction`.

---

## 5. Verification Results

- **Unit Tests (`dotnet test Tests/RoadsTests.csproj --nologo`):** `Passed: 21, Failed: 0, Skipped: 0 (41 ms)` — covers all 6 contracts sequentially end-to-end (Mission 1 tutorial through Mission 6 completion), exact-once rewards, multi-commodity Market spotlight transitions (`GetNextNeededMarketCargo`), Livestock/Military origin vs. destination spotlights, failed-buy/full-hold rejection, pause/resume/skip/replay & modes, dynamic EN touch/PC bindings, save/restore tutorial state, auto-hold spill + discard, and unlimited capacity mode.
- **Windows x64 Build (`RoadsBuildPipeline.BuildAllPlatforms`):** `Result = Succeeded`, `7.5s`, `0` compile errors. *(Not executed on a Windows host in this Linux environment.)*
- **Android ARM64 IL2CPP Build (`com.csc317.roadsofthepharaohs`):** `Result = Succeeded`, `31.5s`, `0` compile errors (`384,909,582` reported build bytes / `35 MB` APK).
- **Physical Device Verification (`DNY-NX9`, Android 16, `2736x1264` landscape):**
  - Verified live launch (`[RoadsOfThePharaohsAudio] Loaded 14 curated CC0 audio clips.`, `[CardVisualCatalog] Loaded 20/20 card illustrations.`, `[RoadsOfThePharaohs] Frame 5 rendered | Treasury=260d | City=Thebes`) with **`PHYS_ERRORS=0`**.
  - Verified touch playtest (`MOVE` joystick + right-screen camera drag cleanly advanced Stage A → Stage B) and inspected final captures in `docs/screenshots/`:
    - `docs/screenshots/guide_controls_modal.png` (Controls & Navigation Guide — Android Touch & PC cards unclipped with `Back` button)
    - `docs/screenshots/guide_stage_a.png` (Stage A Orientation, visible `MOVE`/`RUN`/`USE` controls, boosted HUD text, World Guidance ring/beam)
    - `docs/screenshots/guide_cargo_spotlight.png` (Cargo & Inventory with 4 hold panels, all 5 Cargo icons, and docked Advisor Banner)
    - `docs/screenshots/guide_travel_map.png` (Travel Overview with city art cards and one-tap `Travel Here` fast-travel buttons)
    - `docs/screenshots/guide_settings_modes.png` (Pause Menu with Guide Pause/Skip/Replay, Free Play toggle, and Grant Deben controls)
