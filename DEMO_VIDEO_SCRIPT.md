# Demo Video Presentation Script — Roads of the Pharaohs (3–4 Minutes)

## Scene 1 — Introduction & Architecture Overview (0:00 – 0:30)
- **Visual:** Launch game in **Thebes**; orbit camera around Karnak Temple, Market Plaza, Livestock Pen, Barracks, and Ox-Cart.
- **Narration:** "Roads of the Pharaohs is a standalone 3D Bronze Age Nile transport game built in Unity 2022.3 LTS with URP. It connects four cities—Edfu, Thebes, Abydos, and Memphis—using land carts, river boats, 6 authored missions, visible 3D cargo, and both PC and Android touch controls."

## Scene 2 — Graphics Showcase: Lighting, Terrain & Shaders (0:30 – 1:05)
- **Visual:** Pan slowly across the Thebes waterfront toward the east desert cliffs and green silt riverbank.
- **Narration:** "We generate a procedural height-sampled Nile Valley mesh with tiled desert sand UVs and normals, lit by a warm directional sun with soft shadows, trilight ambient light, and linear desert fog. Water uses our custom `MobileNileWater` URP shader, and buildings use `MobileCivilizationLit`."

## Scene 3 — First Mission & Ox-Cart Seating / Cargo (1:05 – 1:55)
- **Visual:** Walk to Thebes Mission Board (`E`) → show Mission 1 (*Grain for Abydos*), walk to Thebes Market (`E`) → buy 3 Grain, walk to Ox-Cart (`E`) → Load Satchel onto Cart → show **3D grain sacks** appearing on cart → Press `F` to mount.
- **Narration:** "Notice real inventory synchronization: buying grain deducts Deben, loading spawns visible grain sacks on the cart bed, and mounting switches our character rig to the `HumanArmature|Man_Sitting` clip locked onto the driver bench while the ox animates and the cart tilts cleanly along road slopes."

## Scene 4 — Multi-Modal Nile Travel & Harbor Trigger (1:55 – 2:45)
- **Visual:** Drive east to Thebes Pier (`F` dismount) → Harbor Transfer (`E`) → move sacks to Boat → Board Boat (`F`) → sail north into **Abydos** glowing harbor buoys (amber turns green + arrival toast) → disembark and deliver at Abydos Warehouse (`E`).
- **Narration:** "At the pier we transfer cargo to the Nile Felucca, which uses rudder turn inertia and wave pitch/roll. Entering any city's forgiving 28×36m harbor trigger turns the perimeter green, fires arrival feedback, and unlocks safe pier disembarkation."

## Scene 5 — Livestock, Soldiers & Urgent Missions + Controls (2:45 – 3:30)
- **Visual:** Open Mission Board (`MISSIONS` button) → show Livestock (*Royal Herd to Edfu*), Military (*Garrison Reinforcement*), Timber/Copper Trade, and Urgent Flood Relief (180s timer). Quickly show sheep/ox inside wooden boat pen or soldiers with shields/swords standing in formation aboard the boat, plus touch controls toggle in Pause `MENU`.
- **Narration:** "Different cargo types display authentic 3D visuals—animals inside pen rails, soldiers in formation, lumber, copper crates, and grain sacks—with enforced hold capacities and cross-platform PC + Android UI."
