// Vibe Vision Web — Real-time Web Audio engine:
// - 48-band logarithmic spectrum analyzer (40 Hz .. 16 kHz) + Bass/Mid/Treble beat detection + BPM
// - Procedural Arcane Synth: 16-step Beat Generator (4 grooves), 8 playable Sound Pads (4 drums + 4 chords),
//   4 musical scales, stereo ping-pong delay, and continuous Mid-Air Arcane Harp
// - Multi-source input: Arcane Synth, Microphone (on-device only), Local Audio File, Internet Radio URL
// - 3-band EQ with flat bypass and speaker sync delay

export const GROOVES = [
  { name: 'House',     bpm: 124, kick: 0x1111, snare: 0x1010, hat: 0x4444, bass: 0x9249 },
  { name: 'Synthwave', bpm: 112, kick: 0x1151, snare: 0x1010, hat: 0x5555, bass: 0xFFFF },
  { name: 'Breakbeat', bpm: 130, kick: 0x0921, snare: 0x2010, hat: 0xFFFF, bass: 0x8925 },
  { name: 'Ambient',   bpm:  96, kick: 0x0101, snare: 0x0010, hat: 0x2244, bass: 0x0501 },
];

export const SCALES = [
  { name: 'A Min Pent', notes: [57, 60, 62, 64, 67, 69, 72, 74, 76, 79, 81] },
  { name: 'D Dorian',   notes: [62, 64, 65, 67, 69, 71, 72, 74, 76, 77, 81] },
  { name: 'F Lydian',   notes: [53, 55, 57, 59, 60, 62, 64, 65, 67, 69, 72] },
  { name: 'E Phrygian', notes: [52, 53, 55, 57, 59, 60, 62, 64, 65, 67, 71] },
];

export const PAD_META = [
  { id: 0, label: 'KICK',  kind: 'drum',  key: '1' },
  { id: 1, label: 'SNARE', kind: 'drum',  key: '2' },
  { id: 2, label: 'HAT',   kind: 'drum',  key: '3' },
  { id: 3, label: 'CLAP',  kind: 'drum',  key: '4' },
  { id: 4, label: 'ROOT',  kind: 'chord', key: '5' },
  { id: 5, label: '3RD',   kind: 'chord', key: '6' },
  { id: 6, label: '5TH',   kind: 'chord', key: '7' },
  { id: 7, label: 'OCT',   kind: 'chord', key: '8' },
];

// Station availability and CORS support depend on each provider.
export const RADIO_PRESETS = [
  { name: 'SomaFM Groove Salad', url: 'https://ice2.somafm.com/groovesalad-128-mp3', note: 'Ambient / downtempo (MP3 128k)' },
  { name: 'SomaFM Deep Space One', url: 'https://ice2.somafm.com/deepspaceone-128-mp3', note: 'Ambient (MP3 128k)' },
  { name: 'SomaFM Lush',         url: 'https://ice2.somafm.com/lush-128-mp3', note: 'Sensuous vocals & electronic (MP3 128k)' },
  { name: 'Radio Paradise Main', url: 'https://stream.radioparadise.com/aac-320', note: 'Eclectic ad-free (AAC 320k)' },
];

function midiToHz(m) {
  return 440 * Math.pow(2, (m - 69) / 12);
}

