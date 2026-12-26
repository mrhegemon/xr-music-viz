// Vibe Vision Web — Main Controller, UI Bindings, Keyboard Shortcuts & WebXRVR Session
import { VibeAudioEngine, GROOVES, SCALES, PAD_META, RADIO_PRESETS } from './synth.js';
import { VibeSceneRenderer, SCENES, PALETTES } from './scenes.js';
import { bindXrGestures } from './xr-gestures.js';

const FEELS = [
  { name: 'Calm',   gain: 0.55, calm: true },
  { name: 'Normal', gain: 1.00, calm: false },
  { name: 'Live',   gain: 1.45, calm: false },
];

const $ = (id) => document.getElementById(id);

function setButton(id, text, icon) {
  const button = $(id);
  button.querySelector('span').textContent = text;
  if (icon) button.querySelector('use').setAttribute('href', 'assets/icons.svg#' + icon);
}

const canvas = $('stage');
const audio = new VibeAudioEngine();
const renderer = new VibeSceneRenderer(canvas);

const reduceMotion = matchMedia('(prefers-reduced-motion: reduce)');
let feelIndex = reduceMotion.matches ? 0 : 1;
let autoAdvance = false;
let autoTimer = 0;
let harpMode = false;
let activeDrawer = null;
let drawerTrigger = null;
let toastTimer = null;
const drawerButtons = { drawerScenes: 'btnBrowse', drawerSources: 'btnSources', drawerAudio: 'btnAudio' };

function syncHudMetrics() {
  const top = document.querySelector('.hud-top');
  const hud = document.querySelector('.hud-bottom');
  const started = document.body.classList.contains('started');
  const hidden = document.body.classList.contains('ui-hidden');
  // Opacity and pointer-events alone leave hidden controls in the Tab order.
  top.inert = hidden;
  hud.inert = hidden || !started;
  $('btnShowUi').inert = !hidden;
  $('startOverlay').inert = started;
  const topH = Math.ceil(top.getBoundingClientRect().height);
  document.documentElement.style.setProperty('--hud-top-h', `${topH}px`);

  if (hidden || !started) {
    document.documentElement.style.setProperty('--hud-h', '0px');
    return;
  }
  const h = Math.ceil(hud.getBoundingClientRect().height);
  document.documentElement.style.setProperty('--hud-h', `${h}px`);
}

function loadPrefs() {
  $('padDeck').classList.toggle('collapsed', window.innerWidth <= 720 || window.innerHeight <= 660);
  try {
    const saved = JSON.parse(localStorage.getItem('vibevision.web.prefs') || '{}');
    if (typeof saved.scene === 'number' && SCENES[saved.scene]) renderer.sceneIndex = saved.scene;
    if (typeof saved.palette === 'number' && PALETTES[saved.palette]) renderer.paletteIndex = saved.palette;
    if (typeof saved.feel === 'number' && FEELS[saved.feel]) feelIndex = saved.feel;
    if (typeof saved.light === 'boolean') setTheme(saved.light, false);
    if (typeof saved.padsOpen === 'boolean') {
      $('padDeck').classList.toggle('collapsed', !saved.padsOpen);
    }
  } catch {}

  // Links from the gallery take priority over valid saved preferences.
  const params = new URLSearchParams(window.location.search);
  const scene = SCENES.findIndex(sc => sc.id === params.get('scene'));
  const palette = PALETTES.findIndex(p => p.name.toLowerCase() === params.get('palette')?.toLowerCase());
  const feel = FEELS.findIndex(f => f.name.toLowerCase() === params.get('feel')?.toLowerCase());
  if (scene >= 0) renderer.sceneIndex = scene;
  if (palette >= 0) renderer.paletteIndex = palette;
  if (feel >= 0) feelIndex = feel;
  renderer.calmMode = FEELS[feelIndex].calm;
}

function savePrefs() {
  try {
    localStorage.setItem('vibevision.web.prefs', JSON.stringify({
      scene: renderer.sceneIndex,
      palette: renderer.paletteIndex,
      feel: feelIndex,
      light: renderer.lightTheme,
      padsOpen: !$('padDeck').classList.contains('collapsed'),
    }));
  } catch {}
}

function showToast(msg) {
  const t = $('toast');
  t.textContent = msg;
  t.classList.add('show');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => t.classList.remove('show'), 2200);
}

