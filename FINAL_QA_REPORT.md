# Final QA & Gameplay Validation Report — Roads of the Pharaohs (CSC-317)

**Repository:** `https://github.com/Hossam77i/roads-of-the-pharaohs.git` (`main`)  
**Package / Version:** `com.csc317.roadsofthepharaohs` · `1.0.0` (`AndroidBundleVersionCode: 1`)  
**Grand Strategy Isolation:** Confirmed untouched outside this repository; baseline merchant artifacts preserved under `builds_baseline_v1_0_0/` (gitignored).

---

## 1. Test Environments

| Environment | Details | Purpose |
| --- | --- | --- |
| **Physical Android Device** | **HONOR `DNY-NX9` (`HNDNYX`)**, Android `16`, ARM64, `2736x1264` landscape (`560 dpi`, `138 px` left display cutout) | Live interactive touch QA, safe-area layout, performance, memory, save/resume |
| **Automated Test Runner** | `.NET 6.0` + NUnit `3.13.3` (`dotnet test Tests/RoadsTests.csproj --nologo`) | End-to-end pure-C# mission progression, economy, capacity, navigation & save/restore regression |
| **Android 14 Emulator** | AVD `civ_verify_34` (`1920x1080` + `2400x1080` ultrawide) | Earlier UX baseline vs redesigned UI comparison (`before_*.png` / `after_*.png`) |
| **Host Build Environment** | Linux `x86_64` + Unity `2022.3.40f1 LTS` | Windows x64 & Android ARM64 builds + Editor compile verification (`Windows` host execution pending) |

---

## 2. Physical Android Device Interactive QA Results (`HONOR DNY-NX9`)

All physical-device checks below were executed on the connected handset via `adb` touch/swipe/screencap automation paired with Tesseract OCR verification and `dumpsys` telemetry.

| # | Test Area | Result | Observed Evidence & Screenshot |
| --- | --- | --- | --- |
| 1 | Fresh Launch & Main Menu | **PASS** | `pm clear` -> clean boot (`Frame 5 rendered`); rendered `ROADS OF THE PHARAOHS`, `New Journey`, `Travel Overview`, `Settings`, `Controls Guide`; `Continue Journey` correctly hidden with no save (`docs/screenshots/qa_device_main_menu.png`) |
| 2 | `New Journey` HUD & Cutout Safe Area | **PASS** | Tapping `New Journey` loaded gameplay at `THEBES`, `260 Deben`, `SATCHEL: 0/16 (0%)`, active Mission Tracker (`Grain for Abydos`), Compass (`SW W`), and landmark badge (`THEBES MARKET - 13m`) cleanly clear of the `138 px` left notch (`docs/screenshots/qa_device_hud.png`) |
| 3 | Touch Camera Orbit | **PASS** | Swiping right half rotated the camera smoothly, bringing `MISSIONS · 7m` and `GARRISON · 30m` into view without triggering action buttons (`docs/screenshots/qa_device_camera.png`) |
| 4 | Virtual Joystick & Contextual Prompts | **PASS** | Dragging lower-left joystick moved player to Mission Board (`MISSIONS - 3m`), automatically switching bottom-right `USE` -> `MISSIONS` (`docs/screenshots/qa_device_movement.png`); walking to Market switched `USE` -> `TRADE` (`docs/screenshots/qa_device_at_market.png`) |
| 5 | Contextual Mission Board Open | **PASS** | Tapping contextual `MISSIONS` button opened `Thebes Mission Board (0/6)` with all 6 contracts (`docs/screenshots/qa_device_mission_board.png`) |
| 6 | Market Purchase & Mission Tracker Update | **PASS** | Opened `Thebes Royal Market` via `TRADE`, tapped `+3 (36d)` Emmer Grain: Treasury updated `260 -> 224 Deben`, Satchel updated `0/16 -> 3/16`, and Tracker automatically advanced to `Deliver 3 Emmer Grain to Abydos Warehouse.` (`docs/screenshots/qa_device_market.png`, `qa_device_after_buy.png`, `qa_device_tracker_deliver.png`) |
| 7 | Cargo Transfers (`Satchel -> Cart -> Boat`) | **PASS** | In `CARGO`, verified `[GRN] Emmer Grain: 3 (3u)` moved from `1. PLAYER SATCHEL` to `2. OX-CART CARGO`, then from `2. OX-CART CARGO` to `3. NILE BOAT HOLD` cleanly (`docs/screenshots/qa_device_cargo_before_xfer.png`, `qa_device_cargo_after_xfer.png`, `qa_device_cargo_boat_xfer.png`) |
| 8 | Ox-Cart Mount, Drive & Dismount | **PASS** | Approached Ox-Cart (`MOUNT CART` appeared), mounted (`OX-CART: 3/24 (12%)`, first-use hint shown, driving pedals `< LEFT / RIGHT > / BRAKE / REV / GO / SAIL / EXIT VEHICLE`), drove east (`HARBOR 47m -> 30m`), dismounted cleanly back to foot HUD (`docs/screenshots/qa_device_walk_cart.png`, `qa_device_cart_mounted.png`, `qa_device_cart_driving.png`, `qa_device_cart_dismount.png`) |
| 9 | Settings, Save Confirmation & `Continue Journey` | **PASS** | Opened `MENU` -> `Settings` (verified volume, sensitivity, UI scale, quality `Balanced (60fps)`, toggles), selected `Save & Return to Main Menu...` -> `Save & Main Menu`; confirmed `Continue Journey` appeared on Main Menu and resumed exact `224 Deben`, cargo state, and `ABYDOS WAREHOUSE - 128m` objective (`docs/screenshots/qa_device_settings.png`, `qa_device_confirm_main.png`, `qa_device_continue_menu.png`, `qa_device_resumed.png`) |
| 10 | Nile Boat Sailing & Manual End-to-End Harbor Delivery | **NOT REACHED ON DEVICE** | Automated walk stopped near Thebes Pier beside the Ox-Cart without boarding the Nile Boat or sailing north to Abydos Warehouse on the physical handset (verified instead in automated tests below) |

