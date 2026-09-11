# Studio SFX Shelf concept

## Collection rule

- The row directly below released records is the owned-SFX collection row.
- Every purchased one-shot SFX adds one compact sample cartridge.
- Cartridges share one worn black-purple shell; the illuminated pictogram is
  the primary identifier at in-game scale.
- Overflow can page using the existing shelf arrows instead of changing the
  shelf geometry.

## Icon atlas order

Each atlas is a 3 × 2 grid. Read left-to-right, then top-to-bottom. The final
cell is intentionally empty.

### `sfx-icon-atlas-01-vocal-reactions.png`

1. WHAT?! // wet vocal ad-lib
2. OOI // vocal one-shot
3. IKUWAYO // cute vocal one-shot
4. HENTAI // vocal one-shot
5. OKAY // wet vocal ad-lib

### `sfx-icon-atlas-02-vocal-cues.png`

1. SPOKEN JAPANESE 1 // vocal one-shot
2. OVAL WOOH // vocal SFX
3. DAMN // vocal one-shot
4. WHAT THE FUCK // vocal one-shot
5. GAME OVER // arcade voice

### `sfx-icon-atlas-03-arcade-sirens.png`

1. ARCADE GLITCH // notification one-shot
2. HAPPY RETRO ARCADE // 8-bit SFX
3. LIVE ARCADE // synth FX
4. POLICE SIREN PASS-BY // field SFX
5. HYPER COP CAR // siren

### `sfx-icon-atlas-04-creature-action-bass.png`

1. CAT MEOW // animal one-shot
2. ZOMBIE DOGS // monster bark
3. MACHINE GUN // weapon burst
4. FIREWORK ROCKET // explosion SFX
5. RARE 808 // F one-shot

## Generation notes

Generated with the built-in ImageGen workflow. The existing studio background,
collection shelf, and SFX sampler were used as style references. The requested
direction was a growing shelf of purchased sound samples, represented as small
collectible sample cartridges rather than audio processors.

The current atlases are design-review assets. Their visible checker pattern is
part of the generated bitmap, so the approved icons still need final production
cutouts before importing them as Unity sprites.