function setTheme(light, persist = true) {
  loop.still = false;
  renderer.lightTheme = !!light;
  document.body.classList.toggle('theme-light', renderer.lightTheme);
  setButton('btnTheme', light ? 'Dark' : 'Light', light ? 'moon' : 'sun');
  $('btnTheme').setAttribute('aria-label', light ? 'Switch to dark mode' : 'Switch to light mode');
  if (persist) savePrefs();
}

function unlockAndStart() {
  audio.ensureContext();
  if (document.body.classList.contains('started')) return;
  document.body.classList.add('started');
  $('startOverlay').classList.add('hidden');
  if (!renderer.calmMode) {
    renderer.emitBurst(renderer.width * 0.5, renderer.height * 0.5, 28, '#ffc46a');
    renderer.emitShockwave(renderer.width * 0.5, renderer.height * 0.5, '#7ee7e0');
  }
  updateHudLabels();
}

function setScene(index, burst = true) {
  renderer.sceneIndex = ((index % SCENES.length) + SCENES.length) % SCENES.length;
  autoTimer = 0;
  if (burst && !renderer.calmMode) {
    renderer.emitBurst(renderer.width * 0.5, renderer.height * 0.46, 18, PALETTES[renderer.paletteIndex].colors[0]);
  }
  updateHudLabels();
  for (const [i, tile] of [...$('sceneGrid').children].entries()) {
    tile.classList.toggle('active', i === renderer.sceneIndex);
    tile.setAttribute('aria-pressed', i === renderer.sceneIndex);
  }
  savePrefs();
  showToast(`${SCENES[renderer.sceneIndex].name} · ${SCENES[renderer.sceneIndex].group}`);
}

function setPalette(index) {
  renderer.paletteIndex = ((index % PALETTES.length) + PALETTES.length) % PALETTES.length;
  updateHudLabels();
  savePrefs();
  showToast(`Palette: ${PALETTES[renderer.paletteIndex].name}`);
}

function setFeel(index) {
  feelIndex = ((index % FEELS.length) + FEELS.length) % FEELS.length;
  renderer.calmMode = FEELS[feelIndex].calm;
  updateHudLabels();
  savePrefs();
  showToast(`Feel: ${FEELS[feelIndex].name}`);
}

function toggleDrawer(name) {
  const previous = activeDrawer;
  const next = activeDrawer === name ? null : name;
  if (!previous && !next) return;
  if (previous === 'drawerSources') audio.cancelPendingInput();
  if (next) document.body.classList.remove('ui-hidden');
  activeDrawer = next;
  for (const [id, button] of Object.entries(drawerButtons)) {
    $(id).classList.toggle('open', id === next);
    $(button).classList.toggle('active', id === next);
    $(button).setAttribute('aria-expanded', id === next);
  }
  $('sceneLabel').setAttribute('aria-expanded', next === 'drawerScenes');
  if (next && window.innerWidth <= 720 && !$('padDeck').classList.contains('collapsed')) {
    $('padDeck').classList.add('collapsed');
    updateHudLabels();
    savePrefs();
  }
  syncHudMetrics();
  if (next) {
    drawerTrigger = next === 'drawerScenes' && document.activeElement === $('sceneLabel')
      ? $('sceneLabel') : $(drawerButtons[next]);
    $(next).querySelector('button:not(:disabled)').focus();
  } else {
    drawerTrigger.focus();
    drawerTrigger = null;
  }
}

function setUiHidden(hidden) {
  if (hidden) toggleDrawer(null);
  document.body.classList.toggle('ui-hidden', hidden);
  syncHudMetrics();
  $(hidden ? 'btnShowUi' : 'btnHide').focus();
}