export class VibeAudioEngine {
  constructor() {
    this.ctx = null;
    this.masterGain = null;
    this.synthBus = null;
    this.delayL = null;
    this.delayR = null;
    this.analyser = null;
    this.eqLow = null;
    this.eqMid = null;
    this.eqHigh = null;
    this.eqBypassed = true;
    this.eqDb = { low: 0, mid: 0, high: 0 };
    this.syncDelayMs = 0;

    this.sourceMode = 'synth'; // 'synth' | 'mic' | 'file' | 'radio'
    this.volume = 0.85;
    this.beatEnabled = true;
    this.grooveIndex = 1; // Synthwave default
    this.scaleIndex = 0;
    this.currentStep = 0;
    this.stepTimer = 0;
    this.started = false;

    // External inputs
    this.micStream = null;
    this.micNode = null;
    this.mediaEl = null;
    this.releaseMedia = null;
    this.pendingInput = null;
    this.onPlaybackChange = null;
    this.nowPlaying = 'Arcane Synth · Synthwave';
    this.radioCorsFallback = false;

    // Harp continuous voice
    this.harpOsc1 = null;
    this.harpOsc2 = null;
    this.harpFilter = null;
    this.harpGain = null;
    this.harpActive = false;

    // Noise buffer for snare/hat/clap
    this.noiseBuffer = null;

    // 48-band analyzer outputs + history ring for speaker sync offset
    this.freqRaw = new Uint8Array(1024);
    this.waveRaw = new Float32Array(2048);
    this.bands = new Float32Array(48);
    this.smoothBands = new Float32Array(48);
    this.waveform = new Float32Array(128);
    this.bandHistory = [];

    // Beat / tempo tracking
    this.bassAvg = 0.1;
    this.midAvg = 0.1;
    this.trebleAvg = 0.1;
    this.lastBeatTime = 0;
    this.beatIntervals = [];
    this.estimatedBpm = 112;

    this.features = {
      bands: this.smoothBands,
      waveform: this.waveform,
      bass: 0,
      mid: 0,
      treble: 0,
      loudness: 0,
      pulse: 0,
      beat: false,
      bassHit: false,
      midHit: false,
      trebleHit: false,
      beatStrength: 0,
      bpm: 112,
      step: 0,
    };

    // Callback when step advances
    this.onStep = null;
  }

  ensureContext() {
    if (this.ctx) {
      if (this.ctx.state === 'suspended') this.ctx.resume();
      return;
    }
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    this.ctx = new AudioCtx();

    // Noise buffer (1.5s white noise)
    const sr = this.ctx.sampleRate;
    this.noiseBuffer = this.ctx.createBuffer(1, Math.floor(sr * 1.5), sr);
    const data = this.noiseBuffer.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;

    // EQ bypass applies zero gain without losing slider values.
    this.eqLow = this.ctx.createBiquadFilter();
    this.eqLow.type = 'lowshelf';
    this.eqLow.frequency.value = 140;

    this.eqMid = this.ctx.createBiquadFilter();
    this.eqMid.type = 'peaking';
    this.eqMid.frequency.value = 1100;
    this.eqMid.Q.value = 0.9;

    this.eqHigh = this.ctx.createBiquadFilter();
    this.eqHigh.type = 'highshelf';
    this.eqHigh.frequency.value = 5500;

    this.masterGain = this.ctx.createGain();
    this.masterGain.gain.value = this.volume;

    this.analyser = this.ctx.createAnalyser();
    this.analyser.fftSize = 2048;
    this.analyser.smoothingTimeConstant = 0.62;
    this.freqRaw = new Uint8Array(this.analyser.frequencyBinCount);
    this.waveRaw = new Float32Array(this.analyser.fftSize);

    // Stereo ping-pong delay for Arcane Synth pads & harp
    this.synthBus = this.ctx.createGain();
    this.synthBus.gain.value = 0.85;

    const delaySend = this.ctx.createGain();
    delaySend.gain.value = 0.34;
    this.delayL = this.ctx.createDelay(1.0);
    this.delayR = this.ctx.createDelay(1.0);
    this.delayL.delayTime.value = 0.28;
    this.delayR.delayTime.value = 0.42;
    const fbL = this.ctx.createGain();
    const fbR = this.ctx.createGain();
    fbL.gain.value = 0.38;
    fbR.gain.value = 0.38;
    const panL = this.ctx.createStereoPanner();
    const panR = this.ctx.createStereoPanner();
    panL.pan.value = -0.65;
    panR.pan.value = 0.65;

    this.synthBus.connect(this.eqLow);
    this.synthBus.connect(delaySend);
    delaySend.connect(this.delayL);
    this.delayL.connect(panL);
    panL.connect(this.eqLow);
    this.delayL.connect(fbL);
    fbL.connect(this.delayR);
    this.delayR.connect(panR);
    panR.connect(this.eqLow);
    this.delayR.connect(fbR);
    fbR.connect(this.delayL);

    // The analyser is a terminal branch. Microphone audio must never
    // reach the speakers, even while the user plays synth pads.
    this.eqLow.connect(this.eqMid);
    this.eqMid.connect(this.eqHigh);
    this.eqHigh.connect(this.analyser);
    this.eqHigh.connect(this.masterGain);
    this.masterGain.connect(this.ctx.destination);

    // Continuous Arcane Harp voice
    this.harpOsc1 = this.ctx.createOscillator();
    this.harpOsc2 = this.ctx.createOscillator();
    this.harpOsc1.type = 'sawtooth';
    this.harpOsc2.type = 'triangle';
    this.harpFilter = this.ctx.createBiquadFilter();
    this.harpFilter.type = 'lowpass';
    this.harpFilter.frequency.value = 1800;
    this.harpFilter.Q.value = 4.5;
    this.harpGain = this.ctx.createGain();
    this.harpGain.gain.value = 0.0;
    this.harpOsc1.connect(this.harpFilter);
    this.harpOsc2.connect(this.harpFilter);
    this.harpFilter.connect(this.harpGain);
    this.harpGain.connect(this.synthBus);
    this.harpOsc1.start();
    this.harpOsc2.start();

    this.applyEq();
    this.started = true;
  }

