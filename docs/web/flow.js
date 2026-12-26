// Project a rolling sheet of light onto a particle buffer. The same instrument
// supplies the interactive Mobius scene and the silent landing-page preview.
const TAU = 2 * Math.PI;
const {sin, cos, floor} = Math;
const spectrum = [
  [36, 122, 255], [110, 56, 255], [175, 52, 255],
  [255, 35, 144], [255, 78, 51], [255, 132, 39],
];

export function drawFlow(data, width, height, t, {
  energy = 0, pitch = 0, yaw = 0, zoom = 1, colors = spectrum, bands
} = {}) {
  data.fill(0xff000000);
  const buf = new Uint8ClampedArray(data.buffer);
  let seed = 13907;
  function random() {
    seed = Math.imul(1664525, seed) + 1013904223 | 0;
    return (seed >>> 0) / 4294967296;
  }
  function dot(x, y, light) {
    if (x < 0 || y < 0 || x >= width - 1 || y >= height - 1) return;
    const ix = floor(x), iy = floor(y);
    const dx = x - ix, dy = y - iy;
    const p = 4 * (ix + iy * width);
    add(p, light * (1 - dx) * (1 - dy));
    add(p + 4, light * dx * (1 - dy));
    add(p + width * 4, light * (1 - dx) * dy);
    add(p + width * 4 + 4, light * dx * dy);
  }
  let r, g, b;
  function add(p, l) {
    buf[p] += r * l;
    buf[p+1] += g * l;
    buf[p+2] += b * l;
  }
  const scale = Math.min(width * .244, height * .287) * zoom;
  const tilt = -.44 + .07 * sin(t * .22);
  const incline = .62 + .08 * sin(t * .36) + pitch;
  const cy = cos(yaw), sy = sin(yaw), ct = cos(tilt), st = sin(tilt);
  const ci = cos(incline), si = sin(incline);
  const count = Math.min(380, Math.round(width * .32));
  const phase = 1.29 + .4 * sin((t - 4.05)*.8);
  const strands = Math.round(Math.min(166, Math.max(68, width * .102)));
  for (let line = 0; line < strands; line++) {
    const v = 2 * (line / (strands - 1)) - 1;
    const side = v + (random() - .5) / strands;
    const ray = random();
    const power = (.38 + 1.18 * ray ** 5) * (.58 + .7 * side * side);
    const wobble = random() * 6;
    const noise = random() ** 7;
    let prevX, prevY;
    for (let i = 0; i <= count; i++) {
      const u = i / count * TAU;
      const a = u + .07 * sin(5*u - phase);
      const twist = .5*a + .32 * sin(a * 3 - phase) + phase + .5;
      const coord = side * sin(a * .5);
      const wave = .025 * sin(13.5*a - t*.43 + coord*5) + .018 * sin(20.5*a - phase - coord*6);
      const w = side * (.69 + .09 * sin(4*a + phase) + .07 * sin(3*a - t*.3)) + wave;
      const freq = i / count * 48;
      const mix = freq - floor(freq);
      const band = bands ? bands[floor(freq) % 48] * (1-mix) + bands[(floor(freq)+1) % 48] * mix : 0;
      const rad = 1 + energy * .11 + .075 * sin(3*a + phase) + w * cos(twist)
        + .07 * sin(coord*4 + a * 4 - t * .4) + noise * .05 * sin(a * 9 + wobble) + band * .13;
      const x = rad * cos(a), z = rad * sin(a);
      const y = w * sin(twist) + .18 * sin(a*2 + phase) + .08 * cos(a*5 - coord*4 + phase);
      const xx = x*cy - z*sy, zz = x*sy + z*cy;
      const yy = y*ci + zz*si;
      const depth = zz*ci - y*si;
      const k = scale / (1 - depth * .12);
      const px = width * .5 + k * (xx*ct - yy*st) * 1.20;
      const py = height * .508 + k * (yy*ct + xx*st);
      const color = Math.min(.999, Math.max(0, .46 + .41 * x - .07 * y + .09 * coord)) * (colors.length - 1);
      const j = floor(color), f = color-j;
      r = colors[j][0] * (1-f) + colors[j+1][0] * f;
      g = colors[j][1] * (1-f) + colors[j+1][1] * f;
      b = colors[j][2] * (1-f) + colors[j+1][2] * f;
      if (i) {
        const dx = px - prevX, dy = py - prevY;
        const steps = Math.ceil(Math.max(Math.abs(dx), Math.abs(dy)));
        const light = power * (.85 + depth * .36);
        for (let n = 0; n < steps; n++) {
          dot(prevX + dx*n/steps, prevY + dy*n/steps, light);
        }
      }
      prevX = px;
      prevY = py;
      const dust = random() ** 6 * 1.45 + .02;
      const dx = k * dust * (random() - .5);
      const dy = k * dust * (random() - .5);
      dot(px + dx, py + dy, .32 + random() ** 5 * 4.5);
    }
  }
}

// Use a downsampled copy for the bloom, and reuse both surfaces between frames.
export class FlowSurface {
  constructor(width) {
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = Math.round(width * .68);
    this.ctx = canvas.getContext('2d');
    this.frame = this.ctx.createImageData(width, canvas.height);
    this.pixels = new Uint32Array(this.frame.data.buffer);
    const small = document.createElement('canvas');
    small.width = width >> 2;
    small.height = canvas.height >> 2;
    this.glow = small.getContext('2d');
  }

  draw(ctx, cx, cy, width, time, options) {
    const {canvas} = this.ctx;
    drawFlow(this.pixels, canvas.width, canvas.height, time, options);
    this.ctx.putImageData(this.frame, 0, 0);
    const small = this.glow.canvas;
    this.glow.drawImage(canvas, 0, 0, small.width, small.height);
    this.ctx.globalCompositeOperation = 'lighter';
    this.ctx.filter = 'blur(4px)';
    this.ctx.drawImage(small, 0, 0, canvas.width, canvas.height);
    this.ctx.filter = 'blur(16px)';
    this.ctx.drawImage(small, 0, 0, canvas.width, canvas.height);
    this.ctx.filter = 'none';
    const height = width * canvas.height / canvas.width;
    ctx.drawImage(canvas, cx - width/2, cy - height/2, width, height);
  }
}
