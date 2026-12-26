import { show, preview, demoFrame, selectLook } from './showcase.js';
import { VibeAudioEngine } from './synth.js';

const $ = selector => document.querySelector(selector);
const renderer = preview($('.demo canvas'));
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const audio = new VibeAudioEngine();
let index = 0;
let visible = false;
let running = !reduced.matches;
let audible = false;
let frameId, lastFrame;
let lastDraw = 0;

function label(selector, title, icon) {
  const button = $(selector);
  button.setAttribute('aria-label', title);
  button.title = title;
  button.querySelector('use').setAttribute('href', 'assets/icons.svg#' + icon);
}

function changeScene(step) {
  index = (index + step + show.length) % show.length;
  const scene = show[index];
  renderer.time = 0;
  selectLook(renderer, scene);
  $('#preview-title').textContent = scene.name;
  $('.art img').alt = scene.desc;
  $('#preview-title').href = $('#launch').href = scene.url;
  renderer.render(demoFrame(0), 0);
  $('.art').classList.add('ready');
}

function loop(now) {
  const dt = Math.min(.1, Math.max(0, now - lastFrame) / 1000);
  lastFrame = now;
  const features = audible ? audio.tick(dt, .8, true) : null;
  // Check audio on every frame even when the visual update is skipped.
  if (now - lastDraw >= 40) {
    const elapsed = Math.min(.09, (now - lastDraw) / 1000);
    lastDraw = now;
    renderer.render(features || demoFrame(renderer.time), elapsed);
  }
  frameId = requestAnimationFrame(loop);
}

function update() {
  cancelAnimationFrame(frameId);
  const active = running && visible && !document.hidden && !$('#cinema').open;
  if (audio.started) {
    audio.setBeatEnabled(active && audible);
    audio.setVolume(active && audible ? .32 : 0);
  }
  if (active) {
    lastFrame = lastDraw = performance.now();
    frameId = requestAnimationFrame(loop);
  }
  if (running) label('#motion', 'Pause animation', 'pause');
  else label('#motion', 'Play animation', 'play');
  if (audible) label('#audio', 'Mute synth', 'sound');
  else label('#audio', 'Unmute synth', 'mute');
}

$('#next').onclick = () => changeScene(1);
$('#previous').onclick = () => changeScene(-1);
$('#motion').onclick = () => {
  running = !running;
  update();
};
$('#audio').onclick = () => {
  if (!audible) {
    audio.ensureContext();
    running = true;
  }
  audible = !audible;
  update();
};
reduced.addEventListener('change', () => {
  if (reduced.matches) { running = false; update(); }
});
document.addEventListener('visibilitychange', update);
new MutationObserver(update).observe($('#cinema'), {attributes:true, attributeFilter:['open']});
new IntersectionObserver(entries => {
  visible = entries[0].isIntersecting;
  update();
}).observe($('.demo'));
changeScene(0);
update();
$('.transport').hidden = false;
