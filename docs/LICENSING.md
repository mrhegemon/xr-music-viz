# Licensing and recording inventory

The [project licence](../LICENSE) is PolyForm Noncommercial 1.0.0. It covers the project code and documentation. Unity packages and any external dependencies have their own terms. See [References](REFERENCES.md).

## Current audio sources

All Unity builds start with the procedural Arcane Synth or the listener’s saved Silent choice. Both generate their signal locally. There is no playlist, automatic audio import or recording in the Unity source tree. The gallery uses a generated test signal. The promo renderer exports the synth’s own output. A listener can select an available input or a local file during a session. The project claims no rights to that material.

The [separate Swift visionOS prototype](../visionOS/Phosphor/README.md) documents its one excerpt as audio from the original Vibe Vision Quest promo. It lives outside Unity. Keep the provenance and permission for that score with the release records if distributing the prototype.

## Retired recordings

Seven recordings were removed from the Unity project, scene references and setup tools during phase 2. The rights information below is an inventory of the original ID3 tags. We have no documented grant of CC0 or PolyForm rights to those recordings. Earlier references to both licences in planning notes do not provide such a grant. No tags were changed.

| File | Title | Artist | ID3 copyright tag | Duration |
|---|---|---|---|---|
| `dopamine-by-kv.mp3` | Dopamine | KV (Kévin Allègre) | all-rights-reserved | 1:41 |
| `elevation-by-damtaro.mp3` | Elevation | Damtaro | cc-by-sa | 2:24 |
| `fading-horizon-by-mehul-choudhary.mp3` | Fading Horizon | Mehul Choudhary | cc-by-nc-sa | 2:24 |
| `lose-you-by-hotham.mp3` | Lose You | Hotham | cc-by | 3:28 |
| `sunfade-by-roa-music.mp3` | Sunfade | Roa | cc-by | 2:22 |
| `te-quiero-by-peyruis.mp3` | Te Quiero | Peyruis | all-rights-reserved | 3:22 |
| `teddy-bear-by-sakura-girl.mp3` | Teddy Bear | Sakura Girl | cc-by | 3:33 |

Earlier Git commits and previously shared development builds still contain the recordings. Use a clean source export of the updated tree for distribution. The repository owner should review historical copies and any takedown or history cleanup separately. Do not redistribute those recordings on the basis of this inventory.

Before considering a future recording, obtain and record the original source, copyright holder, exact licence or written grant, permitted distribution and synchronization uses, and any required credits. Revisit the policy and tests in the same review. Local copies belong outside the Unity project.

## Verification

Run `dotnet run --project tools/EngineFreeChecks` from the project root. Its source check rejects audio files, orphaned audio sidecars, known audio headers and legacy scene bindings. Use `-storeBuild 1` or `-development 0` for a release player. Unity also checks the packed asset types and the exported files. Recheck the final package using `dotnet run --project tools/EngineFreeChecks -- --inspect path/to/player.aab`. A separate archive scan cannot see every object inside Unity’s serialized data files. Keep the Unity build report and log with the final scan.

See [build instructions](BUILDING.md) and the [release checklist](store/release.md).
