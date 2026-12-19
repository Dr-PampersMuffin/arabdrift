# Q8 Drift (تقحيص) — handoff for the next developer or AI

Owner and product lead: Dr Z (Embur). Everything below describes the state of branch `handling-v101` of
`github.com/Dr-PampersMuffin/arabdrift` on 19 Dec 2026, latest TestFlight build 40 (version 1.1).

## 1. What the game is

An iOS action-adventure driving game set across the Gulf and Levant: drifting, racing, chases, stakeouts and
shootouts. It is Arabic first (right to left), landscape only. The campaign is **3 chapters and 36 stages**, all in one build.
The design source of truth is Dr Z's **production bible** (a Claude doc:
https://claude.ai/artifact/8yqE9ZVyMsdgXASvhbtN4e). It defines the cast, the five cars, the story, the 36 stages
(each with a verb and a car), the mechanics, the 93-cue audio register and the tandem scoring.

Hard rules from Dr Z (keep all of them):
- **It must look genuine, not AI-generated.** In-world textures come from real photos (CC0 Poly Haven scans,
  fetched in CI) or from Dr Z's own material.
- **Fictional names only**, first names only. No real people, brands, logos or car names.
- **No harm to animals.** Hunting was removed; wildlife is camera-only.
- **Audio and art only if Dr Z owns or licenses them.** Never copy another game's assets, names, code or tracks.
  Copying game *design* is fine. Never clone voices.
- **Surgical code changes only**: never rewrite a whole existing file. New files are fine.
- **TestFlight builds only when Dr Z says go.**
- **Never print or commit secrets.**

### Cars (game id → bible name → inspired by)

| Name | Inspired by | Game id | Engine set |
|---|---|---|---|
| Sahm GT 77 | Skyline | `abusitta` | `q8_sahm` |
| Jamuh 79 | Mustang | `faris` | `q8_jamuh` |
| Zafir 280 | Datsun Z | `ghazal` | `q8_zafir` |
| Barq 80 | Supra | `shaheen` | `q8_barq` |
| Dhib 40 | FJ40 (uses the pickup body) | `wanait` | `q8_dhib` |

### Cast

| Name | Role |
|---|---|
| دلال Dalal | mentor |
| بو نبيل Bu Nabeel | fabricator |
| مثيب Mutheeb | rival |
| شيخة Shaikha | expedition lead |
| حمد Hamad | tech specialist |
| ريتا Rita | Lebanese driver |
| جاد Jad | betrayer |
| لطيفة Latifa | judge |
| الصقّار | the boss (a title, not a name) |
| المحقق | the detective |

## 2. Tech stack and build

- **Engine:** Unity **6000.0.62f1**, URP, C#. The project lives in `client/`, and all game code is in
  `client/Assets/DriftKuwait/Scripts` (one asmdef).
- **No local Unity.** All compiling happens in GitHub Actions.
  - `python3 tools/ci/check_scripts.py` is a syntax-only check (tree-sitter). It does not catch type errors.
- **TestFlight:** run `gh workflow run ios.yml -R Dr-PampersMuffin/arabdrift --ref handling-v101 -f upload=true -f version=1.1`.
  - Unity exports an Xcode project on Linux, then a macOS runner archives and uploads it.
  - The build number equals the workflow run number.
- **Preview CI** (`preview.yml`) plays the real game in Unity play mode on Linux and saves screenshots plus a log
  report to the `ci-reports` branch (`latest-preview.txt`, `previews/run-N/*.jpg` and `playmode.log.gz`).
  - **To trigger it:** commit an empty or flag file, force-push the branch to `run/preview-<anything>`, then reset the
    local commit. Different `run/preview-*` branches run in parallel.
  - **Flag files:**
    - `ci/m1_only`: feel tests only.
    - `ci/stages_only` containing `tour A B`: the campaign tour for stages A to B. It walks every phase and shoots
      the start, every phase and the results card.
    - `ci/stages_only` containing `perf`: a per-part frame-time probe.
  - **Runtime:** about 25 to 45 minutes of setup, then about 3 minutes per stage.
  - **Known CI-only cost:** the first use of a new shader variant on the software GPU can stall for tens of
    minutes. Phones are unaffected because shaders are compiled at build time.
