# Design review

The checklist from section 2.12 of `docs/plan_web_mobile_client_2026-12-21.md`. The lint
(`npm run design:lint`) covers the mechanical rules. A person has to answer the rest, and
sign before phase 2 is called done and before a release.

## Sign-off

| Screen | Theme | Reviewer | Date | Result |
|--------|-------|----------|------|--------|
| Landing, desktop | Daylight | Mats | 2027-01-02 | Approved |
| Landing, desktop | Dusk | Mats | 2027-01-02 | Approved |
| Landing, mobile | Daylight | Mats | 2027-01-02 | Approved |
| Landing, mobile | Dusk | Mats | 2027-01-02 | Approved |
| Play, desktop | Daylight | Mats | 2027-01-02 | Approved |
| Play, desktop | Dusk | Mats | 2027-01-02 | Approved |
| Play, mobile | Daylight | Mats | 2027-01-02 | Approved |
| Play, mobile | Dusk | Mats | 2027-01-02 | Approved |
| Play, any size | High contrast | Mats | 2027-01-02 | Approved |
| Play with scene, desktop | Dark Blue | Mats | 2027-01-02 | Approved |
| Play with scene, mobile | Dark Blue | Mats | 2027-01-02 | Approved |
| Change appearance, desktop | Dark Blue | Mats | 2027-01-02 | Approved |
| Change appearance, mobile | Dark Blue | Mats | 2027-01-02 | Approved |

The play screen was rebuilt after the mockup on 2026-12-26 (three columns, scene, title and menu
bar; the interface was Swedish until 2026-12-27 and is English since). Dark Blue is the default theme and has a written exception from the rule
against a dark dashboard (G5.19 in `docs/plan_graphical_client_2026-12-23.md`).

Since 2026-12-28 an outdoor scene draws rain and fog; `/design/scene` has a Weather control to look at
them. They move, and stand still with reduced motion. Include them when the scene screens are reviewed.

Since 2026-12-30 walls, furniture and people are painted, and players choose their looks in a box of
its own (Actions, "Change appearance"; it also opens for a new player). `/design/figures` shows every body, face
and garment. The room to hold against the mockup is the library: go northeast from the village square.

Since 2026-12-31 a click on the ground opens a menu (**Walk here**, **Sit down**), and people can sit on the ground.
Since 2027-01-01 people bend as they walk and sit down, firelight reaches further and thins out without an edge, and the
furniture has the same perspective as the rooms. Include these when the scene screens are reviewed.

## Questions for every screen

1. Could the screen belong to any generic AI-generated game site?
2. Does it use a standard AI typeface, an AI palette or a recurring layout?
3. Does the text say something that can only be said about JitRealm and Millbrook?

If 1 or 2 is yes, or 3 is no, redo it.

## Checklist

- [ ] No cream background with high-contrast serif and terracotta accent, no near-black with one neon accent, no hairline broadsheet layout.
- [ ] No gradients, glass, glow, heavy shadows, large rounded cards or pill shapes everywhere.
- [ ] No hero badge, feature grid, invented figures, testimonials or logos.
- [ ] No decorative illustrations, stock photos or ornamental dividers.
- [ ] No scroll reveal, parallax, looping or pulsing animation.
- [ ] No emoji as icons, no mixed icon styles.
- [ ] Only Bricolage Grotesque, Public Sans and IBM Plex Mono.
- [ ] Components and tokens have functional names.
- [ ] Copy: no em dashes, exclamation marks or ellipses in status or error text; no buzzwords.
- [ ] Labels are plain. Errors say what happened and what to do. One word per action.
- [ ] Read aloud: it sounds like a person who knows the game.
- [ ] Keyboard: every action reachable, focus always visible.
- [ ] Contrast checked in Daylight, Dusk and High contrast.

## Notes

The three typefaces are installed from Fontsource and served from this server (Latin and
Latin Extended). Text outside those ranges falls back to system fonts.