function updateHudLabels() {
  const sc = SCENES[renderer.sceneIndex];
  $('startScene').textContent = sc.name;
  $('startCalm').textContent = renderer.calmMode ? 'Calm mode on' : 'Use Calm mode';
  $('startCalm').setAttribute('aria-pressed', renderer.calmMode);
  $('sceneName').textContent = sc.name;
  $('sceneGroup').textContent = `${sc.group} · ${renderer.sceneIndex + 1} of ${SCENES.length}`;
  const palette = PALETTES[renderer.paletteIndex];
  $('paletteName').textContent = palette.name;
  $('btnPalette').setAttribute('aria-label', 'Change palette, current palette ' + palette.name);
  $('swatch').style.background = `conic-gradient(${palette.colors.join(', ')}, ${palette.colors[0]})`;
  $('feelName').textContent = FEELS[feelIndex].name;
  $('btnFeel').setAttribute('aria-label', 'Change feel, current feel ' + FEELS[feelIndex].name);
  const toggles = {
    btnAuto: autoAdvance,
    btnBeat: audio.beatEnabled && audio.sourceMode === 'synth',
    btnHarp: harpMode,
    btnBitExact: !audio.eqBypassed && !audio.radioCorsFallback,
    srcSynth: audio.sourceMode === 'synth',
    srcMic: audio.sourceMode === 'mic' && audio.playing,
    srcFile: audio.sourceMode === 'file',
  };
  for (const [id, on] of Object.entries(toggles)) {
    $(id).classList.toggle('active', on);
    $(id).setAttribute('aria-pressed', on);
  }
  setButton('btnPlayPause', audio.playing ? 'Pause' : 'Play', audio.playing ? 'pause' : 'play');
  setButton('btnBeat', audio.sourceMode !== 'synth' ? 'Start synth' : toggles.btnBeat ? 'Beat on' : 'Beat off');
  setButton('btnGroove', GROOVES[audio.grooveIndex].name);
  setButton('btnScale', SCALES[audio.scaleIndex].name);
  $('btnGroove').setAttribute('aria-label', 'Change groove, current groove ' + GROOVES[audio.grooveIndex].name);
  $('btnScale').setAttribute('aria-label', 'Change scale, current scale ' + SCALES[audio.scaleIndex].name);
  setButton('btnBitExact', audio.radioCorsFallback ? 'EQ unavailable' : audio.eqBypassed ? 'EQ off' : 'EQ on');
  for (const [i, item] of [...$('radioList').children].entries()) {
    const selected = audio.sourceMode === 'radio' && audio.nowPlaying === 'Radio · ' + RADIO_PRESETS[i].name;
    item.classList.toggle('active', selected);
    item.setAttribute('aria-pressed', selected);
  }
  const padsVisible = !$('padDeck').classList.contains('collapsed');
  $('btnPadsToggle').classList.toggle('active', padsVisible);
  $('btnPadsToggle').setAttribute('aria-expanded', padsVisible);
  for (const id of ['eqLow', 'eqMid', 'eqHigh', 'btnBitExact']) {
    $(id).disabled = audio.radioCorsFallback;
  }
  // The groove already has a dedicated control. Keep the input name readable on phones.
  $('npTitle').textContent = audio.sourceMode === 'synth' ? 'Arcane Synth' : audio.nowPlaying;
  $('npTitle').title = audio.nowPlaying;
  canvas.classList.toggle('harp-mode', harpMode);
  syncHudMetrics();
}

// Build 16-step LED bar + 8 hexagonal sound pads
function buildPadDeck() {
  const stepBar = $('stepBar');
  stepBar.innerHTML = '';
  for (let i = 0; i < 16; i++) {
    const led = document.createElement('div');
    led.className = 'step-led' + (i % 4 === 0 ? ' quarter' : '');
    led.dataset.step = String(i);
    stepBar.appendChild(led);
  }

  const grid = $('padGrid');
  grid.innerHTML = '';
  for (const pad of PAD_META) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'hex-pad ' + pad.kind;
    btn.dataset.pad = String(pad.id);
    btn.innerHTML = `<span>${pad.label}</span><span class="k">${pad.key}</span>`;
    const fire = (ev) => {
      ev.preventDefault();
      if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
      triggerPadUi(pad.id);
    };
    btn.addEventListener('pointerdown', fire);
    // Keyboard and assistive technology clicks have no pointerdown.
    btn.addEventListener('click', ev => { if (ev.detail === 0) fire(ev); });
    grid.appendChild(btn);
  }

  audio.onStep = (step) => {
    const leds = stepBar.children;
    for (let i = 0; i < leds.length; i++) {
      leds[i].classList.toggle('on', i === step);
    }
  };
}

function triggerPadUi(padId) {
  audio.triggerPad(padId, 0.94);
  const btn = document.querySelector(`.hex-pad[data-pad="${padId}"]`);
  if (btn && btn.offsetWidth) {
    btn.classList.add('hit');
    const rect = btn.getBoundingClientRect();
    const col = padId < 4 ? '#ffaa44' : '#7ee7e0';
    if (!renderer.calmMode) {
      renderer.emitBurst(rect.left + rect.width * 0.5, rect.top + rect.height * 0.35, 14, col);
      renderer.emitShockwave(rect.left + rect.width * 0.5, rect.top + rect.height * 0.35, col);
    }
    setTimeout(() => btn.classList.remove('hit'), 130);
  }
}

