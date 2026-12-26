# OutpostServices 0.1.01-test64

Kenshi mod for **Meitou** (built against 0.49.1; `gameVersion` `>=0.49.1 <0.50.0` in `meitou.json`): services for the player's
outpost (bar, shops, police, waystation, crematorium) run by NPC of the KenshiShop faction (`400-KenshiShop.mod`).
A C# port of KenshiShop (RE_Kenshi + KenshiLua); the records are those of KenshiShop.mod 1.1.5-test12, so research and buildings
are the same.

## What it does
- **Buildings:** the 8 KenshiShop buildings (records 100–107). When the player finishes one, the mod furnishes it once
  (460 pieces; the crematorium has none) and gives it to the NPC faction; seats and beds of the bar and the waystation are
  50/50 player/NPC. Meitou loads player-built sites as the player's, so the owners are given again once per session.
- **Staff** appears at the building's door once it is finished and is found again after a load:
  - Bar: bartender and two guards (one per floor); the cat Mars, bought from the bartender (100).
  - Engineering, armour, weapons: a trader (works 6–23, sleeps in the building's bed 23–6) and two guards; the ground-floor
    guard opens the doors at 6 and locks them at 23.
  - Robotics: a trader with the assortment of Black Desert City's robotics shop.
  - Waystation: a trader and two guards.
  - Police: the chief (by day at the door, by night inside) and a patrol of three (town patrol 6–23, the tower 23–6).
    The chief hires a night and a day patrol (20 000 each), sells the dog Bim (100; follows the chief by day, patrols the town
    by night) and has «Уходим из города»: the mod's buildings in that town go back to the player and the staff leave.
  - Crematorium: the undertaker carries corpses to the furnace.
- **Traders** sell from the building's NPC storages; Meitou fills and restocks them.
- **All staff:** knocked out instead of killed, lost limbs come back; they treat wounded player characters and keep a first aid
  and a robotics repair kit; one who goes past 1.3 × the town radius is sent back to the building.
- **Guards** of the bar, the shops and the waystation defend allies and put out intruders; they do not chase enemies on sight
  (Meitou gives no territory to an NPC squad in a player town). The police does.
- **Relations:** at every load the staff's faction takes the player's relations with all other factions (`OS_RELATIONS*`).
- **Waystation armour:** light and medium armour and headwear of every enabled mod is added to its goods (`OS_ARMOUR_POOL*`).
- **Police chief:** a new chief has the look and the name of Горн (`character/bodies/gorn.bod2`, `OS_CHIEF_LOOK`).
- **Alarm:** a police fight in the town, or an attack there on the staff or the player's characters, sends every guard in the town
  at the attackers until none is left (`OS_ALARM*`).

## Log
Meitou's `log.txt`, lines `mod OutpostServices: OS_*` (`OS_INIT`, `OS_FURN_*`, `OS_OWNER_*`, `OS_STAFF_*`, `OS_STOCK_*`, `OS_PET_*`,
`OS_HIRE*`, `OS_LEAVE_*`). A data-phase part that fails is logged as `OS_DATA_FAIL` and the rest of the mod still loads.

## Test mode
A `test_mode.txt` file in the mod folder (test archives `*_testmode.zip`) makes the research 200–207 level 1, 1 hour and free, and the
buildings 100–107 cost 1 building material and build 100 times faster (in memory; the .mod is unchanged). Delete the file for normal play.

## Install
Copy the `OutpostServices` folder into Meitou's `mods` folder and enable it. Meitou refuses the mod on a version outside `gameVersion`.
Do not enable KenshiShop in the same Meitou install (the same records).

## Layout
- `src/Core` — shared: entry, log, module loading, furniture, owners, staff, packages, stock.
- `src/Buildings/<Building>` — one module per building: its record, staff and `furniture.json` / `posts.json`.
- `tests` — data checks (`python3 tests/data_check.py [KenshiShop/scripts]`).
- `tools` — `export_furniture.lua`, `export_posts.lua` (KenshiShop layouts and posts → JSON), `package.py` (mod folder and zip).

Licence: GPL-3.0.
