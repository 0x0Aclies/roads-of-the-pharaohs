# Roads of the Pharaohs (CSC-317 Standalone 3D Project)

A standalone, self-contained 3D Bronze Age Egyptian transport and mission game developed for **CSC-317** using **Unity 2022.3.40f1 LTS (URP)**, separated cleanly from the preserved Civilization: Antiquity grand-strategy repository.

> **Project Isolation Note:** This CSC-317 repository is isolated in its own directory (`roads-of-the-pharaohs-csc317/`) and separate Git remote. The original Civilization grand-strategy files remain untouched outside this repository.

---

## Playable World — 4 Egyptian Cities

1. **Edfu (South):** Temple of Horus, Farm Barn, Grain Silos, Wheat Plots, Livestock Yard, Market, Mission Board, Pier & Harbor Zone.
2. **Thebes (Capital Start):** Karnak Temple, Market Plaza, Barracks / Military Garrison Post, Livestock Pen, Ox-Cart Spawn, Mission Board, Pier & Harbor Zone.
3. **Abydos (Central):** Sacred Pantheon, Copper Forge, Market, Supply Warehouse, Mission Board, Pier & Harbor Zone.
4. **Memphis (North):** Grand Temple, Royal Citadel, Imperial Market, Garrison Depot, Granary, Mission Board, Pier & Harbor Zone.

All four cities are connected by a continuous **west-bank King's Road** for the **Ox-Cart** and a navigable **Nile River channel** (`x = 48..94`) with **4 forgiving harbor trigger zones** for the **Nile Felucca boat**.

---

## Mission System (6 Authored Contracts)

Open any city's **Mission Board** (Golden Pillar or **MISSIONS** HUD button) to accept or retry:

1. **Grain for Abydos** *(Agricultural Supply)* — Buy 3 Emmer Grain and deliver to Abydos Warehouse (`+90d`).
2. **Royal Herd to Edfu** *(Livestock Transport)* — Collect 2 Livestock at Thebes Livestock Pen and escort them south to Edfu Yard (`+110d`).
3. **Cedar & Copper for Memphis** *(Timber & Copper Trade)* — Purchase 2 Timber + 2 Copper and sell them at Memphis Market (`+130d` bonus).
4. **Garrison Reinforcement** *(Military Reinforcement)* — Muster 4 Nile Soldiers at Thebes Barracks and deploy them to Memphis Garrison (`+140d`).
5. **Urgent Flood Relief** *(Urgent Delivery)* — Deliver 3 Emmer Grain from Edfu to Abydos Warehouse within `180s` (`+160d`).
6. **Southern Copper Procurement** *(Market Procurement)* — Visit Edfu Market and purchase 3 Copper Ingots (`+85d`).

Every cargo category renders distinct 3D visuals aboard the cart and boat matching actual inventory counts: **Grain sacks**, **Cedar lumber**, **Copper crates**, **Animals inside wooden pen rails**, and **Armed Egyptian Soldiers**.

---

## Controls

### Windows PC (`builds/Windows/RoadsOfThePharaohs.exe`)
- **Move / Drive Cart / Sail Boat:** `W A S D` or Arrow Keys
- **Sprint (On Foot):** `Left Shift`
- **Orbit Camera:** Hold **Right Mouse Button** and drag
- **Interact / Trade / Mission Board / Dismount:** `E`
- **Mount / Exit Nearest Vehicle:** `F`
- **Vehicle Brake:** `Space`
- **Cargo & Inventory:** `I` or `Tab` (or **CARGO** HUD button)
- **Travel Overview Map:** `M` (or **MAP** HUD button)
- **Pause / Back:** `Esc` or click **MENU**

### Android (`builds/Android/RoadsOfThePharaohs.apk`)
- **Walk / Run:** Bottom-left **Virtual Joystick** + **RUN** hold button
- **Drive / Sail:** **< LEFT / RIGHT >** steering pedals + **GO / SAIL**, **REV**, and **BRAKE** pedals
- **Orbit Camera:** Drag the right half of the screen
- **Interact / Quick Board / HUD:** Dynamic contextual **USE** (`TRADE`, `MISSIONS`, `WAREHOUSE`, etc.), **MOUNT CART / BOARD BOAT**, **EXIT VEHICLE**, **CARGO**, **MAP**, **MISSIONS**, and **MENU**

---

## Documentation Suite
- [PHARAOHS_GUIDE_DOCUMENTATION.md](PHARAOHS_GUIDE_DOCUMENTATION.md) — Pharaoh's Guide interactive 12-step tutorial, spotlight, world guidance, modes & verification
- [VISUAL_ASSET_IMPLEMENTATION_REPORT.md](VISUAL_ASSET_IMPLEMENTATION_REPORT.md) — 20 Bronze Age card illustrations, catalog mappings & Android optimization
- [UX_AUDIT.md](UX_AUDIT.md) — Phase A UX audit & before-capture findings
- [UX_IMPLEMENTATION_REPORT.md](UX_IMPLEMENTATION_REPORT.md) — Complete UX overhaul summary & verification evidence
- [STUDENT_GUIDE.md](STUDENT_GUIDE.md) — Plain-language gameplay, graphics & UX architecture walkthrough for professor Q&A
- [REPORT_OUTLINE.md](REPORT_OUTLINE.md) — Report structure mapped to CSC-317 grading criteria
- [DEMO_VIDEO_SCRIPT.md](DEMO_VIDEO_SCRIPT.md) — 3–4 minute presentation & live demo script
- [TEAM_CONTRIBUTIONS_TEMPLATE.md](TEAM_CONTRIBUTIONS_TEMPLATE.md) — Team roster & contribution sign-off template
- [Assets/Resources/Audio/ATTRIBUTION_AND_LICENSES.txt](Assets/Resources/Audio/ATTRIBUTION_AND_LICENSES.txt) — CC0 audio license registry
- [Assets/Resources/CardArt/CARD_ART_LICENSES.txt](Assets/Resources/CardArt/CARD_ART_LICENSES.txt) — Offline card illustration provenance registry

---

## Verification Summary (Isolated Build)
- **Standalone Unit Tests (`Tests/RoadsTests.csproj`):** `21 passed, 0 failed, 0 skipped` (full 6-mission step-by-step playthrough with guide spotlights, exact-once rewards, urgent timer/retry, capacity bounds & auto-hold spill, unlimited capacity mode, livestock/military destination matching, harbor math, `NavigationMath`, save/restore snapshots, card art mappings, and all 12 Pharaoh's Guide steps).
- **Windows x64 Build (`RoadsOfThePharaohs.exe`):** Built cleanly with `0` compile errors (`PE32+ x86-64 Windows GUI`); not executed on a Windows host.
- **Android ARM64 Build (`RoadsOfThePharaohs.apk`, `com.csc317.roadsofthepharaohs`):** Built cleanly with `0` compile errors (`35 MB` APK, `20/20` card illustrations + `14` CC0 audio clips); verified live across Controls Guide, Stage A touch HUD, Cargo & Inventory, Travel Overview fast travel, and Pause/Free-Play controls on `DNY-NX9` (Android 16, `0` runtime errors).
