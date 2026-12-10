# Licensing

Status as of 2026-12-09. The repository is private. The app code is PolyForm Noncommercial 1.0.0. The text is [LICENSE](../LICENSE) at the repo root, copied from [polyformproject.org](https://polyformproject.org/licenses/noncommercial/1.0.0.txt).

The 2026-11-26 decision in `PLAN.md` (D11) and `NOTES.md` was to license the demo music under PolyForm Noncommercial 1.0.0. That does not apply to the recordings. The 2026-12-03 request to treat them as CC0 was not applied. The ID3 tags were left as they arrived.

| Material | Licence | Notes |
|---|---|---|
| Project code (`Assets/XrMusicViz`, editor tooling, tests) | PolyForm Noncommercial 1.0.0 | [LICENSE](../LICENSE). Noncommercial use only. Not an open-source licence. |
| Project documentation (`docs/`, `README.md`) | PolyForm Noncommercial 1.0.0 | Same terms as the app code. |
| Sample music (`Assets/XrMusicViz/Audio/*.mp3`) | See the track table | Not relicensed. Not PolyForm. Not CC0. Kept for local and development builds. A store or release player build does not package them. The ID3 copyright tags were not rewritten. |
| Reference projects | Each project's own licence | Ideas only. No code is copied. See [REFERENCES.md](REFERENCES.md). |
| Unity Asset Store packages | Unity Asset Store EULA | Not included in the repository. |
| Unity packages | Each package's own terms | Resolved from `Packages/manifest.json`. |

## About PolyForm Noncommercial 1.0.0

The app code and these docs use it. It allows copying, modification and use for noncommercial purposes. It does not allow commercial use. It is not an open-source licence. The sample recordings are not under it. Read [LICENSE](../LICENSE) before relying on it.

## Bundled tracks

Seven sample tracks live in `Assets/XrMusicViz/Audio` and are assigned on `Main.unity`, in this order, for the editor and for development player builds. `[S]` / Source cycles Microphone, Demo, Loopback, then these clips when the clips are loaded. Those builds start on the first clip.

A store or release player build does not package them. Pass `-development 0` or `-storeBuild 1` to any batch build entry point (Quest, phone AR, Android XR, Pico, iOS, visionOS, desktop, macOS simulator). The store flag wins if both are set. Editor menu builds stay development builds and still include the tracks.

Immediately before `BuildPipeline.BuildPlayer`, `StoreTrackExclusion` rewrites `Assets/Scenes/Main.unity` so `demoClips` is empty and `loadStreamingAssetsClips` is off, and it moves any `.mp3`, `.wav`, or `.ogg` out of `Assets/StreamingAssets/Audio` for the duration of the build. Unity packages an AudioClip only when a scene in the build references it, and it packages the StreamingAssets folder wholesale. With the references cleared and that folder empty of these files, the player contains the demo signal and the microphone, not the seven tracks. The scene file and any moved files are restored after the build. The MP3s stay in `Assets/XrMusicViz/Audio`. ID3 tags are not modified.

The owner described the set as CC0 on 2026-12-03. None of the seven ID3 copyright tags says CC0: two are all-rights-reserved, three are CC BY, one is CC BY-SA and one is CC BY-NC-SA. Those tags were left as they arrived. This project does not relicense the recordings. The MP3 files are committed to the repository, so a public repository would publish them too. The files carry no source link, and nothing in this repository records who holds the rights to each recording or what would let a development build be shared (written permission for the two all-rights-reserved tracks, credit lines for the five Creative Commons tracks, or replacement tracks). The on-screen controls on desktop and phone show each track's title and artist in the source list. The headset panel shows only the file name. There is no credits screen or licence text.

The first track, Dopamine, is one of the two all-rights-reserved tracks. It plays on a first run and on every headset run, because a headset never restores a saved source.

Three files carry promotional text in their ID3 title: Fading Horizon ("No Copyright Music/Free Download"), Sunfade ("Free Download") and Teddy Bear ("Royalty Free Music / Free Download"). Those phrases are not licences. The copyright tags in the same files say cc-by-nc-sa, cc-by and cc-by. The tags are bare slugs with no licence version or source URL, so a credit line cannot link to the exact licence or the original page. Whether credit lines are enough for the Creative Commons tracks needs a legal read; the files do not settle it. The app shows the cleaned titles from `DemoTracks.cs`.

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