---

## 3. Automated Gameplay Regression & Edge-Case Suite

Command: `dotnet test Tests/RoadsTests.csproj --nologo`  
Result: **10 passed, 0 failed, 0 skipped** (`22 ms`)

| Test Method | Coverage Verified | Result |
|---|---|---|
| `AllSixMissions_CompleteThroughRealStateAndPayExactOnceRewards` | All 6 contract types (`Grain`, `Livestock`, `TimberCopperTrade`, `Soldiers`, `UrgentDelivery`, `MarketProcurement`), destination delivery/sale, exact-once reward guard | **PASS** |
| `UrgentMission_ExpiresOnTimeoutAndCanBeRetriedCleanly` | 180s timer expiration transitions to `Failed` and retry resets countdown cleanly | **PASS** |
| `CargoHold_EnforcesCapacityAndPreventsOverfillOrNegativeRemoval` | Satchel (`16`), Cart (`24`), Boat (`36`) unit weight capacity enforcement & zero/over-removal rejection | **PASS** |
| `HarborZoneMath_CoversAllFourCitiesAndRejectsOutsideWater` | Edfu, Thebes, Abydos, and Memphis harbor zones & approach rings | **PASS** |
| `ObjectiveStep_TransitionsFromAcquireToDeliverAndNeverShowsCompletedAsActive` | Multi-step progression, primary+secondary (`Copper`) tracking, completed mission never shown active | **PASS** |
| `NavigationMath_ComputesCardinalBearingsAndSignedCompassAnglesAccurately` | Cardinal bearings, wrap-around compass delta angles, distance, normalized clamp | **PASS** |
| `SessionSnapshot_SaveAndRestorePreservesCargoMissionsAndExactOnceRewards` | Export/Restore money, cargo holds, delivered totals, completed destinations, double-pay lock | **PASS** |
| `TryTransferItem_EnforcesCapacityAndTracksDeliveredCountsAndStateVersion` | Single-item hold transfers & `StateVersion` dirty increments | **PASS** |
| `EdgeCases_InsufficientFundsFullCapacityAndInvalidTransfers` | Insufficient Deben error without deduction, negative/zero qty rejection, full capacity stop, partial `TransferAll` cap | **PASS** |
| `EdgeCases_HarborReentryWrongCityAndCompletedObjectiveReplay` | Harbor exit/re-entry, wrong-city 0 delivery, duplicate arrival guard, replay reward lock after reload | **PASS** |