function renderSceneGrid() {
  const grid = $('sceneGrid');
  grid.innerHTML = '';
  SCENES.forEach((sc, idx) => {
    const tile = document.createElement('button');
    tile.type = 'button';
    tile.className = 'scene-tile' + (idx === renderer.sceneIndex ? ' active' : '');
    tile.setAttribute('aria-pressed', idx === renderer.sceneIndex);
    tile.innerHTML = `<img loading="lazy" src="media/scenes/${sc.id}.webp" alt=""><strong>${sc.name}</strong><small>${sc.group}</small><svg class="check" aria-hidden="true"><use href="assets/icons.svg#check"/></svg>`;
    tile.addEventListener('click', () => {
      setScene(idx);
      toggleDrawer(null);
    });
    grid.appendChild(tile);
  });
}

function renderRadioPresets() {
  const list = $('radioList');
  list.innerHTML = '';
  for (const st of RADIO_PRESETS) {
    const item = document.createElement('button');
    item.type = 'button';
    item.className = 'radio-item';
    item.innerHTML = `<strong>${st.name}</strong><small>${st.note}</small>
      <svg class="station-action" aria-hidden="true"><use href="assets/icons.svg#play"/></svg>
      <svg class="check" aria-hidden="true"><use href="assets/icons.svg#check"/></svg>`;
    item.addEventListener('click', () => playStation(st.url, st.name));
    list.appendChild(item);
  }
}

// --- Pointer / Orbit / Zoom / Arcane Harp ---
let dragging = false;
let lastX = 0, lastY = 0;

canvas.addEventListener('pointerdown', (ev) => {
  if (activeDrawer) toggleDrawer(null);
  canvas.setPointerCapture(ev.pointerId);
  dragging = true;
  lastX = ev.clientX;
  lastY = ev.clientY;
  renderer.pointer.active = true;
  renderer.pointer.down = true;
  renderer.pointer.x = ev.clientX / renderer.width;
  renderer.pointer.y = ev.clientY / renderer.height;

  const useHarp = harpMode || ev.shiftKey;
  renderer.pointer.harp = useHarp;
  if (useHarp) {
    audio.setAirHarp(true, 1 - renderer.pointer.y, renderer.pointer.x);
    if (!renderer.calmMode) renderer.emitBurst(ev.clientX, ev.clientY, 10, '#ffc46a');
  }
});

canvas.addEventListener('pointermove', (ev) => {
  renderer.pointer.active = true;
  renderer.pointer.x = ev.clientX / renderer.width;
  renderer.pointer.y = ev.clientY / renderer.height;

  if (!dragging) return;
  const dx = ev.clientX - lastX;
  const dy = ev.clientY - lastY;
  lastX = ev.clientX;
  lastY = ev.clientY;

  if (renderer.pointer.harp) {
    audio.setAirHarp(true, 1 - renderer.pointer.y, renderer.pointer.x);
    if (!renderer.calmMode && Math.hypot(dx, dy) > 4) renderer.emitBurst(ev.clientX, ev.clientY, 3, '#ffc46a');
  } else {
    renderer.targetYaw -= dx * 0.0065;
    renderer.targetPitch = Math.max(-0.9, Math.min(1.1, renderer.targetPitch + dy * 0.0055));
  }
});

function endPointer() {
  dragging = false;
  renderer.pointer.down = false;
  if (renderer.pointer.harp) {
    renderer.pointer.harp = false;
    audio.setAirHarp(false, 0.5, 0.5);
  }
}
canvas.addEventListener('pointerup', endPointer);
canvas.addEventListener('pointercancel', endPointer);
window.addEventListener('blur', endPointer);
window.addEventListener('pagehide', () => {
  audio.cancelPendingInput();
  if (audio.micStream) {
    audio.stopMic();
    updateHudLabels();
  }
});

canvas.addEventListener('wheel', (ev) => {
  ev.preventDefault();
  loop.still = false;
  renderer.targetZoom = Math.max(0.55, Math.min(2.1, renderer.targetZoom - ev.deltaY * 0.0008));
}, { passive: false });

// Drag & Drop local audio files directly onto the page
window.addEventListener('dragover', (ev) => { ev.preventDefault(); });
window.addEventListener('drop', ev => {
  ev.preventDefault();
  const file = ev.dataTransfer?.files?.[0];
  if (file) playFile(file);
});

