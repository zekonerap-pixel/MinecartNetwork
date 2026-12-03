# Minecart Network

Early development version of a Stardew Valley SMAPI mod which lets players create named minecart stations and use them together with the game's minecart destinations in an expandable travel network.

## Current milestone: 0.1.0-alpha.30

Implemented foundation:

- per-save custom station model and persistence;
- in-game management menu opened with a configurable key (`N` by default);
- new stations cost 25,000g by default, configurable through GMCM, and gold is charged only after successful placement;
- persistent station recovery states protect paid stations from map upgrades, farmhouse/building changes, and removed mod locations;
- farmhouse/cabin stations additionally remember the exact house-upgrade level, so Robin's layout replacements are detected even when the old coordinates remain technically passable;
- legacy farmhouse stations without an upgrade-level baseline fail safe inside already-upgraded houses and are offered for free relocation instead of being silently kept as active destinations;
- structural map signatures detect changed passability/building footprints without reacting to purely cosmetic tile art changes;
- invalid stations are temporarily removed from rendering, collisions, and travel destinations instead of being deleted;
- affected stations can be repositioned for free from the management menu while retaining their name, category, visual style, orientation, and track settings;
- physical minecart placement with a separate arrival tile;
- stations can face up, right, down, or left;
- the minecart now occupies exactly **one logical tile**;
- each rail section occupies exactly **one logical tile**;
- the mine/tunnel entrance occupies one logical tile but may visually overhang it;
- configurable 0–8 track sections between the tunnel entrance and the minecart;
- new stations default to the intended composition: mine entrance -> two rail sections -> one-tile minecart -> clear arrival tile;
- Miner/Rustic vertical cart anchors match the projected longitudinal center of the Current cart without changing scale or atlas pixels;
- rail segments and portal overlaps use explicit ground depth bands, with portal sorting based on world coordinates rather than camera position;
- cart wheel anchors account for the selected rail atlas; isolated rail ends are cropped in source pixels without stretching, and Miner/Rustic use the lower running gear as their horizontal anchor;
- rails align to the map tile grid; cart frames use style-aware integer scaling (2x for Miner/Rustic, 3x–4x for compact styles), rail-centered ground anchors, and shared placement/normal rendering; entrance frames remain 96px;
- new procedural mine entrance uses a dark opening, timber frame, short internal rails, and a work lamp while final sprites are being developed;
- station rotation and track length are stored per station and preserved when moving it;
- the arrival tile is always placed immediately beyond the minecart, opposite the tunnel;
- only the arrival tile must be clear and walkable; the tunnel/track/cart construction corridor may cross structural map tiles and existing world geometry;
- station-to-station overlap is still prevented;
- live preview outlines the entire one-tile-wide construction corridor and highlights the required free arrival tile separately;
- simple generated world clutter inside the construction corridor is cleared automatically when the station is confirmed;
- reversible clutter currently includes spawned forage and litter/debris objects identified by the game;
- cleared object ID, stack, quality, position, and spawned state are stored with the station;
- moving or deleting a station restores those cleared objects before changing/removing the station;
- restoration refuses to overwrite a newly occupied tile, preventing silent item loss;
- complex/player-owned objects such as machines and chests are never destructively removed by the cleanup system;
- optional tracks and mine-entrance visuals;
- movement remains available while placement controls are isolated;
- the minecart interaction hitbox is also exactly one logical tile;
- action cursor appears while hovering an in-range custom minecart;
- left click over the cart or use the configured action button to open the network;
- collapsible destination categories and scroll support;
- live destination search in the travel menu header, matching station names and categories without case or accent sensitivity; clearing it restores the accordion;
- destination categories now behave as an accordion: opening one automatically closes every other category;
- opening a category moves it into view and focuses its first destination for keyboard/controller navigation;
- hover feedback for categories, destinations, and management controls;
- custom and vanilla minecart destinations share the same menu;
- vanilla and compatible modded minecart menus are routed into the unified UI through Harmony;
- minecart destinations are read from `Data/Minecarts` instead of being hardcoded;
- network unlock and destination conditions are respected through game-state queries;
- the `Default` network includes Minecart Network custom stations;
- compatible third-party networks are opened as their own isolated network instead of being merged into `Default`;
- third-party networks with available priced destinations fall back to their original menu so ticket/payment mechanics aren't bypassed;
- custom physical stations can be renamed, recategorized, moved, or deleted from an in-game editor;
- station names and manual categories use a wider custom naming dialog with a 40-character limit instead of being cut off by Stardew's narrow vanilla textbox width;
- management-menu status and description text now wrap cleanly inside the panel instead of overflowing or being truncated;
- long management-menu translations now auto-scale to a strict two-line region so they cannot overlap the title, balance, or recovery list;
- moving a station keeps the original position until the new position is confirmed;
- deleting a station requires a second confirmation click;
- new custom stations use automatic region classification when no category is supplied;
- automatic/manual category mode is stored per station, while older saves remain manual by default;
- automatic stations are grouped dynamically from their current map, so their effective region follows their location;
- automatic regions currently include Town, Mines, Farm, Mountain, Forest, Beach, Desert, Ginger Island, and Other;
- location names and location types are inspected heuristically so many modded maps can be classified without explicit compatibility patches;
- full controller navigation in the unified network and station editor menus;
- optional layered sprite loading with procedural fallbacks while directional pixel art is being developed;
- automatic GitHub Actions build validation using the SMAPI mod build environment;
- English and Spanish interface text.

