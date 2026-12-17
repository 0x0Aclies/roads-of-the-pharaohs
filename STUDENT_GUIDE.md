# Student Guide — Understanding Roads of the Pharaohs (CSC-317)

This guide explains the codebase in plain, presentation-ready language so every team member can trace gameplay, physics, and 3D graphics logic during the professor Q&A.

---

## 1. Key Scripts to Know (Overview)

| Script | Responsibility | Important Concepts for CSC-317 |
|---|---|---|
| `Assets/Scripts/GameDataModels.cs` | Pure C# data & rules (cities, cargo, capacities, 6 missions, exact-once rewards, harbor zone math) | Clean separation between game logic and Unity rendering; easily unit-tested in .NET |
| `Assets/Scripts/NileWorldBuilder.cs` | Procedurally generates terrain mesh, water quad, King's Road, 4 cities, vehicles, and lighting | Mesh vertices/triangles/UVs/normals, directional lighting, fog, URP materials |
| `Assets/Scripts/ThirdPersonOrbitCamera.cs` | Third-person follow & orbit camera | Euler angles, quaternion orbit offset, exponential smoothing, `SphereCast` wall collision |
| `Assets/Scripts/PlayerCharacterController.cs` | Player movement, animations, vehicle seating, safe exit | `CharacterController`, camera-relative vectors, animator bools (`IsMoving`, `IsSeated`), `Physics.CheckCapsule` |
| `Assets/Scripts/OxCartVehicle.cs` | Land cart acceleration/steering, terrain pitch, visible cargo | Terrain slope `Atan2`, parented 3D cargo props/animals/soldiers matching `CargoHold` |
| `Assets/Scripts/NileBoatVehicle.cs` | Nile boat sailing physics, wave bob/roll/pitch, 4-city docking | Rudder angular velocity damping, trigonometric wave motion, visible deck cargo/troops |
| `Assets/Scripts/CityHarborZone.cs` | Forgiving harbor trigger volume & glowing buoys | `BoxCollider.isTrigger`, `OnTriggerEnter`/bounds overlap, dynamic material color state |
| `Assets/Scripts/PlayerInputHandler.cs` | Unified PC keyboard/mouse & Android touch input | Platform-independent `MoveAxis`, `LookDelta`, `InteractPressed` |
| `Assets/Scripts/GameHudController.cs` | ScreenSpaceOverlay HUD, Mission Board, Market/Station modals, Touch UI | `CanvasScaler`, `RectTransform`, live data binding to `PharaohRoadSession` |
| `Assets/Scripts/PharaohAudioManager.cs` | Curated CC0 music, wind/river/town proximity ambience & foley | Spatial volume interpolation by distance to Nile / cities |
| `Assets/Scripts/RoadsOfThePharaohsGame.cs` | Main game loop connecting world, mission timer, vehicles, and UI | Central coordinator; emits `Frame 5 rendered` startup telemetry |

---

## 2. How Core Systems Work (Q&A Explanations)

### Player Movement & Camera
- **Camera-Relative Movement (`PlayerCharacterController.StepOnFoot`):** Reads `Camera.main.transform.forward` and `.right`, zeroes their `Y` components so the player stays horizontal, normalizes, and moves via Unity's `CharacterController.Move` with gravity (`-22 m/s²`).
- **Orbit Camera (`ThirdPersonOrbitCamera.LateUpdate`):** Rotates `(0, 0, -distance)` by `Quaternion.Euler(_pitch, _yaw, 0)`. Before placing the camera, `Physics.SphereCast` checks for buildings/cliffs and pulls the camera closer so geometry never blocks the view.

### Vehicle Mounting & Seating Animation
- When mounting the Ox-Cart (`DriverSeat`) or Nile Boat (`CaptainSeat`), `PlayerCharacterController.MountToSeat`:
  1. Disables `CharacterController` and clears pending ground interactables.
  2. Parents the player directly onto the seat anchor (`SetParent(seatAnchor, false)`) with inverse lossy-scale compensation so the player stays human-sized regardless of vehicle scale.
  3. Sets Animator boolean `IsSeated = true`, which triggers the real `HumanArmature|Man_Sitting` clip baked into `Assets/Resources/MerchantPlayerAnimator.controller`.
  4. Locks `localPosition = Vector3.zero` and `localRotation = Quaternion.identity` in `LateUpdate` so the player rides smoothly without drifting or sliding over bumps/waves.
- On exiting (`DismountSafely`), multiple side/rear exit candidates are tested against deep water (`IsDeepWater`) and obstacle capsules (`Physics.CheckCapsule`) before snapping safely to ground or wooden pier surfaces.

### Mission Progression & Cargo Integrity
- `PharaohRoadSession` owns `Satchel (16)`, `CartHold (24)`, and `BoatHold (36)`. Weights (`Grain=1`, `Timber=2`, `Copper=2`, `Livestock=3`, `Soldiers=2`) prevent impossible overloads.
- Whenever cargo changes (`UiBuy`, `UiCollectSpecial`, `Transfer`, `UiSellAllAtCity`, `UiDeliverToCity`), `SyncAllCargoVisuals()` rebuilds the visible 3D sacks, lumber, copper crates, livestock pen animals, and armed soldier passengers on the cart/boat directly from the authoritative `CargoHold` counts.
- Rewards are guarded by `_paidMissionRewards` (`HashSet<string>`) and `RewardPaid` so every mission pays exactly once.

