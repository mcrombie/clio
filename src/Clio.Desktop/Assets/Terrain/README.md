# Clio terrain illustrations — atlas v1

The current build uses the simpler [atlas v2](ATLAS_V2.md). This file records the earlier detailed artwork, retained for reference.

New terrain art generated with the built-in image generation tool on 2026-09-14, inspired by Michael's original notebook sketches. The generated image is copied intact into this project as `atlas-v1.png`; the source drawings are not replaced.

## Original style references

These are original notebook photographs in the sibling Cromblog repository, with corresponding original-stroke-extraction provenance in its doodle archive.

- `typescript/cromblog/art-source/2025-06-2026-01/review/page-092.jpg`: irregular mountain ridges and directional graphite hatching.
- `typescript/cromblog/art-source/2025-06-2026-01/review/page-154.jpg`: asymmetrical evergreen with overlapping pointed boughs.
- `typescript/cromblog/art-source/2025-06-2026-01/review/page-153.jpg`: irregular branching grove.

## Integration

The selected atlas is 1254 × 1254, with sixteen illustrations: four evergreens, four broadleaf trees, four mountain ridges, two low hills and two wetland tufts. It is embedded as `Clio.Terrain.atlas.png`.

The generator's transparency attempts returned RGB checkerboard backgrounds. The final generation instead uses a plain white matte. GDI+ applies a near-white color key at draw time; the generated PNG and cropped sprite pixels remain unchanged. Explicit source guides follow each row's actual gutters. Crops are cached once, keep native aspect ratios, and are disposed with the renderer. Existing procedural art remains the fallback for a missing or invalid atlas.

Placement is intentionally sparse. The existing aged map paper, river clearings, terrain visibility and unit layers remain in use. This is a visual change; simulation randomness and save data are unchanged.

## Prompt sequence

### Initial generation

Use case: stylized-concept.
Asset type: one production-ready transparent terrain sprite atlas for Clio, an ancient map strategy game.
Create NEW, more polished natural terrain illustrations inspired by the user's three original notebook drawings. Input images 1-3 are STYLE REFERENCES ONLY, not edit targets. Image 1 is sideways: borrow only the mountain contours and directional graphite hatching. Image 2 supplies asymmetrical pointed evergreen boughs and a shaded trunk. Image 3 supplies irregular branching trees. Ignore all notebook writing, ruled paper, unrelated characters, photographic lighting, and backgrounds.
Composition: square 2048 x 2048 RGBA image, EXACTLY 4 equal columns and 4 equal rows, containing 16 fully separated sprites. Invisible 512-square cells; each complete object centered in its cell with at least 40 pixels of wholly transparent gutter on EVERY side. No outlines or grid around cells. No object crosses a cell boundary. All sprites upright and viewed at the same slightly elevated oblique angle used in hand-drawn fantasy maps.
Row 1 (top), left to right: four distinct SINGLE evergreen trees, natural fir/pine variants with asymmetrical tiered branches and visible trunks.
Row 2: four distinct SINGLE broadleaf trees, oak, birch, spreading beech, and irregular woodland tree. Visible trunks, angular branches, loose organic crowns; not circular lollipops.
Row 3: four distinct compact mountain ridge silhouettes, each a natural craggy summit with lower shoulders, directional hatch shading, varied profiles. First two pale summits, last two rocky. Each a self-contained relief landmark, not a whole landscape.
Row 4: one softly rounded low hill, one rocky low hill; then one small reed-and-sedge tuft and one cattail-and-rush tuft. Four separate sprites.
Style: refined pencil-and-sepia-ink cartography, lively imperfect hand contours, selective crosshatching that follows the forms, richer structure and beauty than the references while clearly preserving their hand-drawn character. Strong coherent silhouettes readable when sprites become small on a game map. Warm dark brown ink, sparse muted olive and ochre wash inside trees, subtle grey-brown shading inside stone. Mostly drawing, not painting. Small broken grounding strokes beneath objects only; no ground discs or opaque base plates.
Background: GENUINELY TRANSPARENT alpha, including space between trees and branches and around terrain. No white fill behind the sprites, no parchment rectangles, no checkerboard texture baked in. The game supplies its own aged tan paper. Leave unshaded openings truly transparent. Preserve natural soft ink edges.
No words, labels, numbers, UI, paper, borders, clouds, creatures, castles, sparkles, glows, glossy 3D, photorealism, vector clipart, or thick black cartoon outlines. This is a clean reusable atlas of sixteen newly drawn terrain sprites, NOT a picture of a finished map.

### Transparency/layout correction (not selected)

Edit the supplied terrain atlas for game integration. Keep the SAME sixteen terrain subjects and hand-drawn sepia style. CRITICAL: output a true RGBA PNG with actual alpha transparency. REMOVE the grey-and-white checkerboard completely; it is an unwanted painted background, not transparency. The background, including ALL gutters and holes between branches, must have alpha zero. Do not draw any checkerboard or flat background of any color.
Arrange the sprites as an EXACT four by four grid of equal-sized cells in a square canvas. Keep the established order: four conifers, four broadleaf trees, four mountain ridges, two hills then two reed tufts. Shrink each object so that it fits wholly within the CENTRAL 70% of its cell, leaving 15% of the cell dimension as TRANSPARENT padding on every edge. No object may cross a cell boundary. Keep all sixteen objects fully visible and upright. No gridlines or labels.
This is solely a background-transparency and atlas-layout correction. Preserve the rich irregular ink contours, subtle olive/ochre washes, natural forms, and directional hatching. Produce an image asset with real transparent pixels, not a visual representation of transparency.

### Final selected generation

Create a clean game sprite atlas with a SOLID PURE WHITE #FFFFFF background. Use supplied image as terrain illustration style reference, but RECOMPOSE the sheet. Do NOT reproduce its checkerboard. No transparency pattern. No grey squares. Background MUST be uniformly pure white everywhere between objects.
SQUARE image, a precise invisible 4 by 4 grid, 16 separate sprites. Each sprite fits in the central 65% of its equal square cell: HUGE pure-white gutters, at least 17.5% cell dimension blank on all edges. Cells have equal height and width. Every sprite centered vertically and horizontally WITHIN its cell. No touching between rows.
Top row: four different single evergreen trees.
Second row: four different single broadleaf trees.
Third row: four different small mountain ridges.
Bottom row: two low hills, then two reeds/cattail tufts.
Use refined naturalist sepia ink drawing, irregular pencil contours and directional crosshatching, sparse muted olive and ochre wash. Rich form but not huge solid black areas. No white highlights inside subjects; light stone should be pale warm tan, trees olive-brown. All objects stand upright. Transparent space is NOT requested: this sprite atlas deliberately uses plain pure white for the game renderer's color key. No labels, no numbers, no grid lines, no paper texture, no checkerboard. Keep the type and hand-drawn beauty of the reference's terrain, but use small separated objects with equal row spacing and generous white margins.

## Generated source

Built-in output: `exec-4fccf82e-6069-4231-9d43-ae4fb0b5b754.png`, copied without pixel changes to `atlas-v1.png`. No API/CLI generation fallback was used.
