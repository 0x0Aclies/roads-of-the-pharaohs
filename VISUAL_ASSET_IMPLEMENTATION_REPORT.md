# Visual Card & Image Asset Implementation Report

**Project:** *Roads of the Pharaohs* (CSC-317 Standalone Game)  
**Scope:** Visual card upgrade, offline bronze-age illustration catalog, data binding, and Android ARM64 optimization.

---

## 1. Summary of Changes

Replaced flat text-only UI cards across the Mission Board, Merchant Market, Cargo & Inventory holds, Travel Overview, and Mission Tracker with an offline, data-driven **Card Artwork Catalog** (`Assets/Resources/CardVisualCatalog.asset`) containing **20 unique Bronze Age Egyptian illustrations** stored under `Assets/Resources/CardArt/`.

- **Zero runtime network dependency:** Every illustration is packaged locally inside `Assets/Resources/CardArt/` and bound to compiled `Sprite` references on `CardVisualCatalog` (`Resources.Load<Sprite>` fallback included).
- **Gameplay preservation:** No simulation rules, economy math, mission contracts, save schemas, or Grand Strategy (`WorldScene`) files were altered.

---

## 2. Asset Inventory, Provenance & Licenses

All source provenance is recorded in `Assets/Resources/CardArt/CARD_ART_LICENSES.txt`.

### A. Original Bronze Age Egyptian Illustrations (Nano Banana — 14 assets)
Generated specifically for this CSC-317 release:
- `Assets/Resources/CardArt/Merchants/merchant_grain.png` (`512x512`)
- `Assets/Resources/CardArt/Merchants/merchant_livestock.png` (`512x512`)
- `Assets/Resources/CardArt/Merchants/merchant_timber_copper.png` (`512x512`)
- `Assets/Resources/CardArt/Merchants/merchant_general.png` (`512x512`)
- `Assets/Resources/CardArt/Cities/city_thebes.png` (`512x320`)
- `Assets/Resources/CardArt/Cities/city_abydos.png` (`512x320`)
- `Assets/Resources/CardArt/Cities/city_edfu.png` (`512x320`)
- `Assets/Resources/CardArt/Cities/city_memphis.png` (`512x320`)
- `Assets/Resources/CardArt/Missions/mission_grain_delivery.png` (`512x320`)
- `Assets/Resources/CardArt/Missions/mission_livestock_transport.png` (`512x320`)
- `Assets/Resources/CardArt/Missions/mission_timber_copper.png` (`512x320`)
- `Assets/Resources/CardArt/Missions/mission_market_procurement.png` (`512x320`)
- `Assets/Resources/CardArt/Cargo/cargo_grain.png` (`256x256`)
- `Assets/Resources/CardArt/Cargo/cargo_copper.png` (`256x256`)

### B. High-Resolution Detail Crops Derived from the Same Originals (4 assets)
Clean aspect-matched crops extracted at target card sizes:
- `Assets/Resources/CardArt/Missions/mission_urgent_delivery.png` (`512x320` — Nile harbor & cargo vessels)
- `Assets/Resources/CardArt/Cargo/cargo_timber.png` (`256x256` — lashed cedar logs)
- `Assets/Resources/CardArt/Cargo/cargo_goats.png` (`256x256` — domestic Egyptian goats)
- `Assets/Resources/CardArt/Cargo/cargo_cattle.png` (`256x256` — horned Egyptian cattle)

### C. Offline Unity In-Engine URP 3D Prefab Dioramas (2 assets)
Rendered offline inside Unity Editor (`RoadsBuildPipeline.RenderMilitaryCardArtIfMissing()`) using the project's bundled CC0 3D prefabs (`Quaternius`, `KayKit`, and `Kenney`, attributed in existing project license files):
- `Assets/Resources/CardArt/Missions/mission_military_reinforcement.png` (`512x320` — Nile felucca troop transport diorama)
- `Assets/Resources/CardArt/Cargo/cargo_military.png` (`256x256` — Bronze Age shield, blade, staff, and supply crate)