- **Secrets** (GitHub Actions): `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `APPLE_TEAM_ID`, `APPSTORE_P8`,
  `APPSTORE_KEY_ID`, `APPSTORE_ISSUER_ID`. Locally, API keys for ElevenLabs, OpenAI, Tripo and App Store Connect sit in an env file
  outside the repo. Never commit them.
- **Commit trailers used on this repo:** `Co-Authored-By:` and `Claude-Session:` lines.

## 3. Code map (the campaign, all in `Scripts/Campaign/`)

| File | What it does |
|---|---|
| `Campaign.cs` | All 36 stages as data: chapter, Arabic title/place/verb/how-to, car, weather, music, phase list, before/after story beats, purse. Also progress (stars, unlocks, ending) and the cast names and portraits. |
| `StagePack.cs` | Loads a stage pack (`Resources/DriftKuwait/Stages/sNN.json`, `sNN_h.bytes`, `sNN_splat.png`): road centre line, lookups (`Locate`, `Project`, `PointAt`, `DirAt`), props, water level. |
| `StageWorld.cs` (+ `.Lamps.cs`) | Builds a stage at the origin and hides the Salwa free-roam world. Builds the hidden Unity terrain (collider and heights only), ground meshes, skirt, road ribbon (with collider and surface), props, floodlights, water, edge walls, and at night the street lamps and reflector posts. Also `PutOnRoad`, `GroundY`. |
| `StageGround.cs` | The visible ground: Lit meshes from the heightmap, with one colour map baked from the four ground layers plus the dominant layer's photo grain as a detail map. It replaced URP Terrain/Lit, which stalled CI for hours. |
| `PropKit.cs` | Procedural buildings and set pieces merged per material (towers, villas, medina, mud-brick, harbour, grandstands with crowd cut-outs, tents, cedars, palms, floodlight masts), plus one merged MeshCollider. |
| `StageRunner.cs` | Runs a stage: story, mission card, countdown, starts the engine, runs each phase, then results. Also tracks distance and lap, fords and sea, the road guide arrow, the wrong-way and off-road warnings and reset. `StageRunner.SkipPhase` is used by the tour. |
| `StagePhase.cs` | The base class for all phases plus the factory `Make(spec)`. |
| `Phases.Action.cs` | Stakeout, Shootout, Ghost Mode, Heist. |
| `Phases.Drive.cs` | Escape, Race, Interception (Focus slow-motion), Slam, TimeTrial (service bay), Gates, Convoy. Chasers start 90 m back with a 4 s head start. |
| `Phases.Explore.cs` | Navigation (roadbook waypoints, heritage speed zones, fords), Rescue, Photo. |
| `Phases.Show.cs` | DriftBattle, Tandem (two judged passes out of 100: line 30, angle 20, proximity 20, speed 10, control 15, style 5; pink slip and duel), Choice (the ending, then credits). |
| `StageAI.cs` | Road-following AI cars: race, chase, convoy, follow, lead. |
| `StageActors.cs` | Gunmen, helicopter, beacons and gates. |
| `ActionPad.cs` | The action-button overlay and tap layer. |
| `CampaignUI.cs` | Stage select (3 chapter tabs, 12 cards each), mission card, results card, credits. |

Elsewhere:
- **`Core/GameFlow.cs`, `Core/GameFlow.Stage.cs`:** menus, Play goes to the stage select, `StartStage(n)`.
- **`Audio/EngineAudio*.cs`:** the recorded engines, with five loops per car crossfaded by RPM and per-car pitch gamma.
- **`UI/UIKit.cs` (`Sfx`):** sound keys. `"Q8/<cue>"` loads Dr Z's cues.
- **`Camera/DriftCamera.cs`:** the chase camera, with obstacle and car avoidance.
- **`Tests/PreviewCapture.cs`, `Tests/StageCapture.cs`:** the CI play-mode tests.

## 4. Content and where it comes from

- **Stage packs (36):**
  - **Source:** Dr Z supplied each stage's json, heightmap, splatmap, GLB blockout and layout.
  - **Packing:** `tools/stages/pack_stages.py` packs them. It smooths the heightmap (sigma 4) and carves the road into it.
  - **Pairing:** `tools/stages/stage_pairs.json` maps each stage to its heightmap.
- **Audio:**
  - **Bible cues:** `Resources/DriftKuwait/Audio/Q8/` holds 175 cues from Dr Z (M music, C car, D damage, A action, V vehicles, W world, U UI). Import them with `tools/audio/import_q8_audio.py`.
  - **Engines:** C01 to C05 were rebuilt on 19 Dec from Dr Z's own exhaust recording compilation by
    `tools/audio/build_engines.py` (uses `engine_track.py`):

    | Car | Source clip in the compilation |
    |---|---|
    | Sahm | 201.2–212.7 s |
    | Jamuh | 361.7–375.2 s |
    | Zafir | 136.2–149.0 s |
    | Barq | 351.2–361.7 s |
    | Dhib | 253.7–267.7 s |

    The idle loops are real recording. The mid and high loops are grown from grains of his revs. Pitch gammas are
    printed by the tool and set in `EngineAudio.Recorded.cs`.
- **Textures:** `tools/art/fetch_cc0.py` downloads Poly Haven CC0 scans in CI, including terrain layers `ter_<Layer>`.
- **Story panels:** `Resources/DriftKuwait/Story/story_*.jpg`. Story scenes are written (subtitled), not voiced.

## 5. Status

**Done and verified in CI (build 40):**
- All 36 stages load and run their first phase with zero errors.
- The stage select and results card work.

**Fixed after Dr Z's device recording (19 Dec), committed but not yet built:**
1. **Engine in the story intro:** the engine was revving under the intro; it now stays muted until the start line.
2. **Camera inside cars:** the camera could end up inside other cars, which looked like driving through walls and the floor. It now avoids them.
3. **Chasers:** they caught the player within seconds of the escape starting. They now start 90 m back with a 4 s head start, and a bust needs 3 s boxed in.
4. **Night readability:** night stages were too dark to read. They now get street lamps with real light, reflector posts on both edges and brighter ground.
5. **Guide arrow:** there was no guide. A road arrow now shows in every driving phase, with wrong-way and off-road warnings and a reset after 5 s.
6. **Engine sounds:** rebuilt from Dr Z's recordings (see section 4).

**Next steps, in order:**
1. **Full tour:** run the campaign tour for all stages and every phase (`tour 1 12`, `tour 13 24`, `tour 25 36` in parallel).
   Fix anything it logs, and review the shots against the bible.
2. **Device check:** after Dr Z says go, TestFlight build 41. Ask him for a screen recording of play to find glitches.

**Lessons learned (avoid repeating):**
- Type every C# float literal with `f`, for example `Chance(0.3f)`.
- Unity's fake null breaks `??` and `?.` on components.
- Tests need `using NUnit.Framework;` for `[Timeout]`.
- All cars sit on layer 2 (Ignore Raycast), so raycasts with the default mask miss other cars.
- Never use URP Terrain/Lit.
- Keep the engine muted until the stage starts.
- Chasers must never spawn on top of the player.
