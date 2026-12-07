# ParityCheck: verifying the C# rider against the HTML prototype

Needs only Node 18+. Run from this folder. The prototype path is `../../../index.html`.

| Command | What it does |
|---|---|
| `node parity.js golden` | Runs the prototype's real sim code with the feedback drivers in `scenarios.js`, records per-step inputs, 10 Hz rows and events into `Assets/AlonRider/Tests/EditMode/Golden/*.json` (read by `RiderParityTests.cs`). |
| `node parity.js check` | Replays those files through `csharp_mirror.js` (JS transcription of `RiderSim.cs`, Part 1 water solver) with the same criteria as the C# test. |
| `PROTO_WATER=1 node parity.js compare` | Same, but with the prototype's own water solver: must be exact (0.000 m). Proves the port logic, not the solver. |
| `node unit_checks.js` | The hand-written scenarios of `RiderSimTests.cs` on the mirror. |
| `node interp_model.js` | Frame-pacing model: fixed step 1/90 + interpolation at 60/90/120/144 Hz, with and without slow motion. |
| `node coverage.js [name]`, `node trace.js name from to every` | Explore what a scenario does in the prototype. |

`proto_harness.js` slices the sim out of index.html and adds logging-only lines (events); behaviour is untouched.
`csharp_mirror.js` must be kept in step with `RiderSim.cs` by hand. Config defaults are parsed from `RiderConfig.cs`.
`parity_paths.png` is the overlay of prototype and port traces.

## Part 3 checks

| Command | What it does |
|---|---|
| `node score_parity.js [fuzz\|sim\|all] [--golden]` | Slices the prototype's real scoring code out of index.html and compares it with `score_mirror.js` (JS transcription of `ScoreSystem.cs` / `Goals.cs`) after every op. `--golden` writes `Tests/EditMode/Golden/score/score_ops.json` for `ScoreTests`. |
| `python3 ui_layout_check.py [--no-plot]` | Mirror of `UiLayout.cs` + `RiderTouchLayout`: overlap, safe-area, thumb-size and card-fit checks on 8 screen sizes; writes `ui_layouts.png`. |

Keep `score_mirror.js` and `ui_layout_check.py` in step with the C# by hand.
