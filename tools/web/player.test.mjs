// Run with Node 22+ via `node --test tools/web/player.test.mjs`.
// No browser, audio device, network requests or media files are used.
import assert from 'node:assert/strict';
import test from 'node:test';
import { VibeAudioEngine } from '../../docs/web/synth.js';

const node = () => ({
  outputs: [],
  connect(next) { this.outputs.push(next); },
  disconnect() { this.outputs.length = 0; },
  gain: { setTargetAtTime(value) { this.value = value; } },
  frequency: {}, delayTime: {}, pan: {}, Q: {},
  start() {},
});

class MockContext {
  sampleRate = 48000;
  destination = node();
  createBuffer() { return { getChannelData: () => [] }; }
  createGain = node;
  createDelay = node;
  createStereoPanner = node;
  createOscillator = node;
  createBiquadFilter = node;
  createAnalyser = node;
  createMediaStreamSource = node;
  createMediaElementSource(el) { return el.audioNode = node(); }
}

globalThis.window = { AudioContext: MockContext };
globalThis.document = {
  createElement: () => ({
    paused: true,
    async play() { this.paused = false; },
    pause() { this.paused = true; },
    removeAttribute(name) { delete this[name]; },
    load() {},
  }),
};

function mockMic() {
  const track = { stopped: false, stop() { this.stopped = true; } };
  const stream = { getTracks: () => [track] };
  navigator.mediaDevices = { getUserMedia: async () => stream };
  return { stream, track };
}

const file = () => new File([], 'example.wav');

test('microphone has no speaker path and pausing releases its track', async () => {
  const audio = new VibeAudioEngine();
  const { track } = mockMic();
  await audio.useMic();
  assert.deepEqual(audio.micNode.outputs, [audio.analyser]);
  assert.deepEqual(audio.analyser.outputs, []);
  assert.ok(audio.eqHigh.outputs.includes(audio.masterGain));
  assert.equal(await audio.togglePlayPause(), false);
  assert.equal(track.stopped, true);
  const resumed = mockMic();
  assert.equal(await audio.togglePlayPause(), true);
  audio.useSynth();
  assert.equal(resumed.track.stopped, true);
  assert.equal(audio.beatEnabled, true);
});

test('permission denial preserves the current source and late grants are discarded', async () => {
  const audio = new VibeAudioEngine();
  const { stream, track } = mockMic();
  navigator.mediaDevices.getUserMedia = async () => { throw new Error('denied'); };
  await assert.rejects(audio.useMic(), /denied/);
  assert.equal(audio.sourceMode, 'synth');
  assert.equal(audio.playing, true);
  const prompt = Promise.withResolvers();
  navigator.mediaDevices.getUserMedia = () => prompt.promise;
  const pending = audio.useMic();
  await audio.useLocalFile(file());
  prompt.resolve(stream);
  assert.equal(await pending, false);
  assert.equal(track.stopped, true);
  assert.equal(audio.sourceMode, 'file');
  assert.equal(audio.playing, true);
});

test('failed file keeps previous audio and switching to the mic releases the file', async t => {
  const audio = new VibeAudioEngine();
  const revoke = t.mock.method(URL, 'revokeObjectURL');
  await audio.useLocalFile(file());
  const first = audio.mediaEl;
  const original = document.createElement;
  t.mock.method(document, 'createElement', () => ({
    ...original(),
    async play() { throw new Error('invalid file'); },
  }));
  await assert.rejects(audio.useLocalFile(file()), /invalid file/);
  assert.equal(audio.mediaEl, first);
  assert.equal(audio.playing, true);
  assert.equal(revoke.mock.callCount(), 1);
  mockMic();
  await audio.useMic();
  assert.equal(first.paused, true);
  assert.equal(first.src, undefined);
  assert.equal(revoke.mock.callCount(), 2);
  assert.equal(audio.mediaEl, null);
  await audio.togglePlayPause();
  assert.equal(first.paused, true);
});

test('a non-CORS fallback cannot bypass the graph for later files', async t => {
  const audio = new VibeAudioEngine();
  const original = document.createElement;
  t.mock.method(document, 'createElement', () => ({
    ...original(),
    async play() {
      if (this.src.startsWith('https:') && this.crossOrigin) throw new Error('CORS');
      this.paused = false;
    },
  }));
  await audio.useRadioUrl('https://example.invalid/station');
  const fallback = audio.mediaEl;
  assert.equal(audio.radioCorsFallback, true);
  await audio.useLocalFile(file());
  assert.equal(fallback.paused, true);
  assert.equal(audio.radioCorsFallback, false);
  assert.deepEqual(audio.mediaEl.audioNode.outputs, [audio.eqLow]);
  assert.equal(await audio.togglePlayPause(), false);
  assert.equal(await audio.togglePlayPause(), true);
});

test('EQ bypass silences gain changes while preserving slider settings', () => {
  const audio = new VibeAudioEngine();
  audio.ensureContext();
  audio.setEq('low', 5);
  assert.equal(audio.eqLow.gain.value, 5);
  audio.setEqBypassed(true);
  assert.equal(audio.eqLow.gain.value, 0);
  audio.setEqBypassed(false);
  assert.equal(audio.eqLow.gain.value, 5);
});
