# Sprite layout

Current station art uses the PolyCarts-derived PNG assets supplied in `assets/`:

- `minecart.png`: 4 horizontal frames in order up, right, down, left; each frame is 32x32 source pixels (128x32 atlas total).
- `tracks.png`: vertical then horizontal; each frame is 16x16 source pixels (32x16 atlas total).
- `mine_entrance.png`: 4 horizontal frames in order up, right, down, left; each frame is 48x48 source pixels (192x48 atlas total).

World rendering remains independent from the logical station footprint and uses integer pixel-art scaling:

- minecart: 64x64 frame for Miner/Rustic (x2); 96x96 or 128x128 padded frame for compact styles (x3/x4), with visible size measured across all directions;
- tracks: 64x64 world pixels per segment (16 -> 64, x4);
- entrance: 96x96 world pixels (48 -> 96, x2), with visual overhang allowed.

The minecart still occupies exactly one logical tile, and the interaction area, placement geometry, travel data and save format are unchanged. Procedural drawing remains fallback-only if an asset is missing.

The renderer aligns rails directly to the map grid, anchors the visible artwork rather than transparent frame padding, and uses the same geometry for preview and placed stations. The cart is drawn only once per pass.

Cart sizing is determined per style from visible atlas content, with an integer scale held constant across directions. Cart ground anchors sit above the tile bottom to meet the rail bed. The saved tile, construction corridor and collision remain unchanged.