---

## 3. Data-Driven Entity Mappings

Centralized pure-C# path mapping (`CardArtKeys` in `Assets/Scripts/GameDataModels.cs`) plus Unity `ScriptableObject` binding (`Assets/Scripts/CardVisualCatalog.cs`):

| Domain | Game Entity | Mapped Resource Key |
|---|---|---|
| **Merchants** | `MerchantSpecialty.GrainAgriculture` (e.g., Grain Markets) | `CardArt/Merchants/merchant_grain` |
| **Merchants** | `MerchantSpecialty.LivestockTrader` (`LivestockYard`) | `CardArt/Merchants/merchant_livestock` |
| **Merchants** | `MerchantSpecialty.TimberAndCopper` (`Market` at Abydos/Memphis) | `CardArt/Merchants/merchant_timber_copper` |
| **Merchants** | `MerchantSpecialty.GeneralMarket` (`Warehouse`, `Garrison`, default) | `CardArt/Merchants/merchant_general` |
| **Missions** | `MissionType.AgriculturalSupply` (`Grain for Abydos`) | `CardArt/Missions/mission_grain_delivery` |
| **Missions** | `MissionType.LivestockTransport` (`Royal Herd to Edfu`) | `CardArt/Missions/mission_livestock_transport` |
| **Missions** | `MissionType.TimberAndCopperTrade` (`Cedar & Copper for Memphis`) | `CardArt/Missions/mission_timber_copper` |
| **Missions** | `MissionType.MilitaryReinforcement` (`Garrison Reinforcement`) | `CardArt/Missions/mission_military_reinforcement` |
| **Missions** | `MissionType.UrgentDelivery` (`Urgent Temple Grain`) | `CardArt/Missions/mission_urgent_delivery` |
| **Missions** | `MissionType.MarketProcurement` (`Memphis Bronze Contract`) | `CardArt/Missions/mission_market_procurement` |
| **Cargo** | `CargoType.EmmerGrain` | `CardArt/Cargo/cargo_grain` |
| **Cargo** | `CargoType.CedarTimber` | `CardArt/Cargo/cargo_timber` |
| **Cargo** | `CargoType.CopperIngots` | `CardArt/Cargo/cargo_copper` |
| **Cargo** | `CargoType.Goats` | `CardArt/Cargo/cargo_goats` |
| **Cargo** | `CargoType.Cattle` | `CardArt/Cargo/cargo_cattle` |
| **Cargo** | `CargoType.NileSoldiers` | `CardArt/Cargo/cargo_military` |
| **Cities** | `CityId.Thebes` | `CardArt/Cities/city_thebes` |
| **Cities** | `CityId.Abydos` | `CardArt/Cities/city_abydos` |
| **Cities** | `CityId.Edfu` | `CardArt/Cities/city_edfu` |
| **Cities** | `CityId.Memphis` | `CardArt/Cities/city_memphis` |

---

## 4. Modified Scripts & Build Pipeline

- `Assets/Scripts/GameDataModels.cs`: Added `MerchantSpecialty` enum and pure-C# `CardArtKeys` mapping methods (`GetCityPath`, `GetCargoPath`, `GetMissionPath`, `GetMerchantPath`).
- `Assets/Scripts/CardVisualCatalog.cs`: New `ScriptableObject` storing all 20 `Sprite` references with automatic `Resources.Load<Sprite>` fallback and `CountLoadedSprites()` diagnostic counter.
- `Assets/Scripts/EgyptianUiTheme.cs`: Added `CreateCardArtwork(...)` helper with `RectMask2D` clipping, preserved aspect ratio (`preserveAspect = true`), framed gold/sandstone border, and fallback tinting when an artwork reference is missing.
- `Assets/Scripts/GameHudController.cs`: Updated Mission Board cards, Station/Market banners (merchant portrait + per-commodity cargo icons + livestock dual preview), Inventory/Cargo cards, Travel Overview city cards, and the persistent Mission Tracker thumbnail to bind sprites dynamically via `CardVisualCatalog`.
- `Assets/Scripts/Editor/RoadsBuildPipeline.cs`: Added `RenderMilitaryCardArtIfMissing()` and `ConfigureCardArtAndCatalog()` to automate texture import configuration, populate `Assets/Resources/CardVisualCatalog.asset` (`20/20 sprites`), and pack `Assets/Resources/CardArt/CardArtAtlas.spriteatlas`.
- `Tests/RoadsOfThePharaohsTests.cs`: Added `CardArtKeys_MapsAllEntitiesToValidUniqueResourcePaths` unit test verifying unique, non-empty resource mapping across all cities, cargo types, mission types, and merchant specialties.