### Development commands

Load a save, then use the SMAPI console:

- `mn addhere <name>` — create a non-physical test destination using automatic region classification;
- `mn addhere <name> <category>` — create a non-physical test destination with a manual category override;
- `mn place <name>` — enter physical placement mode using automatic region classification;
- `mn place <name> <category>` — enter physical placement mode with a manual category override;
- `mn list` — list saved stations including direction, track length, and reversible cleared-object count;
- `mn goto <name-or-id>` — warp to a station;
- `mn remove <name-or-id>` — delete a station and restore its reversible cleared environment.

### Station placement controls

While placing or moving a physical station:

- left click / controller A: place or confirm;
- `R` / controller X: rotate clockwise;
- `Q` / controller LB: reduce the number of intermediate track sections;
- `E` / controller RB: increase the number of intermediate track sections;
- `T`: toggle tracks;
- `H`: toggle the mine/tunnel entrance;
- right click / Escape / controller B: cancel.

Track length ranges from **0 to 8**. It represents the number of complete one-tile rail sections between the mine entrance and the minecart.

The intended composition is:

`tunnel -> N rail tiles -> 1x1 minecart -> clear arrival tile`

The blue preview outlines the station construction corridor. This area may overlap ordinary map structure and world geometry. The green tile immediately beyond the cart is the arrival/exit tile and is the only environmental tile which must remain genuinely clear and walkable.

The cleanup pass deliberately avoids destructive handling of complex objects. It automatically removes and records only simple objects the game identifies as spawned forage or litter/debris. Those objects are restored when the station is moved or removed. If their original tile has since become occupied, restoration is blocked instead of overwriting the new object.

Stations created in earlier alphas remain compatible. Their saved anchor is reinterpreted using the new one-tile-wide geometry; no station needs to be recreated just to gain the smaller footprint.

### Using the network

To use a placed minecart, stand within interaction range and either click over its one-tile cart surface or use the game's configured action button. Custom stations join the game's `Default` minecart network and are grouped with available destinations by region/category.

Controller controls in the unified network menu:

- D-pad / left stick up-down: move selection;
- A: activate the selected category, destination, or Edit station button;
- B: close the menu;
- D-pad / left stick left-right on a category: collapse or expand it;
- LB / RB: move several rows at once through long destination lists.

When the network menu is opened from a custom physical minecart, use **Edit station** to rename it, set a manual category, enable/disable automatic categorization, move it, or delete it. Moving a station also lets you change its orientation and track length.

### Third-party minecart networks

Minecart Network recognizes named networks in `Data/Minecarts`, not only the vanilla `Default` network. If another mod opens an unlocked network with no currently available paid destinations, Minecart Network replaces that menu with the same collapsible/controller-friendly UI while keeping the destinations isolated to that network.

If a third-party network exposes an available destination with a price, Minecart Network deliberately does **not** replace its menu. This preserves the other mod's payment/ticket behavior instead of providing a free warp.

### Visual asset pipeline

The final art contract is now based on one-tile station pieces instead of the old two-tile cart. See `assets/README.md` for the current source-size targets.

The procedural fallback already follows the desired visual composition: compact mine entrance, repeated one-tile rails, and a compact one-tile cart sitting on those rails.

## Next milestone

- validate the alpha.30 rail rendering while moving the camera in-game;
- define and integrate final directional pixel-art frames for cart, track section, and mine entrance;
- add travel animation, sounds, and effects;
- expand compatibility rules for unusual third-party network metadata/payment systems;
- later expand multiplayer synchronization and GMCM/configuration support.