---

## 4. Windows Runtime Status

- **Build Artifact:** `builds/Windows/RoadsOfThePharaohs.exe` (`PE32+ executable for MS Windows 6.00 (GUI), x86-64`, `0` compile/build errors in the verified UX release build).
- **Runtime Execution:** **PENDING** — Current workstation OS is Linux `x86_64` with neither native Windows nor Wine installed; interactive Windows execution (`WASD`, mouse orbit, `E`/`F`/`I`/`M`/`Esc`, Windows resolution scaling) remains unexecuted and must be tested on a Windows PC.

---

## 5. Performance, Memory & Stability (Physical Device)

- **Crash / Exception Check (`adb -d logcat -d Unity:E AndroidRuntime:E *:S`):** **`0` error lines** across fresh install launch, gameplay, menus, vehicle mount/drive/dismount, settings, and Save & Resume.
- **Memory (`dumpsys meminfo com.csc317.roadsofthepharaohs`):** `TOTAL PSS: 249,888 KB (~244.0 MB)`, `TOTAL RSS: 400,036 KB (~390.7 MB)`.
- **Graphics & Frame Pacing (`dumpsys gfxinfo` / `SurfaceFlinger --latency`):** `95,484 KB` gralloc buffers (`2736x1264` landscape BLAST buffers), `SurfaceView` refresh period `16,666,666 ns` (**60.0 Hz**). Noticeable frame spikes did not occur across HUD updates or modal transitions (HUD updates are dirty-checked via `Session.StateVersion`).

---

## 6. Privacy & Repository Audit

Cleaned and verified across all tracked files:
- Removed physical device serial number and local user home/SDK paths from `README.md`, `UX_AUDIT.md`, `UX_IMPLEMENTATION_REPORT.md`, and `ProjectSettings/ProjectSettings.asset`.
- Updated `Assets/Scripts/Editor/RoadsBuildPipeline.cs` to read `ANDROID_SDK_ROOT`, `ANDROID_NDK_ROOT`, and `UNITY_JDK_PATH` from environment variables rather than hardcoded machine paths (confirmed clean Unity compilation via `RoadsBuildPipeline.CreateOrUpdateScene`: `Scene saved=True`).
- Verified via `git grep` and `git ls-files` that zero serial numbers, usernames, local paths, credentials, `.apk`, `.exe`, `builds/`, or `Library/` binaries remain tracked in the repository.

---

## 7. Known Limitations & Remaining Manual Tests

1. **Windows PC Runtime Verification (Pending):** Launch `builds/Windows/RoadsOfThePharaohs.exe` on a native Windows machine to verify keyboard/mouse look sensitivity, UI scaling (`1280x720`, `1920x1080`, `2560x1440`), and windowed/fullscreen transitions.
2. **Physical Handset Nile Boat Voyage & Delivery (Pending Manual Play):** Board the Nile Boat from a city pier on `HONOR DNY-NX9`, sail across the river buoys to another city harbor (e.g., Thebes -> Abydos), verify the glowing green arrival trigger toast and disembark flow, and complete warehouse/market delivery rewards interactively on-device.
3. **3D Visual Verification Notice:** Visible 3D grain sacks, timber, copper crates, livestock pens, and soldier passengers are verified via code path and earlier emulator checks (`SyncAllCargoVisuals`), whereas automated physical-device checks validated HUD/modal OCR and frame metrics.