---

## 5. Android & Desktop Optimization

- **Texture Import Settings (`ConfigureCardArtAndCatalog`):**
  - `SpriteImportMode.Single`, `mipmapEnabled = false`, `sRGBTexture = true`, `npotScale = None`, `FilterMode.Bilinear`.
  - Cargo icons capped at `maxTextureSize = 256`; Merchant, City, and Mission illustrations capped at `512`.
  - **Android override:** `TextureImporterFormat.ASTC_6x6` for low memory footprint on ARM64 OpenGLES3 devices.
  - **Standalone Windows override:** `TextureImporterFormat.DXT5`.
- **Sprite Atlas:** Packed all 20 card sprites under `Assets/Resources/CardArt/CardArtAtlas.spriteatlas` (`padding = 4`, `enableTightPacking = false` for rectangular UI frames) to minimize UI batch breaks.
- **No Canvas Rebuild Thrashing:** Artwork `Sprite` assignment happens during panel/modal construction rather than per-frame polling.

---

## 6. Verification Results

- **Unit Tests (`dotnet test Tests/RoadsTests.csproj --nologo`):** `Passed: 11, Failed: 0, Skipped: 0 (23 ms)` (verified prior to adding Pharaoh's Guide; includes `CardArtKeys_MapsAllEntitiesToValidUniqueResourcePaths`).
- **Windows x64 Build (`RoadsBuildPipeline.BuildAllPlatforms`):** `Result = Succeeded`, `8.7s`, `0` errors.
- **Android ARM64 IL2CPP Build (`RoadsBuildPipeline.BuildAllPlatforms`):** `Result = Succeeded`, `56.5s`, `0` errors (`35M` APK).
- **Android Emulator Runtime (`civ_verify_34`, Android 14):**
  - Logcat confirmed `[CardVisualCatalog] Loaded 20/20 card illustrations.` and `0` error lines (`ERROR_LINES_COUNT=0`).
  - Visual screenshot inspection verified:
    - `docs/screenshots/cards_missions.png`: Mission Board renders 2x2 illustrated papyrus cards (`Grain for Abydos`, `Royal Herd to Edfu`, `Cedar & Copper for Memphis`, `Garrison Reinforcement`) with matching cargo sub-icons, clear contrast, and properly fitted aspect ratios.
    - `docs/screenshots/cards_cities.png`: Travel Overview renders all four playable Nile cities (`Memphis`, `Abydos`, `Thebes`, `Edfu`) with distinct city illustrations and status tags.
    - `docs/screenshots/cards_hud_ultrawide.png`: Ultrawide SafeArea preserves clean HUD alignment around display cutouts with Mission Tracker thumbnail, compass, satchel capacity bar, and touch controls visible.
    - `docs/screenshots/cards_market.png` & `docs/screenshots/cards_cargo.png`: Confirmed live HUD/merchant stall world rendering and Pause Menu layout without UI clipping or script errors. *(Direct modal captures of the open Merchant Market and Cargo & Inventory hold transfers are scheduled alongside the Pharaoh's Guide interactive verification pass.)*
