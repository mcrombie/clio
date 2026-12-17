# Adviser expression atlases: Tavo and Lian

Generated with the built-in image_gen tool on 2026-09-14. Existing adviser portraits were inspected with view_image before generation. No CLI fallback or synthetic image postprocessing was used.

Each image is an equal-cell 3 by 3 square atlas with this row-major order: Welcoming, Serious, Concerned, Alarmed, Pleased, Curious, Skeptical, Resolute, Grieving. Requested size 3072 square; tool returned 1254 square (418 pixels per cell). Runtime should crop by exact thirds of actual dimensions. Original generated outputs remain in the Codex generated_images folder.

Visual inspection: both atlases preserve original identity, hair, garments and graphite/sepia drawing style. All nine cells are complete and aligned; no text, borders or gridlines. Welcoming and pleased are differentiated by degree of smile; concerned/alarmed/grieving are distinctly legible. Tavo remains firm and Lian gentler. No regeneration was needed.

## tavo

Reference: `src/Clio.Desktop/Assets/Advisers/tavo.png`

Project atlas: `src/Clio.Desktop/Assets/Advisers/Expressions/tavo.png`

Generated source: `C:\Users\Michael\.codex\generated_images\01a0a19f-0151-7023-ad93-2d0b06efa5b6\exec-fc705537-a5e8-4fdb-a69e-3614ffbfbe2d.png`

Prompt:

```text
Use case: identity-preserve.
Asset type: ONE production game character-expression sprite atlas, a square bitmap, requested 3072x3072 pixels. This is the finished asset itself, NOT a UI mockup.
Input image: provided adviser portrait is the identity/style reference and edit target. Preserve this exact person's facial anatomy, age, hair, facial hair, clothing and graphite drawing style. Make nine expressions of this ONE SAME PERSON.
Subject: Tavo, the sturdy military adviser in the reference: rugged middle-aged man, dark hair tied back, beard, thick brows, strong facial structure, simple rough woven wrap. His expressive baseline is firm but humane. Keep his reference three-quarter head angle.

Composition: exactly THREE equal-width columns and THREE equal-height rows. Nine equal square cells. Cells fill the canvas with no outer border, no gridlines and no visible separating frames. Each complete head-and-shoulders bust is centered in its own cell with consistent scale, eye line, pose and framing matching the reference; leave 8% empty paper margin within each cell so no hair or clothing touches a cell boundary. The game crops precisely at one-third and two-thirds of both canvas dimensions. Keep artwork entirely inside each square. Paper background uniform pale aged cream, subtle fiber and very soft natural mottling. Fine lively graphite/sepia pencil and delicate cross-hatching. Realistic expressive anatomy, sketch on paper, no photographic color, no digital painting gloss. Faces recognizable and expressions legible when each cell is reduced to 100px.
Exact ROW-MAJOR emotion order (do not render these words):
TOP LEFT: Welcoming—warm sincere reassurance, softened brows, small comforting smile, open attentive gaze.
TOP CENTER: Serious—sober attentive teaching, level steady eyes, composed firm closed mouth, thoughtful brow.
TOP RIGHT: Concerned—empathetic worry, raised inner brows, slightly drawn mouth, concerned eyes.
MIDDLE LEFT: Alarmed—urgent warning, widened alert eyes and lifted tense eyebrows, lips parted slightly, restrained realistic alarm.
MIDDLE CENTER: Pleased—earned quiet joy, unmistakable gentle smile with lifted cheeks and softened eyes, calmer than alarm.
MIDDLE RIGHT: Curious—bright interested attention, one slightly lifted eyebrow, subtle head tilt, engaged eyes and relaxed lips.
BOTTOM LEFT: Skeptical—clear doubt and mild disapproval, one eyebrow lifted, narrowed assessing gaze and asymmetric compressed mouth.
BOTTOM CENTER: Resolute—determined resolve, firm jaw, lowered focused brow, composed purposeful expression.
BOTTOM RIGHT: Grieving—restrained sorrow, lowered gaze, inner brows lifted, mouth turned down gently, no theatrical sobbing.
No labels, text, numbers, watermark, captions, UI, icons, props, frames, gridlines, extra characters or modern objects. Never change the person's identity between cells. Preserve natural hand-drawn imperfections.
```

## lian

Reference: `src/Clio.Desktop/Assets/Advisers/lian.png`

Project atlas: `src/Clio.Desktop/Assets/Advisers/Expressions/lian.png`

Generated source: `C:\Users\Michael\.codex\generated_images\01a0a19f-0151-7023-ad93-2d0b06efa5b6\exec-26785e9f-109c-4596-a950-b3fe97200b30.png`

Prompt:

```text
Use case: identity-preserve.
Asset type: ONE production game character-expression sprite atlas, a square bitmap, requested 3072x3072 pixels. This is the finished asset itself, NOT a UI mockup.
Input image: provided adviser portrait is the identity/style reference and edit target. Preserve this exact person's facial anatomy, age, hair, facial hair, clothing and graphite drawing style. Make nine expressions of this ONE SAME PERSON.
Subject: Lian, the Peace Speaker in the reference: middle-aged man with loose wavy medium-length hair, short beard and mustache, gentle socially attentive eyes, simple draped woven robe and small necklace. His expressive baseline is empathetic and observant. Keep his reference near-frontal head angle.

Composition: exactly THREE equal-width columns and THREE equal-height rows. Nine equal square cells. Cells fill the canvas with no outer border, no gridlines and no visible separating frames. Each complete head-and-shoulders bust is centered in its own cell with consistent scale, eye line, pose and framing matching the reference; leave 8% empty paper margin within each cell so no hair or clothing touches a cell boundary. The game crops precisely at one-third and two-thirds of both canvas dimensions. Keep artwork entirely inside each square. Paper background uniform pale aged cream, subtle fiber and very soft natural mottling. Fine lively graphite/sepia pencil and delicate cross-hatching. Realistic expressive anatomy, sketch on paper, no photographic color, no digital painting gloss. Faces recognizable and expressions legible when each cell is reduced to 100px.
Exact ROW-MAJOR emotion order (do not render these words):
TOP LEFT: Welcoming—warm sincere reassurance, softened brows, small comforting smile, open attentive gaze.
TOP CENTER: Serious—sober attentive teaching, level steady eyes, composed firm closed mouth, thoughtful brow.
TOP RIGHT: Concerned—empathetic worry, raised inner brows, slightly drawn mouth, concerned eyes.
MIDDLE LEFT: Alarmed—urgent warning, widened alert eyes and lifted tense eyebrows, lips parted slightly, restrained realistic alarm.
MIDDLE CENTER: Pleased—earned quiet joy, unmistakable gentle smile with lifted cheeks and softened eyes, calmer than alarm.
MIDDLE RIGHT: Curious—bright interested attention, one slightly lifted eyebrow, subtle head tilt, engaged eyes and relaxed lips.
BOTTOM LEFT: Skeptical—clear doubt and mild disapproval, one eyebrow lifted, narrowed assessing gaze and asymmetric compressed mouth.
BOTTOM CENTER: Resolute—determined resolve, firm jaw, lowered focused brow, composed purposeful expression.
BOTTOM RIGHT: Grieving—restrained sorrow, lowered gaze, inner brows lifted, mouth turned down gently, no theatrical sobbing.
No labels, text, numbers, watermark, captions, UI, icons, props, frames, gridlines, extra characters or modern objects. Never change the person's identity between cells. Preserve natural hand-drawn imperfections.
```

