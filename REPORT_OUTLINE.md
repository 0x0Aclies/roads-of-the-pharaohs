# CSC-317 Final Project Report Outline — Roads of the Pharaohs

Use this structured outline for the written report submitted to the professor. Every technical section maps directly to real code in `Assets/Scripts/`.

## 1. Game Title and Team Members
- **Project Title:** Roads of the Pharaohs (Standalone Ancient Egyptian 3D Transport & Mission Game)
- **Course:** CSC-317 — Computer Graphics & Interactive 3D Game Development
- **Team Members:** *[Insert team names and IDs from `TEAM_CONTRIBUTIONS_TEMPLATE.md`]*

## 2. Tools and Frameworks
- **Engine & Pipeline:** Unity 2022.3.40f1 LTS with Universal Render Pipeline (URP 14.0.9 / Mobile Renderer)
- **Language & Math:** C# (`RoadsOfThePharaohs` namespace; deterministic `UnityEngine.Mathf` / `Vector3` / `Quaternion`)
- **Targets:** Windows x64 (Mono) and Android ARM64 (IL2CPP, OpenGL ES 3.0, ASTC)
- **Testing:** NUnit 3.13.3 (`Tests/RoadsTests.csproj` on .NET 6)
- **Assets:** Public-domain CC0 3D prefabs (Quaternius characters/animals, Kenney buildings/boats/props) and CC0 OGG Vorbis audio (`Assets/Resources/Audio/ATTRIBUTION_AND_LICENSES.txt`)

## 3. Game Overview and Objective
- Third-person Bronze Age Egyptian logistics and mission game spanning **4 cities** along the Nile Valley: **Edfu** (south), **Thebes** (capital start), **Abydos** (central forge/sacred city), and **Memphis** (northern citadel).
- Players walk, trade at city markets, drive an ox-pulled land cart along the west-bank King's Road, transfer cargo at city piers, sail a Nile cargo felucca across 4 harbor trigger zones, and complete **6 distinct missions**:
  1. Agricultural Supply (*Grain for Abydos*)
  2. Livestock Transport (*Royal Herd to Edfu*)
  3. Timber & Copper Trade (*Cedar & Copper for Memphis*)
  4. Military Reinforcement (*Garrison Reinforcement*)
  5. Urgent Delivery (*Urgent Flood Relief — 180s countdown*)
  6. Market Procurement (*Southern Copper Procurement*)

## 4. Lighting and Shading
- **Directional Sun Light:** `NileWorldBuilder.SetupLightingAndEnvironment` configures a warm daylight directional sun (`RGB (1.0, 0.94, 0.82)`, intensity `1.25`, rotated `46°, -35°, 0°`) with soft shadows.
- **Trilight Ambient Lighting & Atmospheric Fog:** Sky, equator, and ground hemisphere ambient colors create warm sandstone bounce light, paired with linear desert haze fog (`135m–420m`).
- **Custom URP Shaders (`Assets/Shaders/`):**
  - `Custom/MobileCivilizationLit`: Diffuse + normal map + metallic/smoothness forward-lit URP shader (`NileWorldBuilder.CreateLitMaterial`).
  - `Custom/MobileNileWater`: Animated stylized water surface shader applied to the continuous Nile channel (`580m` north-south).

## 5. Camera Transformations
- Implemented in `ThirdPersonOrbitCamera.cs`:
  - **Spherical Orbit Rotation:** Yaw and pitch angles converted via `Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.back` to orbit smoothly behind the active entity (`OnFoot` `6.4m`, `Ox-Cart` `9.8m`, `Nile Boat` `16.0m`).
  - **Exponential Smoothing & FOV:** Frame-rate-independent damping (`1f - Mathf.Exp(-followSpeed * dt)`) and dynamic FOV (`58° → 62° → 65°`).
  - **Collision Avoidance & Bounds Clamp:** `Physics.SphereCast` pulls the camera inward before walls/buildings, and terrain height sampling keeps the camera above sand and water (`minCamY`).

## 6. Texture Mapping and Materials
- **Procedural Terrain Mesh (`CreateTerrainMesh`):** `64 × 140` vertex grid spanning `200m × 560m` with explicit planar UVs (`x * 0.08f, z * 0.08f`), vertex elevation sampling (`SampleGroundHeight`), vertex biome colors (sand, green silt bank, cliff rock, riverbed), computed normals (`RecalculateNormals()`), and desert `sandDiffuse` texture mapped via `_BaseMap` / `_MainTex`.
- **Prop, Building & Vehicle Materials:** `VisualAssetCatalog.asset` links URP sandstone, mudbrick, cedar wood, road stone, and palette-baked materials across all 4 cities and cargo visuals.

## 7. Animation
- **Character Locomotion & Vehicle Seating:** `MerchantPlayerAnimator.controller` blends `Idle`, `Walk`, `Run` (`IsMoving`, `IsRunning`, `SpeedMult`) and transitions cleanly via `IsSeated` into `HumanArmature|Man_Sitting` when mounted on the Ox-Cart bench or Nile Boat helm bench (`PlayerCharacterController.MountToSeat`).
- **Animal Animation:** `OxCartVehicle` drives the pulling ox's `Animator` (`IsMoving`) directly from vehicle ground speed.
- **Transform Animation:** Boat hull wave bobbing, roll, and pitch (`Sin`/`Cos` over time and rudder angular velocity) plus rotating objective waypoint beacon.

## 8. Screenshots
- *[Insert actual captured screenshots from Unity Play Mode, Windows build, Android emulator, or physical device — do not fabricate images.]*

## 9. How to Run the Game
- **Windows:** Extract the Windows build folder and launch `builds/Windows/RoadsOfThePharaohs.exe` (`WASD`, `Shift`, `Right-Mouse Drag`, `E`, `F`, `Space`, `Esc`).
- **Android:** Install `builds/Android/RoadsOfThePharaohs.apk` (`ARM64`, Android 8.0+ API 26+) and use the virtual joystick, drag right side to rotate camera, `USE`, `BOARD`, steering/throttle pedals, `MISSIONS`, and `MENU`.

## 10. Team Contribution
- Reference completed `TEAM_CONTRIBUTIONS_TEMPLATE.md` table.
