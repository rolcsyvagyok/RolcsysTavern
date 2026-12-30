# Notes for working on Bob's Grotto

Read `DEVELOPMENT.md` first: architecture, patterns, build check and release steps. It points to `docs/` for
game tags/simulator details and cloud sessions; read those only when the task needs them.

## Before every release
1. Refresh the default comps list (`DefaultList` in `src/Modules/ManualComps.cs`) - but only if it was last
   checked more than 3 days ago (the "as of" date in its `# Source:` line, or the date of
   `C:\RolcsysTavern\comps-latest.txt` if that is newer). Checked within 3 days: skip this step.
   - Take the newest list from `C:\RolcsysTavern\comps-latest.txt` on the owner's PC (written by the weekly
     scheduled "comps update" task), or read https://hsreplay.net/battlegrounds/comps/ again (all comps of every tier,
     core cards and add-on cards of each comp page).
   - Check every card name against the Battlegrounds card list.
   - If the list changed: move the old `DefaultList` text into `PreviousDefaults` (so untouched lists upgrade),
     update the "as of" date in the `# Source:` line, and add a line to `CHANGELOG.md`.
2. Only release when the owner says "release".