// --- UI Button Bindings ---
$('btnStart').addEventListener('click', unlockAndStart);
$('startCalm').addEventListener('click', () => setFeel(renderer.calmMode ? 1 : 0));
$('btnFullscreen').hidden = !document.fullscreenEnabled;
document.addEventListener('fullscreenchange', () => {
  const full = !!document.fullscreenElement;
  setButton('btnFullscreen', full ? 'Exit fullscreen' : 'Fullscreen', full ? 'shrink' : 'expand');
  $('btnFullscreen').setAttribute('aria-label', full ? 'Exit fullscreen' : 'Enter fullscreen');
});
$('btnPrev').addEventListener('click', () => setScene(renderer.sceneIndex - 1));
$('btnNext').addEventListener('click', () => setScene(renderer.sceneIndex + 1));
$('sceneLabel').addEventListener('click', () => toggleDrawer('drawerScenes'));
$('btnBrowse').addEventListener('click', () => toggleDrawer('drawerScenes'));
$('btnSources').addEventListener('click', () => toggleDrawer('drawerSources'));
$('btnAudio').addEventListener('click', () => toggleDrawer('drawerAudio'));
$('btnPalette').addEventListener('click', () => setPalette(renderer.paletteIndex + 1));
$('btnFeel').addEventListener('click', () => setFeel(feelIndex + 1));
$('btnAuto').addEventListener('click', () => {
  autoAdvance = !autoAdvance;
  autoTimer = 0;
  updateHudLabels();
  showToast(autoAdvance ? 'Auto-advance: On (28–34 s)' : 'Auto-advance: Off');
});
$('btnTheme').addEventListener('click', () => setTheme(!renderer.lightTheme));
$('btnHide').addEventListener('click', () => setUiHidden(true));
$('btnShowUi').addEventListener('click', () => setUiHidden(false));
$('btnFullscreen').addEventListener('click', async () => {
  if (!document.fullscreenEnabled) return showToast('Fullscreen is unavailable in this browser');
  try {
    if (!document.fullscreenElement) await document.documentElement.requestFullscreen();
    else await document.exitFullscreen();
  } catch {
    showToast('Could not switch fullscreen mode');
  }
});

$('btnPlayPause').addEventListener('click', async () => {
  try {
    await audio.togglePlayPause();
  } catch {
    showToast(audio.sourceMode === 'mic' ? 'Microphone permission denied or unavailable' : 'Could not resume playback');
  }
  updateHudLabels();
});

let audibleVolume = audio.volume;
function setVolume(value) {
  if (value > 0) audibleVolume = value;
  audio.setVolume(value);
  $('volSlider').value = value;
  $('volSlider').setAttribute('aria-valuetext', Math.round(value * 100) + '%');
  $('btnMute').title = value ? 'Mute' : 'Unmute';
  $('btnMute').setAttribute('aria-label', $('btnMute').title);
  $('btnMute').querySelector('use').setAttribute('href', value ? 'assets/icons.svg#sound' : 'assets/icons.svg#mute');
}
$('volSlider').addEventListener('input', ev => setVolume(ev.target.valueAsNumber));
$('btnMute').addEventListener('click', () => setVolume(audio.volume ? 0 : audibleVolume));

$('btnPadsToggle').addEventListener('click', () => {
  if (activeDrawer && window.innerWidth <= 720) toggleDrawer(null);
  $('padDeck').classList.toggle('collapsed');
  updateHudLabels();
  savePrefs();
});

$('btnBeat').addEventListener('click', () => {
  if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
  if (audio.sourceMode !== 'synth') audio.useSynth();
  else audio.setBeatEnabled(!audio.beatEnabled);
  updateHudLabels();
});

$('btnGroove').addEventListener('click', () => {
  if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
  if (audio.sourceMode !== 'synth') audio.useSynth();
  audio.setGroove(audio.grooveIndex + 1);
  updateHudLabels();
  showToast(`Groove: ${GROOVES[audio.grooveIndex].name} (${GROOVES[audio.grooveIndex].bpm} BPM)`);
});

$('btnScale').addEventListener('click', () => {
  audio.setScale(audio.scaleIndex + 1);
  updateHudLabels();
  showToast(`Scale: ${SCALES[audio.scaleIndex].name}`);
});

$('btnHarp').addEventListener('click', () => {
  harpMode = !harpMode;
  updateHudLabels();
  showToast(harpMode ? 'Arcane Harp active — drag anywhere on canvas to weave notes' : 'Orbit camera mode restored');
});

// Drawer close buttons
document.querySelectorAll('[data-close]').forEach((el) => {
  el.addEventListener('click', () => toggleDrawer(null));
});

// Audio Source Controls
audio.onPlaybackChange = updateHudLabels;

