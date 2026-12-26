// Run with Node 22+ via `node --test tools/web/player.test.mjs`.
// No browser, audio device, network requests or media files are used.
import assert from 'node:assert/strict';
import test from 'node:test';
import { VibeAudioEngine } from '../../docs/web/synth.js';
import { bindXrGestures } from '../../docs/web/xr-gestures.js';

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

function xrFixture() {
  const handlers = new Map();
  const session = {
    visibilityState: 'visible',
    addEventListener(type, handler) { handlers.set(type, handler); },
  };
  const joint = {};
  const hand = { handedness: 'right', hand: new Map([['index-finger-tip', joint]]) };
  const grip = { handedness: 'right', gripSpace: {} };
  const viewer = { transform: { position: { x: 0, y: 1.5, z: 0 }, matrix: [0, 0, -1] } };
  const space = {};
  const pose = { transform: { position: { x: 0, y: 1.3, z: -0.2 } } };
  const frame = {
    getJointPose(j, s) { assert.equal(j, joint); assert.equal(s, space); return pose; },
    getPose(g, s) { assert.equal(g, grip.gripSpace); assert.equal(s, space); return pose; },
  };
  const notes = [], steps = [];
  const audio = { sourceMode: 'synth', setAirHarp(...args) { notes.push(args); } };
  const update = bindXrGestures(session, space, audio, direction => steps.push(direction), () => audio.pointer);
  const emit = (type, inputSource, timeStamp = 0) => handlers.get(type)({ inputSource, timeStamp, removed: [inputSource] });
  return { emit, session, hand, grip, audio, notes, steps, pose, frame, tick: t => update(t, frame, viewer) };
}

test('WebXR commits one step per quick select and none after cancellation', () => {
  const { emit, hand, grip, steps, notes } = xrFixture();
  for (const source of [{ handedness: 'left' }, hand]) {
    emit('selectstart', source);
    emit('select', source, 140);
    emit('selectend', source);
    emit('select', source, 150);
  }
  emit('selectstart', grip);
  emit('selectend', grip);
  assert.deepEqual(steps, [-1, 1]);
  assert.deepEqual(notes, []);
});

test('WebXR right pinch and trigger hold modulate a head-relative harp without a chord on release', () => {
  for (const input of ['hand', 'grip']) {
    const xr = xrFixture();
    const source = xr[input];
    xr.emit('selectstart', source);
    xr.tick(279);
    assert.equal(xr.notes.length, 0);
    xr.tick(280);
    assert.equal(xr.notes[0][0], true);
    assert.ok(Math.abs(xr.notes[0][1] - 0.2) < 0.001);
    assert.ok(Math.abs(xr.notes[0][2] - 0.72) < 0.001);
    xr.pose.transform.position = { x: 0, y: 2, z: 1 };
    xr.tick(310);
    assert.deepEqual(xr.notes[1], [true, 1, 0]);
    xr.emit('select', source, 350);
    xr.emit('selectend', source);
    assert.equal(xr.notes.length, 3);
    assert.equal(xr.notes.at(-1)[0], false);
    assert.deepEqual(xr.steps, []);
  }
});

test('WebXR releases only its own note on tracking, source, visibility or session loss', () => {
  for (const cause of ['tracking', 'audio', 'visibilitychange', 'inputsourceschange', 'end', 'pointer']) {
    const xr = xrFixture();
    xr.emit('selectstart', xr.hand);
    xr.tick(300);
    if (cause === 'tracking') xr.frame.getJointPose = () => null;
    else if (cause === 'audio') xr.audio.sourceMode = 'mic';
    else if (cause === 'pointer') xr.audio.pointer = true;
    else {
      if (cause === 'visibilitychange') xr.session.visibilityState = 'visible-blurred';
      xr.emit(cause, xr.hand);
    }
    xr.tick(320);
    xr.emit('select', xr.hand, 360);
    assert.deepEqual(xr.notes.map(note => note[0]), cause === 'pointer' ? [true] : [true, false], cause);
    assert.deepEqual(xr.steps, []);
  }
});

test('WebXR leaves external audio selected and cannot start the harp over it', () => {
  const xr = xrFixture();
  xr.audio.sourceMode = 'file';
  xr.emit('selectstart', xr.grip);
  xr.tick(350);
  xr.emit('selectend', xr.grip);
  assert.deepEqual(xr.notes, []);
  assert.equal(xr.audio.sourceMode, 'file');
});
