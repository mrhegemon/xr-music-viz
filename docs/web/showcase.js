import { VibeSceneRenderer, SCENES, PALETTES } from './scenes.js';

// Each tile launches the same scene and palette as its artwork.
const looks = {
  mobius: 'Synthwave', pulsar: 'Aurora', laser: 'Ocean', totem: 'Ember',
  meadow: 'Aurora', chandelier: 'Synthwave', crown: 'Ember', vinyl: 'Aurora',
  radar: 'Ocean', ducks: 'Ocean', mandel: 'Synthwave', marble: 'Aurora',
};
export const show = Object.entries(looks).map(([id, palette]) => {
  const scene = SCENES.find(s => s.id === id);
  return {...scene, palette, url: 'play.html?scene=' + id + '&palette=' + palette.toLowerCase()};
});

// A smooth input for silent previews. No stream, device or AudioContext needed.
export function demoFrame(t) {
  const bands = Float32Array.from({length:48}, (_, i) => {
    const u = i / 48;
    return .09 + .27 * Math.sin(6*u + t)**2 + .25 * Math.cos(14*u - t*1.6)**2
      + .12 * Math.cos(i*1.72 + t*3)**2;
  });
  const waveform = Float32Array.from({length:128}, (_,i) => .21*Math.cos(i*.32+t*6) + .15*Math.sin(i*.12+t));
  return { bands, waveform, loudness: .4, bass: .24 + .11*Math.sin(t*2), mid: .34, treble: .29, pulse: 0 };
}

export function selectLook(renderer, look) {
  renderer.sceneIndex = SCENES.findIndex(s => s.id === look.id);
  renderer.paletteIndex = PALETTES.findIndex(p => p.name === look.palette);
  const pitch = {pulsar: .44, vinyl: .62, crown: .45, ducks: .5};
  renderer.pitch = renderer.targetPitch = pitch[look.id] ?? .24;
  renderer.yaw = renderer.targetYaw = look.id === 'pulsar' ? -.21 : .25;
  renderer.zoom = renderer.targetZoom = ({pulsar: 1.04, totem: 1.04, meadow: 1.1, chandelier: 1, crown: .92, mandel: 1.14})[look.id] || 1;
  if (look.id === 'pulsar') {
    renderer.pulsarRows.forEach((row,i) => row.set(demoFrame(renderer.time - i*.05).bands));
  }
}

export function preview(canvas) {
  const renderer = new VibeSceneRenderer(canvas, true);
  renderer.calmMode = true;
  return renderer;
}
