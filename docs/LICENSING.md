# Licensing

Status as of 2026-11-26. The repository is private.

| Material | Licence | Notes |
|---|---|---|
| Project code (`Assets/XrMusicViz`, editor tooling, tests) | Not chosen yet | Decide before any public release. Open question. |
| Project documentation (`docs/`, `README.md`) | Not chosen yet | Follows the code decision unless decided otherwise. |
| Sample music (`Assets/XrMusicViz/Audio/*.mp3`) | See the track table | Owner asked on 2026-12-03 to ship the seven files as CC0 sample music. The copyright tag inside each file is recorded below and was not rewritten. |
| Reference projects | Each project's own licence | Ideas only. No code is copied. See [REFERENCES.md](REFERENCES.md). |
| Unity Asset Store packages | Unity Asset Store EULA | Not included in the repository. |
| Unity packages | Each package's own terms | Resolved from `Packages/manifest.json`. |

## About PolyForm Noncommercial 1.0.0

It allows copying, modification and use for noncommercial purposes. It does not allow commercial use. It is not an open-source licence. Read the licence text before relying on it.

## Bundled tracks

Seven sample tracks live in `Assets/XrMusicViz/Audio` and are assigned on `Main.unity`, in this order, so a player build includes them and the app starts on the first clip. `[S]` / Source still cycles Microphone, Demo, Loopback, then these clips.

The owner described the set as CC0 on 2026-12-03. The ID3 copyright tag in the file is not CC0 for every track. Those tags were left as they arrived. This project does not relicense the recordings.

| File | Title | Artist | ID3 copyright tag | Duration |
|---|---|---|---|---|
| `dopamine-by-kv.mp3` | Dopamine | KV (Kévin Allègre) | all-rights-reserved | 1:41 |
| `elevation-by-damtaro.mp3` | Elevation | Damtaro | cc-by-sa | 2:24 |
| `fading-horizon-by-mehul-choudhary.mp3` | Fading Horizon | Mehul Choudhary | cc-by-nc-sa | 2:24 |
| `lose-you-by-hotham.mp3` | Lose You | Hotham | cc-by | 3:28 |
| `sunfade-by-roa-music.mp3` | Sunfade | Roa | cc-by | 2:22 |
| `te-quiero-by-peyruis.mp3` | Te Quiero | Peyruis | all-rights-reserved | 3:22 |
| `teddy-bear-by-sakura-girl.mp3` | Teddy Bear | Sakura Girl | cc-by | 3:33 |

All seven are 44.1 kHz stereo MP3. `XR Music Viz > Apply Project Setup` sets the importer for these seven files to Decompress On Load, ADPCM, preload audio data off, and does not force mono. `ClipWindowReader` reads samples with `AudioClip.GetData`, and Unity reports "Cannot get data on compressed samples" when a clip is still compressed. CC BY and CC BY-SA tracks need the artist credited. CC BY-NC-SA also bars commercial use. The two `all-rights-reserved` tags are not a public licence.