async function switchInput(load, success, failure) {
  unlockAndStart();
  try {
    if (!await load()) return; // Replaced or cancelled while loading.
    updateHudLabels();
    if (activeDrawer === 'drawerSources') toggleDrawer(null);
    showToast(audio.radioCorsFallback ? 'Stream playing with demo motion. Analysis and EQ unavailable.' : success);
  } catch {
    showToast(failure);
  }
}

function playFile(file) {
  return switchInput(() => audio.useLocalFile(file), `Playing: ${file.name}`, 'Could not decode audio file');
}

function playStation(url, name) {
  showToast(`Connecting to ${name}…`);
  return switchInput(() => audio.useRadioUrl(url, name), `Playing: ${name}`, `Could not play ${name}`);
}

$('srcSynth').addEventListener('click', () => {
  audio.useSynth();
  updateHudLabels();
  toggleDrawer(null);
  showToast('Source: Arcane Synth');
});

$('srcMic').addEventListener('click', () => {
  switchInput(() => audio.useMic(), 'Microphone active · on-device analysis only', 'Microphone permission denied or unavailable');
});

$('srcFile').addEventListener('click', () => {
  audio.cancelPendingInput();
  $('fileInput').click();
});
$('fileInput').addEventListener('change', ev => {
  const file = ev.target.files?.[0];
  ev.target.value = ''; // Allow selecting the same file again.
  if (file) playFile(file);
});

$('btnPlayRadioUrl').addEventListener('click', () => {
  const url = $('radioUrlInput').value.trim();
  if (!url) return showToast('Enter a direct stream URL');
  playStation(url, 'Custom Stream');
});
$('radioUrlInput').addEventListener('keydown', ev => {
  if (ev.key === 'Enter') $('btnPlayRadioUrl').click();
});

// EQ & Sync Controls
$('btnBitExact').addEventListener('click', () => {
  audio.setEqBypassed(!audio.eqBypassed);
  updateHudLabels();
});

for (const [id, band, lbl] of [['eqLow', 'low', 'eqLowVal'], ['eqMid', 'mid', 'eqMidVal'], ['eqHigh', 'high', 'eqHighVal']]) {
  $(id).addEventListener('input', (ev) => {
    const db = parseFloat(ev.target.value);
    audio.setEq(band, db);
    $(lbl).textContent = `${db > 0 ? '+' : ''}${db.toFixed(0)} dB`;
    updateHudLabels();
  });
}

$('syncDelay').addEventListener('input', (ev) => {
  audio.syncDelayMs = parseInt(ev.target.value, 10) || 0;
  $('syncVal').textContent = `${audio.syncDelayMs} ms`;
});

// Preserve browser shortcuts, native button activation and form navigation.
window.addEventListener('keydown', ev => {
  if (ev.defaultPrevented || ev.ctrlKey || ev.metaKey || ev.altKey || ev.isComposing) return;
  if (ev.key === 'Escape') {
    if (activeDrawer) toggleDrawer(null);
    else if (document.body.classList.contains('ui-hidden')) setUiHidden(false);
    return;
  }
  if (!(ev.target instanceof Element) || ev.target.matches('input, textarea, select, [contenteditable]')) return;
  if (ev.key === ' ' && ev.target.closest('button, a')) return;
  if (ev.key === ' ') {
    ev.preventDefault();
    if (ev.repeat) return;
    if (!document.body.classList.contains('started')) unlockAndStart();
    else $('btnPlayPause').click();
    return;
  }
  if (!document.body.classList.contains('started')) return;
  if (ev.key === 'ArrowRight' || ev.key === 'v' || ev.key === 'V') setScene(renderer.sceneIndex + 1);
  else if (ev.key === 'ArrowLeft' || ev.key === ',') setScene(renderer.sceneIndex - 1);
  else if (ev.key === 's' || ev.key === 'S') toggleDrawer('drawerScenes');
  else if (ev.key === 'p' || ev.key === 'P') $('btnPalette').click();
  else if (ev.key === '[') setFeel(feelIndex - 1);
  else if (ev.key === ']') setFeel(feelIndex + 1);
  else if (ev.key === 'a' || ev.key === 'A') $('btnAuto').click();
  else if (ev.key === 'h' || ev.key === 'H') setUiHidden(!document.body.classList.contains('ui-hidden'));
  else if (ev.key === 'k' || ev.key === 'K') $('btnPadsToggle').click();
  else if (ev.key === 'j') $('btnBeat').click();
  else if (ev.key === 'J') $('btnGroove').click();
  else if (ev.key === 'f' || ev.key === 'F') $('btnFullscreen').click();
  else if (ev.key >= '1' && ev.key <= '8') triggerPadUi(parseInt(ev.key, 10) - 1);
});

