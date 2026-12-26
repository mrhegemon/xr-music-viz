# Vibe Vision website

The published site is plain HTML, CSS and browser modules in [docs](../../docs). GitHub Pages can serve that folder from a project URL without a build. Keep all internal links relative. No files in the Unity audio directory are needed.

## Preview

From the repository root run `python3 -m http.server 4317 --bind 127.0.0.1 --directory docs`. Open [the homepage](http://127.0.0.1:4317/) or [a specific look](http://127.0.0.1:4317/play.html?scene=mobius&palette=synthwave&feel=calm). A web server is needed for ES module imports.

- `web/scenes.js` defines the 12 IDs and six palettes. `web/showcase.js` assigns the featured looks. `web/flow.js` draws the Mobius particle sheet used both on the homepage and in the player.
- The optional player parameters are `scene` (ID), `palette` (name) and `feel` (calm, normal, live). Valid parameters take precedence over saved settings. They cannot request a microphone, file or radio station.
- `web/library.js` filters the web collection and the native names in `scenes.html`. The tests compare all native names and groups against Unity. The browser version of Mandelbulb is called Mandelbulb Halo.
- The home preview starts silently, pauses outside the viewport and uses a stationary first frame when reduced motion is requested. The sound button enables the existing Arcane Synth.

## Check and regenerate

Use Node 22.15 or newer. With the preview running, open another terminal at the repository root.

```sh
cd tools/web
npm ci
npx playwright install chromium
npm test
npm run capture
```

The tests run offline after installation. They serve the site from a simulated project subdirectory, deny microphone access with a stub and use a silent WAV. They do not contact stations. The capture command needs the preview server. It writes the 12 WebP scene images, the hero fallback and the 1200 × 630 share image. To use a different preview URL, pass it with a trailing slash, e.g. `npm run capture -- http://127.0.0.1:8000/docs/`.

From the repository root, run `python3 tools/media/build_reels.py` with FFmpeg and ffprobe to regenerate the two edits and the video posters. The inputs are existing simulator videos in `docs/media`. The [media notes](../../docs/marketing/LAUNCH.md) list the sources and cuts.

## Manual checks before publishing

Play both films with sound. Verify Escape closes the player and the preview resumes only when enabled. Test portrait touch, keyboard focus, a real microphone grant and revocation, local file drop, radio fallback, and WebXR entry and exit on a compatible device. Confirm that the social preview points to the intended Pages host before publishing to another domain.

For a standalone copy, run `python3 tools/web/package_site.py` from the repository root. Serve the contents of `Builds/Preview/vibe-vision-site.zip` from a static web server. The archive includes the website, its videos and the project and font licenses. The rest of the Unity repository stays out of the archive.
