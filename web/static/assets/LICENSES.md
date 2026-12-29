# Licenses for the game art

Created 2026-12-23. Every image under `scene/` is listed here with where it came from. The
source of truth is the `manifest.json` next to the images in each folder (fields `source`,
`tool`, `licence`, `created`, and `seed` or `prompt_file`); `tools/art/check_assets.py`
refuses files without an entry. This file is a summary, written when files are added.

| File | Tool or author | Licence | Date |
|---|---|---|---|
| (none yet) | | | |

## materials/

All pictures under `materials/` (floors, walls, furniture, door and window) are built by
`tools/art/materials/` from pictures generated with Google's Gemini 3 Pro Image through OpenRouter,
2026-12-28 and 29. The wallpapers and the panelling are drawn by `pack.py` itself.

Terms read 2026-12-29:

- [Gemini API Additional Terms](https://ai.google.dev/gemini-api/terms) (effective 2026-03-23): Google
  claims no ownership of generated content, may generate the same or similar content for others, and
  the user is responsible for how it is used.
- [OpenRouter Terms](https://openrouter.ai/terms) (updated 2026-08-31): rights in output follow the terms
  of the model, and the user is responsible for checking it before use.

A picture made by a model from a prompt alone is normally not protected by copyright, so others may be
free to use these pictures whatever the licence of the repository says. The pictures carry Google's
invisible SynthID watermark.

Rules: use only material that may be used commercially; write the licence of the model or the
pack, not just "own work"; do not add files that failed the checker.

## icons/ and figures/

Trial art, 2026-12-29: drawn as SVG by a Claude model (the agent was started with the model `opus`) and
rendered to PNG. The sources and the scripts that build them are in `tools/art/figures/`.
No image-generation service was used.