### Forgiving Harbor Arrival Triggers
- Each of the 4 cities (`Edfu`, `Thebes`, `Abydos`, `Memphis`) has a `CityHarborZone` trigger (`28m × 10m × 36m`) highlighted by a glowing perimeter frame and 4 buoys.
- `HarborZoneMath` checks both `BoxCollider` bounds overlap with the boat's hull collider and horizontal distance so docking works smoothly from any angle without pixel-hunting. Entering turns the harbor markers from amber to bright green.

### Lighting, Textures, Materials & Shaders
- **Terrain (`CreateTerrainMesh`):** Built programmatically from height function `SampleGroundHeight(x, z)` so west-bank towns sit on flat sandstone (`y = 1.6m`), slope down at `x = 34..40m` into the submerged riverbed (`y = -2.6m`), and rise into desert cliffs on the east bank (`x >= 100m`).
- **Lighting:** Warm `DirectionalLight` with soft shadows + `AmbientMode.Trilight` + linear fog.
- **Shaders:** Uses URP `Custom/MobileCivilizationLit` (lit diffuse + normal + smoothness) and `Custom/MobileNileWater` (animated river water).

---

## 3. UX & UI Architecture (Presentation Q&A Notes)

| New UX Script | Role | Key Concepts |
|---|---|---|
| `Assets/Scripts/EgyptianUiTheme.cs` | Visual design palette, sprite helper, `Screen.safeArea`, `GameSettingsData` | Papyrus/warm-brown/gold theme consistency, anchor-scaled bars, `PlayerPrefs` JSON persistence |
| `Assets/Scripts/NavigationGuideUi.cs` | Top compass strip and pooled screen markers | 3D-to-2D projection (`Camera.WorldToScreenPoint`), viewport clamping, zero runtime `Destroy`/`Instantiate` churn |
| `Assets/Scripts/JourneyPersistence.cs` | Saves/restores session, guide progress & world positions | Clean serialization of pure `SessionSnapshot` for Main Menu `Continue Journey` |
| `Assets/Scripts/CardVisualCatalog.cs` | Centralized offline sprite registry for 20 card images | `ScriptableObject` references + `SpriteAtlas` packing with zero network dependency |
| `Assets/Scripts/PharaohGuideModel.cs` | Pure-C# 12-step action-validated tutorial & 6-contract resolver | Event-driven `OnStateChanged` step gating (`Guided`/`Hint`/`Off`), touch vs. PC binding labels |
| `Assets/Scripts/WorldGuidanceIndicator.cs` | Single dominant 3D world marker (arrow, ring, beam, chevrons) | `PrimitiveType.Cube`-only IL2CPP-safe geometry & pooled route breadcrumbs |
| `Assets/Scripts/UiSpotlightController.cs` | Dynamic UI highlight frame & modal scrim overlay | `GetWorldCorners` → `SafeAreaRoot` coordinate projection with pulsing gold border |

### How the HUD Gets Mission State Without Wasting Frame Time
- `PharaohRoadSession` maintains an integer `StateVersion` incremented whenever money, cargo, missions, or deliveries change, plus a pure C# method `GetActiveObjectiveStep(CityId)` that decides whether the player currently needs to acquire goods at the origin city or deliver/sell them at the destination.
- `GameHudController.RefreshHud()` checks whether `StateVersion`, `currentCity`, `ActiveMode`, or integer countdown seconds changed before updating UI strings or fill bars — eliminating steady-frame GC string allocations.

### How Contextual Interactions Work Across PC & Android
- `RoadsOfThePharaohsGame.BuildInteractionContext()` inspects `PlayerCharacterController.NearestInteractable` (`IRoadInteractable`) and vehicle proximity to produce both a keyboard prompt (`E — Talk / Trade`) and a short mobile verb (`TRADE`, `MISSIONS`, `WAREHOUSE`, `MOUNT CART`, `BOARD BOAT`).
- On PC, a bottom-center papyrus prompt badge appears in range; on Android, keyboard strings are hidden, `BtnTouchInteract` updates its label and `interactable` state dynamically, and quick-board only appears when standing close enough to board.

### How Inventory UI Synchronizes With Real Gameplay & 3D Cargo
- The 4-panel **Cargo & Inventory** view reads directly from `Session.Satchel`, `Session.CartHold`, `Session.BoatHold`, and `Session.GetDeliveredCount(type)`.
- Clicking `+1`/`+3` Buy or `-> Cart` / `-> Boat` calls `PharaohRoadSession.TryBuyCommodity` / `TryTransferItem` and then invokes `SyncAllCargoVisuals()`, immediately updating visible 3D sacks, timber, copper crates, pen livestock, and boat soldiers.

### How Navigation Markers & Compass Work
- `NavigationMath` computes flat horizontal bearing (`Math.Atan2(dx, dz)`) and shortest signed delta angle from the camera yaw (`_camCtrl.YawDegrees`).
- `NavigationGuideUi` slides cardinal ticks (`N..NW`) and the objective chevron across the compass bar, projects the active target via `Camera.WorldToScreenPoint` onto a pooled badge clamped safely inside screen bounds, and displays pooled badges for nearby city stations (`MARKET`, `WAREHOUSE`, `DOCK`, `MISSIONS`).

### Mobile Controls vs. PC Controls
- Both platforms feed the same `PlayerInputHandler` properties (`MoveAxis`, `LookDelta`, `RunHeld`, `BrakeHeld`, `InteractPressed`, `VehicleTogglePressed`).
- `TouchControlsRoot` renders inside `SafeAreaRoot`, places the right-half `CameraDragZone` behind buttons so drags never accidentally fire buttons, swaps Joystick + `RUN` on foot for steering pedals + `GO/SAIL` + `REV` + `BRAKE` + `EXIT VEHICLE` when mounted, and clears held touch states cleanly whenever a modal opens.
