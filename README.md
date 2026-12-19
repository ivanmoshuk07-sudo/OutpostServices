# OutpostServices 0.1.01-test31

Kenshi mod for **Meitou** (0.37.x): services for the player's outpost — shops, bar, police, waystation, crematorium, run by NPC.
A C# port of KenshiShop (RE_Kenshi + KenshiLua); the records stay those of KenshiShop.mod, so research and buildings are the same.

## 0.0.01 — buildings and furniture
- 8 buildings of KenshiShop (records 100–107). When the player finishes one, the mod furnishes it once
  (the same 456 pieces as KenshiShop; the crematorium has none).
- Owners as in KenshiShop: seats and beds of the bar and the waystation 50/50 player/NPC, everything else the NPC faction
  (`400-KenshiShop.mod`).
- Log: Meitou `log.txt`, lines `mod OutpostServices: OS_*`.

## 0.1.01 — owners (test3)
- The building belongs to the NPC faction, its furniture as above. Meitou loads every player-built site as the player's, so the mod gives
  the owners again once per session for every finished building (after a load too). Log: `OS_OWNER_APPLY`, `OS_OWNER_UNMATCHED`.

## 0.1.01 — staff (test4)
- Bar only for now: bartender (template 300) and 2 guards (7800), NPC squads of `400-KenshiShop.mod` (`SpawnPlatoon`; home = nearest town site,
  as Meitou requires one), tagged by the mod and found again after a load. Log: `OS_STAFF_SPAWN`, `OS_STAFF_FOUND`, `OS_STAFF_STATE`, `OS_STAFF_HOUR`.

## 0.1.01 — staff AI (test5)
- One guard per floor (test6): two guard squads of one member, each homed with all of its floor's guard posts (test10: test7's 30-minute rotation removed, it broke the AI)
  Node spots face as Meitou lays nodes (yaw - 90°).
- Staff platoons are held by the mod (`HoldPlatoon`: no trips to the home town Meitou made them take), get KenshiShop's RoleAI packages
  and a home: the building as a town building with the vanilla layout's shopkeeper / general / guard nodes
  (`buildings/<Building>/posts.json`, from KenshiShop PostData), its beds and seats. Log: `OS_STAFF_HOLD`, `OS_STAFF_HOME_BUILT`, `OS_STAFF_HOME`,
  `OS_STAFF_PACKAGE`. Staff packages are new records in the data phase, goals in the author's order and priorities, copies of tasks whose priority differs (test13, `OS_TASK_COPY`); test15: post task back, the floor guard's post changes every 30 game minutes (`OS_STAFF_POST`), first aid orders on wounded player characters (`OS_STAFF_TREAT`); test16: the NPC storages are the trader's stock containers, filled and restocked by Meitou (`OS_STOCK_*`); test17: a squad shop made before the home is dropped so Meitou remakes it over the storages (`OS_STOCK_RESET`); test18: after a load the shop moves onto the storages keeping its fills and restock time (`OS_STOCK_TRANSFER`), goods counted on each change (`OS_STOCK_GOODS`); test19: the storage bindings are checked 2 s after registration, then once a game day, and made again when stale (`OS_STOCK_CHECK`, `OS_STOCK_REBIND`); test20: `OS_STOCK_FILL` only for a real fill, `OS_STOCK_SCHEDULE` when only the restock tick changed; test21: the staff's AI town is the player town of the building (`OS_STAFF_TOWN`); test22: police chief (310, package `3-OutpostServices.mod`), by day outside the door, by night a guard post (`OS_STAFF_DOOR`, `OS_STAFF_POST`); test23: the door post is Meitou's point past the first door, the chief's other goals logged (`OS_STAFF_POST_WAIT`); test24: police patrol (311, package `4-OutpostServices.mod`: town patrol 6-23, stay home in the tower 23-6); test25: the patrol's near/away flips are not logged; test26: the chief hires a night patrol, then a day patrol, 20 000 each (dialogue codes 1801-1803, `OS_HIRE*`); test27: police interior (65 pieces) and OutpostServices.mod from KenshiShop 1.1.5-test12; test28: the staff is revived on death and gets lost limbs back, the parts past death at -50 % (`OS_STAFF_REVIVE`, `OS_STAFF_LIMB`, `OS_STAFF_RESTORE`); test29: parts kept at or above -98 % (test30: -50 %); test31: built for Meitou 0.37.0 (flesh - stun) on health changes, revive counts death as the engine: `1-OutpostServices.mod` guard
  (vanilla town guard, post 24 h), `2-OutpostServices.mod` bartender (vanilla Shop-24hr + Shopkeeper) (`OS_PACKAGE_ADD`). Each member keeps a first aid and a robotics repair kit (test9, KenshiShop Supplies): `OS_STAFF_KIT`.

## Test mode
A `test_mode.txt` file in the mod folder (test archives `*_testmode.zip`) makes the research 200–207 level 1, 1 hour and free, and the
buildings 100–107 cost 1 building material and build 100 times faster (in memory; the .mod is unchanged). Delete the file for normal play.

## Install
Copy the `OutpostServices` folder into Meitou's `mods` folder and enable it. Do not enable KenshiShop in the same Meitou install
(the same records).

## Layout
- `src/Core` — shared: entry, log, module loading, furniture system, owner rules.
- `src/Buildings/<Building>` — one module per building: its record, its settings and `furniture.json`.
- `tests` — data checks (`python3 tests/data_check.py [KenshiShop/scripts]`).
- `tools` — `export_furniture.lua` (KenshiShop layouts → JSON), `package.py` (mod folder and zip).

Licence: GPL-3.0.