  setVolume(v) {
    this.volume = Math.max(0, Math.min(1, v));
    if (this.masterGain && this.ctx) {
      this.masterGain.gain.setTargetAtTime(this.volume, this.ctx.currentTime, 0.02);
    }
    if (this.mediaEl && this.radioCorsFallback) {
      this.mediaEl.volume = this.volume;
    }
  }

  setEqBypassed(on) {
    this.eqBypassed = !!on;
    this.applyEq();
  }

  setEq(band, db) {
    this.eqDb[band] = Math.max(-12, Math.min(12, db));
    this.eqBypassed = false;
    this.applyEq();
  }

  applyEq() {
    if (!this.eqLow || !this.ctx) return;
    const t = this.ctx.currentTime;
    this.eqLow.gain.setTargetAtTime(this.eqBypassed ? 0 : this.eqDb.low, t, 0.03);
    this.eqMid.gain.setTargetAtTime(this.eqBypassed ? 0 : this.eqDb.mid, t, 0.03);
    this.eqHigh.gain.setTargetAtTime(this.eqBypassed ? 0 : this.eqDb.high, t, 0.03);
  }

  setGroove(idx) {
    this.grooveIndex = ((idx % GROOVES.length) + GROOVES.length) % GROOVES.length;
    if (this.sourceMode === 'synth') {
      this.nowPlaying = `Arcane Synth · ${GROOVES[this.grooveIndex].name}`;
    }
    this.estimatedBpm = GROOVES[this.grooveIndex].bpm;
  }

  setScale(idx) {
    this.scaleIndex = ((idx % SCALES.length) + SCALES.length) % SCALES.length;
  }

  setBeatEnabled(on) {
    this.beatEnabled = !!on;
    if (on) this.ensureContext();
  }

  get playing() {
    if (this.sourceMode === 'synth') return this.beatEnabled;
    if (this.sourceMode === 'mic') return !!this.micStream;
    return !!this.mediaEl && !this.mediaEl.paused && !this.mediaEl.ended;
  }

  cancelPendingInput() {
    this.pendingInput?.cancel?.();
    this.pendingInput = null;
  }

  stopMic() {
    this.micNode?.disconnect();
    this.micStream?.getTracks().forEach(track => track.stop());
    this.micNode = null;
    this.micStream = null;
  }

  stopExternalSources() {
    this.stopMic();
    if (this.releaseMedia) {
      this.releaseMedia();
      this.releaseMedia = null;
      this.mediaEl = null;
      this.radioCorsFallback = false;
      this.updateMediaSession(null);
    }
  }

  useSynth() {
    this.ensureContext();
    this.cancelPendingInput();
    this.stopExternalSources();
    this.sourceMode = 'synth';
    this.setGroove(this.grooveIndex);
    this.setBeatEnabled(true);
  }