// --- WebXR Immersive VR Mode (for Meta Quest Browser / Vision Pro / WebXR headsets) ---
let xrSupported = false;
let xrRendering = false;
async function checkWebXr() {
  const btn = $('btnVr');
  if (matchMedia('(pointer:coarse)').matches) {
    $('interactionHint').textContent = 'Drag to orbit · Tap Pads to play after starting audio';
  }
  if (!navigator.xr) {
    btn.title = 'Open this page in Meta Quest Browser or another WebXR headset browser to step inside VR';
    return;
  }
  try {
    xrSupported = await navigator.xr.isSessionSupported('immersive-vr');
    if (xrSupported) {
      btn.classList.add('vr-ready');
      setButton('btnVr', 'Enter VR');
      btn.setAttribute('aria-label', 'Enter VR');
      $('interactionHint').textContent = 'Pinch or press a trigger for color. Left goes back, right goes forward. With Synth, hold right and move up or down to play the harp.';
      btn.title = 'Launch immersive stereoscopic WebXR mode right in your headset browser';
    }
  } catch {}
}

$('btnVr').addEventListener('click', async () => {
  if (!xrSupported) {
    showToast('Open this URL in Quest Browser (or any WebXR headset) to enter immersive VR');
    return;
  }
  if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
  try {
    await startWebXrSession();
  } catch (e) {
    showToast(`WebXR session could not start: ${e.message || e}`);
  }
});

async function startWebXrSession() {
  const xrCanvas = document.createElement('canvas');
  const gl = xrCanvas.getContext('webgl', { xrCompatible: true, antialias: true });
  if (!gl) throw new Error('WebGL unavailable');

  const session = await navigator.xr.requestSession('immersive-vr', { optionalFeatures: ['local-floor', 'hand-tracking'] });
  await gl.makeXRCompatible();
  session.updateRenderState({ baseLayer: new XRWebGLLayer(session, gl) });
  const refSpace = await session.requestReferenceSpace('local-floor').catch(() => session.requestReferenceSpace('local'));

  const updateGestures = bindXrGestures(session, refSpace, audio, direction => {
    setPalette(renderer.paletteIndex + direction);
    audio.triggerPad(4 + (renderer.paletteIndex % 4), 0.9);
  }, () => renderer.pointer.harp);

  // Minimal high-FPS stereoscopic 3D particle-chandelier shader in WebXR
  const vs = `attribute vec3 aPos; attribute vec3 aCol; uniform mat4 uProj; uniform mat4 uView; uniform float uSize; varying vec3 vCol;
    void main() { vCol = aCol; gl_Position = uProj * uView * vec4(aPos, 1.0); gl_PointSize = uSize / max(0.6, - (uView * vec4(aPos,1.0)).z); }`;
  const fs = `precision mediump float; varying vec3 vCol;
    void main() { float d = length(gl_PointCoord - vec2(0.5)); if (d > 0.5) discard; float a = smoothstep(0.5, 0.05, d); gl_FragColor = vec4(vCol, a); }`;
  const compile = (type, src) => { const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); return s; };
  const prog = gl.createProgram();
  gl.attachShader(prog, compile(gl.VERTEX_SHADER, vs));
  gl.attachShader(prog, compile(gl.FRAGMENT_SHADER, fs));
  gl.linkProgram(prog);
  gl.useProgram(prog);

  const N = 48 * 14;
  const posArr = new Float32Array(N * 3);
  const colArr = new Float32Array(N * 3);
  const posBuf = gl.createBuffer();
  const colBuf = gl.createBuffer();
  const locPos = gl.getAttribLocation(prog, 'aPos');
  const locCol = gl.getAttribLocation(prog, 'aCol');
  const uProj = gl.getUniformLocation(prog, 'uProj');
  const uView = gl.getUniformLocation(prog, 'uView');
  const uSize = gl.getUniformLocation(prog, 'uSize');

  gl.enable(gl.BLEND);
  gl.blendFunc(gl.SRC_ALPHA, gl.ONE);

  let lastT = performance.now();
  const onFrame = (t, frame) => {
    session.requestAnimationFrame(onFrame);
    const pose = frame.getViewerPose(refSpace);
    updateGestures(t, frame, pose);
    const dt = Math.min(0.05, (t - lastT) * 0.001);
    lastT = t;
    const feel = FEELS[feelIndex];
    const feat = audio.tick(dt, feel.gain, feel.calm);
    const pal = PALETTES[renderer.paletteIndex].colors;
    const rgb = pal.map((h) => [parseInt(h.slice(1, 3), 16) / 255, parseInt(h.slice(3, 5), 16) / 255, parseInt(h.slice(5, 7), 16) / 255]);

    const sec = t * 0.001;
    let idx = 0;
    for (let ring = 0; ring < 14; ring++) {
      const ru = ring / 13;
      const yBase = 0.8 + ru * 2.2;
      const rad = (1.6 + Math.sin(ru * Math.PI) * 1.4) * (1 + feat.bass * 0.35);
      const c = rgb[ring % 4];
      for (let b = 0; b < 48; b++) {
        const a = (b / 48) * Math.PI * 2 + sec * (0.28 + ru * 0.25) * (ring % 2 === 0 ? 1 : -1);
        const energy = feat.bands[b];
        const rr = rad + energy * 0.9;
        posArr[idx * 3]     = Math.cos(a) * rr;
        posArr[idx * 3 + 1] = yBase + energy * 0.65 * Math.sin(a * 3 + sec);
        posArr[idx * 3 + 2] = Math.sin(a) * rr - 1.2;
        colArr[idx * 3]     = c[0];
        colArr[idx * 3 + 1] = c[1];
        colArr[idx * 3 + 2] = c[2];
        idx++;
      }
    }

    if (!pose) return;
    const layer = session.renderState.baseLayer;
    gl.bindFramebuffer(gl.FRAMEBUFFER, layer.framebuffer);
    gl.clearColor(0.02, 0.015, 0.045, 1.0);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);

    gl.bindBuffer(gl.ARRAY_BUFFER, posBuf);
    gl.bufferData(gl.ARRAY_BUFFER, posArr, gl.DYNAMIC_DRAW);
    gl.enableVertexAttribArray(locPos);
    gl.vertexAttribPointer(locPos, 3, gl.FLOAT, false, 0, 0);

    gl.bindBuffer(gl.ARRAY_BUFFER, colBuf);
    gl.bufferData(gl.ARRAY_BUFFER, colArr, gl.DYNAMIC_DRAW);
    gl.enableVertexAttribArray(locCol);
    gl.vertexAttribPointer(locCol, 3, gl.FLOAT, false, 0, 0);

    gl.uniform1f(uSize, 26.0 + feat.loudness * 22.0);
    for (const view of pose.views) {
      const vp = layer.getViewport(view);
      gl.viewport(vp.x, vp.y, vp.width, vp.height);
      gl.uniformMatrix4fv(uProj, false, view.projectionMatrix);
      gl.uniformMatrix4fv(uView, false, view.transform.inverse.matrix);
      gl.drawArrays(gl.POINTS, 0, N);
    }
  };
  // Avoid advancing the synth twice on browsers that keep the page loop alive in VR.
  session.addEventListener('end', () => { xrRendering = false; });
  session.requestAnimationFrame(onFrame);
  xrRendering = true;
}

