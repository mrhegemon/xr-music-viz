// Vibe Vision Web — Main Controller, UI Bindings, Keyboard Shortcuts & WebXRVR Session
import { VibeAudioEngine, GROOVES, SCALES, PAD_META, RADIO_PRESETS } from './synth.js';
import { VibeSceneRenderer, SCENES, PALETTES } from './scenes.js';

const FEELS = [
  { name: 'Calm',   gain: 0.55, calm: true },
  { name: 'Normal', gain: 1.00, calm: false },
  { name: 'Live',   gain: 1.45, calm: false },
];

const $ = (id) => document.getElementById(id);

const canvas = $('stage');
const audio = new VibeAudioEngine();
const renderer = new VibeSceneRenderer(canvas);

let feelIndex = 1;
let autoAdvance = false;
let autoTimer = 0;
let harpMode = false;
let activeDrawer = null;
let toastTimer = null;

// Restore saved user look from localStorage
function syncHudMetrics() {
  const top = document.querySelector('.hud-top');
  const topH = top ? Math.ceil(top.getBoundingClientRect().height) : 56;
  document.documentElement.style.setProperty('--hud-top-h', `${topH}px`);

  const hidden = document.body.classList.contains('ui-hidden')
    || !document.body.classList.contains('started');
  if (hidden) {
    document.documentElement.style.setProperty('--hud-h', '0px');
    return;
  }
  const hud = document.querySelector('.hud-bottom');
  const h = hud ? Math.ceil(hud.getBoundingClientRect().height) : 220;
  document.documentElement.style.setProperty('--hud-h', `${h}px`);
}

function loadPrefs() {
  try {
    const saved = JSON.parse(localStorage.getItem('vibevision.web.prefs') || '{}');
    if (typeof saved.scene === 'number' && SCENES[saved.scene]) renderer.sceneIndex = saved.scene;
    if (typeof saved.palette === 'number' && PALETTES[saved.palette]) renderer.paletteIndex = saved.palette;
    if (typeof saved.feel === 'number' && FEELS[saved.feel]) feelIndex = saved.feel;
    if (typeof saved.light === 'boolean') setTheme(saved.light, false);
    if (typeof saved.padsOpen === 'boolean') {
      $('padDeck').classList.toggle('collapsed', !saved.padsOpen);
    } else if (window.innerWidth <= 720) {
      $('padDeck').classList.add('collapsed');
    }
  } catch {}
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
  renderer.lightTheme = !!light;
  document.body.classList.toggle('theme-light', renderer.lightTheme);
  $('btnTheme').textContent = renderer.lightTheme ? 'Dark' : 'Light';
  if (persist) savePrefs();
}

function unlockAndStart() {
  audio.ensureContext();
  document.body.classList.add('started');
  $('startOverlay').classList.add('hidden');
  renderer.emitBurst(renderer.width * 0.5, renderer.height * 0.5, 28, '#ffc46a');
  renderer.emitShockwave(renderer.width * 0.5, renderer.height * 0.5, '#7ee7e0');
  updateHudLabels();
  syncHudMetrics();
}

function setScene(index, burst = true) {
  renderer.sceneIndex = ((index % SCENES.length) + SCENES.length) % SCENES.length;
  autoTimer = 0;
  if (burst) {
    renderer.emitBurst(renderer.width * 0.5, renderer.height * 0.46, 18, PALETTES[renderer.paletteIndex].colors[0]);
  }
  updateHudLabels();
  renderSceneGrid();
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
  const drawers = ['drawerScenes', 'drawerSources', 'drawerAudio'];
  const next = activeDrawer === name ? null : name;
  activeDrawer = next;
  for (const id of drawers) {
    $(id).classList.toggle('open', id === next);
  }
  $('btnBrowse').classList.toggle('active', next === 'drawerScenes');
  $('btnSources').classList.toggle('active', next === 'drawerSources');
  $('btnAudio').classList.toggle('active', next === 'drawerAudio');
  if (next && window.innerWidth <= 720 && !$('padDeck').classList.contains('collapsed')) {
    $('padDeck').classList.add('collapsed');
    updateHudLabels();
    savePrefs();
  }
  syncHudMetrics();
}

