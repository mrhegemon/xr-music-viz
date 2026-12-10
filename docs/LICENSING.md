# Licensing

Status as of 2026-12-08. The repository is private.

The 2026-11-26 decision in `PLAN.md` (D11) and `NOTES.md`, to license the demo music under PolyForm Noncommercial 1.0.0, is superseded by the 2026-12-03 request below. Nothing has replaced it with a decision that fits the tags in the files.

| Material | Licence | Notes |
|---|---|---|
| Project code (`Assets/XrMusicViz`, editor tooling, tests) | Not chosen yet | Decide before any public release. Open question. |
| Project documentation (`docs/`, `README.md`) | Not chosen yet | Follows the code decision unless decided otherwise. |
| Sample music (`Assets/XrMusicViz/Audio/*.mp3`) | See the track table | Owner asked on 2026-12-03 to ship the seven files as CC0 sample music. The copyright tag inside each file is recorded below and was not rewritten. |
| Reference projects | Each project's own licence | Ideas only. No code is copied. See [REFERENCES.md](REFERENCES.md). |
| Unity Asset Store packages | Unity Asset Store EULA | Not included in the repository. |
| Unity packages | Each package's own terms | Resolved from `Packages/manifest.json`. |

## About PolyForm Noncommercial 1.0.0

Kept for the record. The 2026-11-26 decision to use this licence for the demo music is superseded (see the top of this page), and the code licence is still not chosen, so it applies to nothing in this repository today.

It allows copying, modification and use for noncommercial purposes. It does not allow commercial use. It is not an open-source licence. Read the licence text before relying on it.

## Bundled tracks

Seven sample tracks live in `Assets/XrMusicViz/Audio` and are assigned on `Main.unity`, in this order, so a player build includes them and the app starts on the first clip. `[S]` / Source still cycles Microphone, Demo, Loopback, then these clips.

The owner described the set as CC0 on 2026-12-03. None of the seven ID3 copyright tags says CC0: two are all-rights-reserved, three are CC BY, one is CC BY-SA and one is CC BY-NC-SA. Those tags were left as they arrived. This project does not relicense the recordings.

Every build contains all seven tracks (about 57 MB in the desktop player), and the MP3 files are committed to the repository, so a public repository would publish them too. The files carry no source link, and nothing in this repository records who holds the rights to each recording or what would let a build be shared (written permission for the two all-rights-reserved tracks, credit lines for the five Creative Commons tracks, or replacement tracks). The on-screen controls on desktop and phone show each track's title and artist in the source list. The headset panel shows only the file name. There is no credits screen or licence text.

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