// --- Main 60 fps Animation Loop ---
let prevTime = performance.now();
function loop(now) {
  requestAnimationFrame(loop);
  if (xrRendering) return;
  if (reduceMotion.matches && !audio.started && !dragging && loop.still) return;
  loop.still = true;
  const dt = Math.min(0.05, Math.max(0.001, (now - prevTime) * 0.001));
  prevTime = now;

  const feel = FEELS[feelIndex];
  const feat = audio.tick(dt, feel.gain, feel.calm);
  renderer.render(feat, dt);

  // Live level meters + BPM readout
  $('meterB').style.height = `${Math.max(10, Math.round(feat.bass * 100))}%`;
  $('meterM').style.height = `${Math.max(10, Math.round(feat.mid * 100))}%`;
  $('meterT').style.height = `${Math.max(10, Math.round(feat.treble * 100))}%`;
  const details = !audio.playing ? `Paused · ${feel.name}`
    : audio.radioCorsFallback ? 'Demo motion · No EQ'
    : `${feat.bpm} BPM · ${feel.name} · ${audio.eqBypassed ? 'Flat' : 'EQ'}`;
  if ($('npSub').textContent !== details) $('npSub').textContent = details;

  if (autoAdvance) {
    autoTimer += dt;
    if ((autoTimer > 28 && feat.beat) || autoTimer > 34) {
      setScene(renderer.sceneIndex + 1);
    }
  }
}

window.addEventListener('resize', () => {
  loop.still = false;
  renderer.resize();
  syncHudMetrics();
});

// Initialize
loadPrefs();
buildPadDeck();
renderSceneGrid();
renderRadioPresets();
updateHudLabels();
checkWebXr();
requestAnimationFrame(loop);