function updateHudLabels() {
  const sc = SCENES[renderer.sceneIndex];
  $('sceneName').textContent = sc.name;
  $('sceneGroup').textContent = `${sc.group} · ${renderer.sceneIndex + 1} of ${SCENES.length}`;
  $('btnPalette').innerHTML = `<span class="wide">Palette: ${PALETTES[renderer.paletteIndex].name}</span><span class="narrow">Palette</span>`;
  $('btnFeel').innerHTML = `<span class="wide">Feel: ${FEELS[feelIndex].name}</span><span class="narrow">Feel</span>`;
  $('btnAuto').classList.toggle('active', autoAdvance);
  $('btnBeat').textContent = audio.beatEnabled ? 'Beat: On' : 'Beat: Off';
  $('btnBeat').classList.toggle('active', audio.beatEnabled && audio.sourceMode === 'synth');
  $('btnGroove').textContent = `Groove: ${GROOVES[audio.grooveIndex].name}`;
  $('btnScale').textContent = `Scale: ${SCALES[audio.scaleIndex].name}`;
  $('btnHarp').classList.toggle('active', harpMode);
  $('btnPadsToggle').classList.toggle('active', !$('padDeck').classList.contains('collapsed'));
  syncHudMetrics();
  $('btnBitExact').classList.toggle('active', audio.bitExact);
  $('btnBitExact').textContent = audio.bitExact ? 'Bit-Exact: On' : 'Bit-Exact: Off';
  $('npTitle').textContent = audio.nowPlaying;
  canvas.classList.toggle('harp-mode', harpMode);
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
  if (btn) {
    btn.classList.add('hit');
    const rect = btn.getBoundingClientRect();
    const col = padId < 4 ? '#ffaa44' : '#7ee7e0';
    renderer.emitBurst(rect.left + rect.width * 0.5, rect.top + rect.height * 0.35, 14, col);
    renderer.emitShockwave(rect.left + rect.width * 0.5, rect.top + rect.height * 0.35, col);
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
    tile.innerHTML = `<strong>${sc.name}</strong><small>${sc.group}</small>`;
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
    item.innerHTML = `<strong>${st.name}</strong><small>${st.note}</small>`;
    item.addEventListener('click', async () => {
      unlockAndStart();
      showToast(`Connecting to ${st.name}…`);
      try {
        await audio.useRadioUrl(st.url, st.name);
        updateHudLabels();
        toggleDrawer(null);
        showToast(`Playing: ${st.name}`);
      } catch (e) {
        showToast(`Could not play ${st.name} (${e.message || 'blocked'})`);
      }
    });
    list.appendChild(item);
  }
}

// --- Pointer / Orbit / Zoom / Arcane Harp ---
let dragging = false;
let lastX = 0, lastY = 0;

canvas.addEventListener('pointerdown', (ev) => {
  if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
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
    renderer.emitBurst(ev.clientX, ev.clientY, 10, '#ffc46a');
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
    if (Math.hypot(dx, dy) > 4) renderer.emitBurst(ev.clientX, ev.clientY, 3, '#ffc46a');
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

canvas.addEventListener('wheel', (ev) => {
  ev.preventDefault();
  renderer.targetZoom = Math.max(0.55, Math.min(2.1, renderer.targetZoom - ev.deltaY * 0.0008));
}, { passive: false });

// Drag & Drop local audio files directly onto the page
window.addEventListener('dragover', (ev) => { ev.preventDefault(); });
window.addEventListener('drop', async (ev) => {
  ev.preventDefault();
  const file = ev.dataTransfer?.files?.[0];
  if (!file) return;
  unlockAndStart();
  try {
    await audio.useLocalFile(file);
    updateHudLabels();
    showToast(`Playing: ${file.name}`);
  } catch {
    showToast('Could not decode dropped audio file');
  }
});

// --- UI Button Bindings ---
$('btnStart').addEventListener('click', unlockAndStart);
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
  showToast(autoAdvance ? 'Auto-advance: On (every 28 s)' : 'Auto-advance: Off');
});
$('btnTheme').addEventListener('click', () => setTheme(!renderer.lightTheme));
$('btnHide').addEventListener('click', () => {
  document.body.classList.add('ui-hidden');
  syncHudMetrics();
});
$('btnShowUi').addEventListener('click', () => {
  document.body.classList.remove('ui-hidden');
  syncHudMetrics();
});
$('btnFullscreen').addEventListener('click', () => {
  if (!document.fullscreenElement) document.documentElement.requestFullscreen?.();
  else document.exitFullscreen?.();
});