  async useMic() {
    this.ensureContext();
    this.cancelPendingInput();
    if (this.micStream) return true;
    const request = this.pendingInput = {};
    let stream;
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: true, video: false });
      // A permission prompt can outlive the user's choice of input.
      if (request !== this.pendingInput) {
        stream.getTracks().forEach(track => track.stop());
        return false;
      }
      const node = this.ctx.createMediaStreamSource(stream);
      node.connect(this.analyser);
      this.stopExternalSources();
      this.micStream = stream;
      this.micNode = node;
      this.sourceMode = 'mic';
      this.beatEnabled = false;
      this.nowPlaying = 'Microphone';
      for (const track of stream.getTracks()) {
        track.onended = () => {
          if (this.micStream !== stream) return;
          this.stopMic();
          this.onPlaybackChange?.();
        };
      }
      return true;
    } catch (error) {
      stream?.getTracks().forEach(track => track.stop());
      if (request !== this.pendingInput) return false;
      throw error;
    } finally {
      if (request === this.pendingInput) this.pendingInput = null;
    }
  }

  useLocalFile(file) {
    return this.useMedia('file', file, file.name.replace(/\.[^.]+$/, ''));
  }

  useRadioUrl(url, label) {
    const stream = new URL(url);
    if (!['https:', 'http:'].includes(stream.protocol)) throw new Error('Expected a web stream URL');
    return this.useMedia('radio', stream.href, label || stream.hostname);
  }

  async useMedia(mode, source, title) {
    this.ensureContext();
    this.cancelPendingInput();
    // Stop listening immediately, even if loading the replacement takes time.
    if (this.micStream) {
      this.stopMic();
      this.onPlaybackChange?.();
    }

    const local = mode === 'file';
    const url = local ? URL.createObjectURL(source) : source;
    let el, node;
    const release = () => {
      node?.disconnect();
      el.onplay = el.onpause = el.onended = el.onerror = null;
      el.pause();
      el.removeAttribute('src');
      el.load();
      if (local) URL.revokeObjectURL(url);
    };
    const request = this.pendingInput = { cancel: release };

    try {
      // Prepare the next source separately. A decode or network failure
      // should leave a playing file, station or synth untouched.
      el = document.createElement('audio');
      el.crossOrigin = 'anonymous';
      el.loop = local;
      node = this.ctx.createMediaElementSource(el);
      el.src = url;
      try {
        await el.play();
      } catch (error) {
        if (request !== this.pendingInput) return false;
        if (local || error.name === 'NotAllowedError') throw error;
        // A station without CORS can play directly but cannot feed Web Audio.
        release();
        node = null;
        el = document.createElement('audio');
        el.volume = this.volume;
        el.src = url;
        await el.play();
      }
      if (request !== this.pendingInput) return false;
      node?.connect(this.eqLow);
      this.stopExternalSources();
      this.releaseMedia = release;
      this.mediaEl = el;
      this.radioCorsFallback = !node;
      if (!node) el.volume = this.volume;
      this.beatEnabled = false;
      this.sourceMode = mode;
      this.nowPlaying = local ? title : `Radio · ${title}`;
      el.onplay = el.onpause = el.onended = el.onerror = () => this.onPlaybackChange?.();
      this.updateMediaSession(title, local ? 'Local Audio · Vibe Vision' : 'Vibe Vision Radio');
      return true;
    } catch (error) {
      if (request !== this.pendingInput) return false;
      release();
      throw error;
    } finally {
      if (request === this.pendingInput) this.pendingInput = null;
    }
  }

  async togglePlayPause() {
    this.ensureContext();
    this.cancelPendingInput();
    if (this.sourceMode === 'synth') {
      this.setBeatEnabled(!this.beatEnabled);
    } else if (this.sourceMode === 'mic') {
      if (this.micStream) this.stopMic();
      else await this.useMic();
    } else if (this.playing) {
      this.mediaEl.pause();
    } else {
      await this.mediaEl.play();
    }
    return this.playing;
  }

  updateMediaSession(title, artist) {
    if (!('mediaSession' in navigator)) return;
    try {
      navigator.mediaSession.metadata = title ? new MediaMetadata({ title, artist, album: 'Vibe Vision Web' }) : null;
      navigator.mediaSession.setActionHandler('play', title ? () => this.mediaEl?.play().catch(() => {}) : null);
      navigator.mediaSession.setActionHandler('pause', title ? () => this.mediaEl?.pause() : null);
    } catch {}
  }

  // --- Procedural Synth Voices ---
  playKick(vel = 0.9, time = null) {
    this.ensureContext();
    const t = time ?? this.ctx.currentTime;
    const osc = this.ctx.createOscillator();
    const gain = this.ctx.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(148, t);
    osc.frequency.exponentialRampToValueAtTime(42, t + 0.13);
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.linearRampToValueAtTime(0.85 * vel, t + 0.004);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.34);
    osc.connect(gain);
    gain.connect(this.synthBus);
    osc.start(t);
    osc.stop(t + 0.36);
  }

  playSnare(vel = 0.85, time = null) {
    this.ensureContext();
    const t = time ?? this.ctx.currentTime;
    // Noise snap
    const src = this.ctx.createBufferSource();
    src.buffer = this.noiseBuffer;
    const bp = this.ctx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.value = 1850;
    bp.Q.value = 0.8;
    const ng = this.ctx.createGain();
    ng.gain.setValueAtTime(0.45 * vel, t);
    ng.gain.exponentialRampToValueAtTime(0.0001, t + 0.19);
    src.connect(bp);
    bp.connect(ng);
    ng.connect(this.synthBus);
    src.start(t);
    src.stop(t + 0.21);

    // Body tone
    const osc = this.ctx.createOscillator();
    const og = this.ctx.createGain();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(210, t);
    osc.frequency.exponentialRampToValueAtTime(125, t + 0.09);
    og.gain.setValueAtTime(0.32 * vel, t);
    og.gain.exponentialRampToValueAtTime(0.0001, t + 0.12);
    osc.connect(og);
    og.connect(this.synthBus);
    osc.start(t);
    osc.stop(t + 0.13);
  }

  playHat(vel = 0.7, time = null) {
    this.ensureContext();
    const t = time ?? this.ctx.currentTime;
    const src = this.ctx.createBufferSource();
    src.buffer = this.noiseBuffer;
    const hp = this.ctx.createBiquadFilter();
    hp.type = 'highpass';
    hp.frequency.value = 6800;
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(0.24 * vel, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.065);
    src.connect(hp);
    hp.connect(g);
    g.connect(this.synthBus);
    src.start(t);
    src.stop(t + 0.075);
  }

  playClap(vel = 0.85, time = null) {
    this.ensureContext();
    const t = time ?? this.ctx.currentTime;
    for (let k = 0; k < 3; k++) {
      const off = k * 0.012;
      const src = this.ctx.createBufferSource();
      src.buffer = this.noiseBuffer;
      const bp = this.ctx.createBiquadFilter();
      bp.type = 'bandpass';
      bp.frequency.value = 1450;
      bp.Q.value = 1.6;
      const g = this.ctx.createGain();
      g.gain.setValueAtTime(0.34 * vel, t + off);
      g.gain.exponentialRampToValueAtTime(0.0001, t + off + (k === 2 ? 0.22 : 0.035));
      src.connect(bp);
      bp.connect(g);
      g.connect(this.synthBus);
      src.start(t + off);
      src.stop(t + off + 0.24);
    }
  }

  playBassStep(step, vel = 0.55, time = null) {
    this.ensureContext();
    const t = time ?? this.ctx.currentTime;
    const scale = SCALES[this.scaleIndex].notes;
    const deg = [0, 0, 2, 0, 3, 2, 4, 2][step % 8];
    const midi = scale[deg % scale.length] - 24;
    const hz = midiToHz(midi);

    const osc = this.ctx.createOscillator();
    osc.type = 'sawtooth';
    osc.frequency.setValueAtTime(hz, t);
    const lp = this.ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.setValueAtTime(760, t);
    lp.frequency.exponentialRampToValueAtTime(160, t + 0.16);
    lp.Q.value = 4.0;
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(0.001, t);
    g.gain.linearRampToValueAtTime(0.32 * vel, t + 0.006);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.20);
    osc.connect(lp);
    lp.connect(g);
    g.connect(this.synthBus);
    osc.start(t);
    osc.stop(t + 0.22);
  }

  playChordPad(padIndex, vel = 0.85) {
    this.ensureContext();
    const t = this.ctx.currentTime;
    const scale = SCALES[this.scaleIndex].notes;
    const baseOffset = [0, 2, 4, 7][Math.max(0, Math.min(3, padIndex - 4))];
    const intervals = [0, 2, 4];

    for (const iv of intervals) {
      const midi = scale[(baseOffset + iv) % scale.length];
      const hz = midiToHz(midi);
      const osc = this.ctx.createOscillator();
      osc.type = iv === 2 ? 'triangle' : 'sawtooth';
      osc.frequency.setValueAtTime(hz, t);
      osc.detune.setValueAtTime((iv - 1) * 7, t);

      const lp = this.ctx.createBiquadFilter();
      lp.type = 'lowpass';
      lp.frequency.setValueAtTime(2800 * vel, t);
      lp.frequency.exponentialRampToValueAtTime(480, t + 0.72);
      lp.Q.value = 2.4;

      const g = this.ctx.createGain();
      g.gain.setValueAtTime(0.0001, t);
      g.gain.linearRampToValueAtTime(0.16 * vel, t + 0.014);
      g.gain.exponentialRampToValueAtTime(0.0001, t + 0.85);

      osc.connect(lp);
      lp.connect(g);
      g.connect(this.synthBus);
      osc.start(t);
      osc.stop(t + 0.9);
    }
  }

  triggerPad(padIndex, vel = 0.9) {
    this.ensureContext();
    if (padIndex === 0) this.playKick(vel);
    else if (padIndex === 1) this.playSnare(vel);
    else if (padIndex === 2) this.playHat(vel);
    else if (padIndex === 3) this.playClap(vel);
    else this.playChordPad(padIndex, vel);
  }

  setAirHarp(active, pitch01, filter01) {
    if (active) this.ensureContext();
    this.harpActive = active;
    if (!this.ctx || !this.harpGain) return;
    const t = this.ctx.currentTime;
    if (!active) {
      this.harpGain.gain.setTargetAtTime(0.0, t, 0.055);
      return;
    }
    const scale = SCALES[this.scaleIndex].notes;
    const idx = Math.max(0, Math.min(scale.length - 1, Math.floor(pitch01 * scale.length)));
    const hz = midiToHz(scale[idx] + 12);
    this.harpOsc1.frequency.setTargetAtTime(hz, t, 0.025);
    this.harpOsc2.frequency.setTargetAtTime(hz * 2.0, t, 0.025);
    this.harpFilter.frequency.setTargetAtTime(420 + filter01 * 4800, t, 0.03);
    this.harpGain.gain.setTargetAtTime(0.16, t, 0.025);
  }

  tick(dt, feelGain = 1.0, calmMode = false) {
    // 1. Step 16-step beat generator when active
    if (this.started && this.beatEnabled && this.sourceMode === 'synth') {
      const groove = GROOVES[this.grooveIndex];
      const stepDur = 60 / (groove.bpm * 4);
      this.stepTimer += dt;
      if (this.stepTimer >= stepDur) {
        this.stepTimer -= stepDur;
        const bit = 1 << this.currentStep;
        if (groove.kick & bit)  this.playKick(0.92);
        if (groove.snare & bit) this.playSnare(0.78);
        if (groove.hat & bit)   this.playHat(0.55);
        if (groove.bass & bit)  this.playBassStep(this.currentStep, 0.62);
        if (this.onStep) this.onStep(this.currentStep);
        this.currentStep = (this.currentStep + 1) % 16;
      }
    }

    // 2. Analyze live FFT or synthesize fallback motion before first user gesture
    const hasAudio = this.started && this.analyser && !(this.radioCorsFallback && this.playing);
    if (hasAudio) {
      this.analyser.getByteFrequencyData(this.freqRaw);
      this.analyser.getFloatTimeDomainData(this.waveRaw);
      const sr = this.ctx.sampleRate;
      const binCount = this.freqRaw.length;
      const nyq = sr * 0.5;

      // 48 log-spaced bands from 40 Hz to 16 kHz
      const minF = 40;
      const maxF = 16000;
      const ratio = Math.pow(maxF / minF, 1 / 48);
      for (let b = 0; b < 48; b++) {
        const f0 = minF * Math.pow(ratio, b);
        const f1 = f0 * ratio;
        const i0 = Math.max(1, Math.floor((f0 / nyq) * binCount));
        const i1 = Math.min(binCount - 1, Math.max(i0, Math.ceil((f1 / nyq) * binCount)));
        let sum = 0;
        for (let i = i0; i <= i1; i++) sum += this.freqRaw[i];
        const avg = (sum / ((i1 - i0 + 1) * 255));
        this.bands[b] = Math.min(1, Math.pow(avg, 0.85) * 1.35);
      }

      // Downsample waveform to 128 points
      const step = Math.floor(this.waveRaw.length / 128);
      for (let i = 0; i < 128; i++) this.waveform[i] = this.waveRaw[i * step] || 0;
    } else {
      // Gentle living breathing demo spectrum before first click or on CORS-restricted radio
      const now = performance.now() * 0.001;
      const pulse = Math.pow(0.5 + 0.5 * Math.sin(now * Math.PI * (this.estimatedBpm / 30)), 3);
      for (let b = 0; b < 48; b++) {
        const u = b / 47;
        const wave = 0.5 + 0.5 * Math.sin(now * (2.4 + u * 5.0) - b * 0.35);
        this.bands[b] = Math.min(1, (0.14 + 0.45 * pulse * (1 - u * 0.65) + 0.25 * wave * (0.4 + u * 0.6)));
      }
      for (let i = 0; i < 128; i++) {
        const x = (i / 127) * Math.PI * 4;
        this.waveform[i] = 0.35 * Math.sin(x + now * 7) * (0.4 + 0.6 * pulse) + 0.14 * Math.sin(x * 3 - now * 11);
      }
    }

    // Optional speaker sync delay buffer (0..300 ms)
    let activeBands = this.bands;
    if (this.syncDelayMs > 4) {
      const snap = new Float32Array(this.bands);
      this.bandHistory.push({ t: performance.now(), b: snap });
      const targetTime = performance.now() - this.syncDelayMs;
      while (this.bandHistory.length > 1 && this.bandHistory[1].t <= targetTime) {
        this.bandHistory.shift();
      }
      activeBands = this.bandHistory[0].b;
    } else if (this.bandHistory.length > 0) {
      this.bandHistory.length = 0;
    }

    // Smooth bands & compute Bass / Mid / Treble energies
    let bass = 0, mid = 0, treble = 0;
    const attack = Math.min(1, dt * 22);
    const decay = Math.min(1, dt * 7.5);
    for (let b = 0; b < 48; b++) {
      const raw = Math.min(1, activeBands[b] * feelGain);
      const rate = raw > this.smoothBands[b] ? attack : decay;
      this.smoothBands[b] += (raw - this.smoothBands[b]) * rate;
      if (b < 12) bass += this.smoothBands[b];
      else if (b < 30) mid += this.smoothBands[b];
      else treble += this.smoothBands[b];
    }
    bass /= 12;
    mid /= 18;
    treble /= 18;
    const loudness = Math.min(1, bass * 0.45 + mid * 0.35 + treble * 0.25);

    this.bassAvg += (bass - this.bassAvg) * Math.min(1, dt * 2.5);
    this.midAvg += (mid - this.midAvg) * Math.min(1, dt * 2.5);
    this.trebleAvg += (treble - this.trebleAvg) * Math.min(1, dt * 2.5);

    const nowMs = performance.now();
    const bassHit = !calmMode && bass > this.bassAvg * 1.32 && bass > 0.22 && (nowMs - this.lastBeatTime) > 260;
    const midHit = !calmMode && mid > this.midAvg * 1.38 && mid > 0.20;
    const trebleHit = !calmMode && treble > this.trebleAvg * 1.42 && treble > 0.16;

    if (bassHit) {
      const interval = nowMs - this.lastBeatTime;
      this.lastBeatTime = nowMs;
      if (interval > 280 && interval < 1200) {
        this.beatIntervals.push(interval);
        if (this.beatIntervals.length > 8) this.beatIntervals.shift();
        const avgMs = this.beatIntervals.reduce((a, b) => a + b, 0) / this.beatIntervals.length;
        let bpm = 60000 / avgMs;
        while (bpm < 80) bpm *= 2;
        while (bpm > 160) bpm *= 0.5;
        this.estimatedBpm = Math.round(bpm);
      }
    }

    this.features.bass = bass;
    this.features.mid = mid;
    this.features.treble = treble;
    this.features.loudness = loudness;
    this.features.pulse = bassHit ? 1 : Math.max(0, this.features.pulse - dt * 3.8);
    this.features.beat = bassHit;
    this.features.bassHit = bassHit;
    this.features.midHit = midHit;
    this.features.trebleHit = trebleHit;
    this.features.beatStrength = bassHit ? Math.min(1, (bass - this.bassAvg) * 3.0) : 0;
    this.features.bpm = this.sourceMode === 'synth' && this.beatEnabled ? GROOVES[this.grooveIndex].bpm : this.estimatedBpm;
    this.features.step = this.currentStep;

    return this.features;
  }
}