$('btnPlayPause').addEventListener('click', () => {
  if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
  const playing = audio.togglePlayPause();
  $('btnPlayPause').textContent = playing ? 'Pause' : 'Play';
  updateHudLabels();
});

$('volSlider').addEventListener('input', (ev) => {
  audio.setVolume(parseFloat(ev.target.value));
});

$('btnPadsToggle').addEventListener('click', () => {
  $('padDeck').classList.toggle('collapsed');
  updateHudLabels();
  savePrefs();
  syncHudMetrics();
});

$('btnBeat').addEventListener('click', () => {
  if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
  if (audio.sourceMode !== 'synth') audio.useSynth();
  audio.setBeatEnabled(!audio.beatEnabled);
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
$('srcSynth').addEventListener('click', () => {
  unlockAndStart();
  audio.useSynth();
  audio.setBeatEnabled(true);
  updateHudLabels();
  toggleDrawer(null);
  showToast('Source: Arcane Synth');
});

$('srcMic').addEventListener('click', async () => {
  unlockAndStart();
  try {
    await audio.useMic();
    updateHudLabels();
    toggleDrawer(null);
    showToast('Microphone active (on-device in-memory analysis only)');
  } catch {
    showToast('Microphone permission denied or unavailable');
  }
});

$('srcFile').addEventListener('click', () => $('fileInput').click());
$('fileInput').addEventListener('change', async (ev) => {
  const file = ev.target.files?.[0];
  if (!file) return;
  unlockAndStart();
  try {
    await audio.useLocalFile(file);
    updateHudLabels();
    toggleDrawer(null);
    showToast(`Playing: ${file.name}`);
  } catch {
    showToast('Could not play selected audio file');
  }
});

$('btnPlayRadioUrl').addEventListener('click', async () => {
  const url = $('radioUrlInput').value.trim();
  if (!url) return;
  unlockAndStart();
  showToast('Connecting to custom stream…');
  try {
    await audio.useRadioUrl(url, 'Custom Stream');
    updateHudLabels();
    toggleDrawer(null);
    showToast('Playing custom radio stream');
  } catch {
    showToast('Stream could not be played in this browser');
  }
});

// EQ & Sync Controls
$('btnBitExact').addEventListener('click', () => {
  audio.setBitExact(!audio.bitExact);
  if (audio.bitExact) {
    $('eqLow').value = '0'; $('eqMid').value = '0'; $('eqHigh').value = '0';
    $('eqLowVal').textContent = '0 dB'; $('eqMidVal').textContent = '0 dB'; $('eqHighVal').textContent = '0 dB';
  }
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

// Keyboard shortcuts matching Vibe Vision Desktop!
window.addEventListener('keydown', (ev) => {
  if (ev.target && ['INPUT', 'TEXTAREA'].includes(ev.target.tagName)) return;
  if (ev.key === 'ArrowRight' || ev.key === 'v' || ev.key === 'V') setScene(renderer.sceneIndex + 1);
  else if (ev.key === 'ArrowLeft' || ev.key === ',') setScene(renderer.sceneIndex - 1);
  else if (ev.key === 'Tab') { ev.preventDefault(); toggleDrawer('drawerScenes'); }
  else if (ev.key === 'p' || ev.key === 'P') setPalette(renderer.paletteIndex + 1);
  else if (ev.key === '[') setFeel(feelIndex - 1);
  else if (ev.key === ']') setFeel(feelIndex + 1);
  else if (ev.key === 'a' || ev.key === 'A') { autoAdvance = !autoAdvance; updateHudLabels(); }
  else if (ev.key === 'h' || ev.key === 'H') {
    document.body.classList.toggle('ui-hidden');
    syncHudMetrics();
  }
  else if (ev.key === 'k' || ev.key === 'K') { $('padDeck').classList.toggle('collapsed'); updateHudLabels(); savePrefs(); syncHudMetrics(); }
  else if (ev.key === 'j') { $('btnBeat').click(); }
  else if (ev.key === 'J') { $('btnGroove').click(); }
  else if (ev.key === ' ') { ev.preventDefault(); $('btnPlayPause').click(); }
  else if (ev.key === 'f' || ev.key === 'F') $('btnFullscreen').click();
  else if (ev.key === 'Escape') toggleDrawer(null);
  else if (ev.key >= '1' && ev.key <= '8') {
    if (!$('startOverlay').classList.contains('hidden')) unlockAndStart();
    triggerPadUi(parseInt(ev.key, 10) - 1);
  }
});

// --- WebXR Immersive VR Mode (for Meta Quest Browser / Vision Pro / WebXR headsets) ---
let xrSupported = false;
async function checkWebXr() {
  const btn = $('btnVr');
  if (!navigator.xr) {
    btn.title = 'Open this page in Meta Quest Browser or another WebXR headset browser to step inside VR';
    return;
  }
  try {
    xrSupported = await navigator.xr.isSessionSupported('immersive-vr');
    if (xrSupported) {
      btn.classList.add('vr-ready');
      btn.innerHTML = '<span class="wide">Enter VR</span><span class="narrow">VR</span>';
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

  // Pinch / trigger in WebXR steps to next palette & triggers a harmonic chord!
  session.addEventListener('select', () => {
    setPalette(renderer.paletteIndex + 1);
    audio.triggerPad(4 + (renderer.paletteIndex % 4), 0.9);
  });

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

    const pose = frame.getViewerPose(refSpace);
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
  session.requestAnimationFrame(onFrame);
}

// --- Main 60 fps Animation Loop ---
let prevTime = performance.now();
function loop(now) {
  requestAnimationFrame(loop);
  const dt = Math.min(0.05, Math.max(0.001, (now - prevTime) * 0.001));
  prevTime = now;

  const feel = FEELS[feelIndex];
  const feat = audio.tick(dt, feel.gain, feel.calm);
  renderer.render(feat, dt);

  // Live level meters + BPM readout
  $('meterB').style.height = `${Math.max(10, Math.round(feat.bass * 100))}%`;
  $('meterM').style.height = `${Math.max(10, Math.round(feat.mid * 100))}%`;
  $('meterT').style.height = `${Math.max(10, Math.round(feat.treble * 100))}%`;
  $('npSub').textContent = `${feat.bpm} BPM · ${FEELS[feelIndex].name}${audio.bitExact ? ' · Bit-Exact' : ' · EQ'}${feat.beat ? ' · BEAT' : ''}`;

  if (autoAdvance) {
    autoTimer += dt;
    if ((autoTimer > 28 && feat.beat) || autoTimer > 34) {
      setScene(renderer.sceneIndex + 1);
    }
  }
}

window.addEventListener('resize', () => {
  renderer.resize();
  syncHudMetrics();
});

// Initialize
loadPrefs();
buildPadDeck();
renderSceneGrid();
renderRadioPresets();
updateHudLabels();
syncHudMetrics();
checkWebXr();
requestAnimationFrame(loop);
