import { FlowSurface } from './flow.js';

// Vibe Vision Web — Interactive 3D Visual Engine
// 12 signature scenes across all 6 Vibe Vision groups + 6 palettes + Eldritch hand mandalas & ember sparks

export const PALETTES = [
  { name: 'Synthwave', colors: ['#ff3ec9', '#ff9b42', '#52e5ff', '#8f63ff'], bgDark: ['#040408', '#0f0a20'], bgLight: ['#f4effb', '#e2d8f5'] },
  { name: 'Ocean',     colors: ['#3ef2d8', '#3da5ff', '#7c6eff', '#b3fff3'], bgDark: ['#030d16', '#062133'], bgLight: ['#ebf7fb', '#d5ecf5'] },
  { name: 'Ember',     colors: ['#ff5436', '#ffaa3b', '#ffe066', '#d62858'], bgDark: ['#130606', '#2a0f09'], bgLight: ['#fbf2ed', '#f5dfd4'] },
  { name: 'Aurora',    colors: ['#4bffa5', '#3ad9ff', '#b26bff', '#ff7ae2'], bgDark: ['#041012', '#0a1f28'], bgLight: ['#ecf9f5', '#dcf0f5'] },
  { name: 'Okabe-Ito', colors: ['#E69F00', '#56B4E9', '#009E73', '#CC79A7'], bgDark: ['#090a10', '#141724'], bgLight: ['#f3f4f7', '#e3e6ef'] },
  { name: 'Mono',      colors: ['#ffffff', '#cfd6e6', '#98a3b8', '#f5b34c'], bgDark: ['#06070a', '#13161e'], bgLight: ['#f4f5f8', '#dfe3ec'] },
];

export const SCENES = [
  { id: 'chandelier', name: 'Phosphor Chandelier', group: 'Mobiles',   desc: 'Signature 3-tier crystal fixture spinning live waveform trails' },
  { id: 'pulsar',     name: 'Pulsar Ridge',        group: 'Waves',     desc: 'Scrolling 3D topographic spectrum ridge lines' },
  { id: 'mobius',     name: 'Mobius Ridge',        group: 'Waves',     desc: 'Twisted 3D neon Möbius spectrum sculpture' },
  { id: 'laser',      name: 'Laser Hall',          group: 'Light',     desc: 'Sweeping volumetric-style neon concert laser canopy' },
  { id: 'crown',      name: 'Crown Bars',          group: 'Spectrum',  desc: '3D floating circular crown of 48 spectrum pillars' },
  { id: 'vinyl',      name: 'Vinyl Grooves',       group: 'Spectrum',  desc: 'Spinning 3D audio-reactive vinyl platter with glowing tonearm' },
  { id: 'radar',      name: 'Radar Sweep',         group: 'Spectrum',  desc: 'Rotating 3D polar sonar ring with persistent spectrum blips' },
  { id: 'totem',      name: 'Spectral Totem',      group: 'Mobiles',   desc: 'Stacked harmonic neon contour rings around a central spire' },
  { id: 'ducks',      name: 'Wave Ducks',          group: 'Creatures', desc: 'Rubber ducks surfing live 3D waves — ripple them with your pointer' },
  { id: 'mandel',     name: 'Mandelbulb Halo',     group: 'Fractals',  desc: 'Breathing 3D harmonic fractal crystal lattice & orbiting shards' },
  { id: 'marble',     name: 'Ink Marble',          group: 'Waves',     desc: 'Swirling iridescent fluid vortex driven by bass and treble' },
  { id: 'meadow',     name: 'Filament Meadow',     group: 'Creatures', desc: 'Bioluminescent tendrils bending toward your Eldritch cursor' },
];

function hexToRgb(hex) {
  const n = parseInt(hex.slice(1), 16);
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
}

function rgba(hex, a) {
  const [r, g, b] = hexToRgb(hex);
  return `rgba(${r},${g},${b},${a.toFixed(3)})`;
}

function lerpColor(hexA, hexB, t) {
  const [r1, g1, b1] = hexToRgb(hexA);
  const [r2, g2, b2] = hexToRgb(hexB);
  const r = Math.round(r1 + (r2 - r1) * t);
  const g = Math.round(g1 + (g2 - g1) * t);
  const b = Math.round(b1 + (b2 - b1) * t);
  return `rgb(${r},${g},${b})`;
}

export class VibeSceneRenderer {
  constructor(canvas, preview = false) {
    this.preview = preview;
    this.canvas = canvas;
    this.ctx = canvas.getContext('2d', { alpha: false });
    this.width = 1280;
    this.height = 720;
    this.dpr = Math.min(window.devicePixelRatio || 1, 2);

    this.sceneIndex = 0;
    this.paletteIndex = 0;
    this.lightTheme = false;
    this.calmMode = false;

    // 3D Orbit Camera
    this.yaw = 0.25;
    this.pitch = 0.24;
    this.targetYaw = 0.25;
    this.targetPitch = 0.24;
    this.zoom = 1.0;
    this.targetZoom = 1.0;
    this.time = 0;

    // Pointer & Eldritch Magic
    this.pointer = { x: 0.5, y: 0.5, active: false, down: false, harp: false };
    this.sparks = [];
    this.shockwaves = [];

    // Scene state buffers
    this.pulsarRows = Array.from({ length: 52 }, () => new Float32Array(48));
    this.pulsarTimer = 0;
    this.radarBlips = [];
    this.stars = Array.from({ length: 285 }, () => ({
      x: (Math.random() - 0.5) * 16,
      y: (Math.random() - 0.5) * 10,
      z: (Math.random() - 0.5) * 16,
      s: 0.6 + Math.random() * 1.8,
      p: Math.random() * Math.PI * 2,
    }));

    this.resize();
  }

  resize() {
    this.dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.width = this.preview ? 960 : window.innerWidth;
    this.height = this.preview ? 652 : window.innerHeight;
    if (this.preview) this.dpr = 1;
    this.canvas.width = Math.floor(this.width * this.dpr);
    this.canvas.height = Math.floor(this.height * this.dpr);
    this.ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
  }

  emitBurst(x, y, count = 18, color = '#ffc46a') {
    for (let i = 0; i < count; i++) {
      const a = Math.random() * Math.PI * 2;
      const sp = 55 + Math.random() * 210;
      this.sparks.push({
        x, y,
        vx: Math.cos(a) * sp,
        vy: Math.sin(a) * sp - 45,
        life: 0.55 + Math.random() * 0.65,
        maxLife: 1.2,
        size: 1.8 + Math.random() * 3.0,
        color,
      });
    }
    if (this.sparks.length > 260) this.sparks.splice(0, this.sparks.length - 260);
  }

  emitShockwave(x, y, color = '#ffc46a') {
    this.shockwaves.push({ x, y, r: 16, maxR: 160, life: 0.55, maxLife: 0.55, color });
  }

  // 3D perspective projection helper
  project(x, y, z) {
    const cy = Math.cos(this.yaw), sy = Math.sin(this.yaw);
    const cp = Math.cos(this.pitch), sp = Math.sin(this.pitch);

    const x1 = x * cy - z * sy;
    const z1 = x * sy + z * cy;
    const y2 = y * cp - z1 * sp;
    const z2 = y * sp + z1 * cp + 5.2 / this.zoom;

    if (z2 < 0.25) return null;
    const scale = this.focalLength / z2;
    return {
      x: this.width * 0.5 + x1 * scale,
      y: this.centerY - y2 * scale,
      scale,
      z: z2,
    };
  }

  paletteColor(t) {
    const cols = PALETTES[this.paletteIndex].colors;
    const u = ((t % 1) + 1) % 1;
    const scaled = u * (cols.length - 1);
    const i = Math.floor(scaled);
    const f = scaled - i;
    return lerpColor(cols[i], cols[Math.min(cols.length - 1, i + 1)], f);
  }

  render(features, dt) {
    this.time += dt;
    // Projection is called thousands of times per frame. Read layout just once.
    const styles = this.preview ? null : getComputedStyle(document.documentElement);
    const hudH = parseFloat(styles?.getPropertyValue('--hud-h')) || 0;
    const top = parseFloat(styles?.getPropertyValue('--hud-top-h')) || 0;
    const topPad = this.preview ? 0 : top + 24;
    const bottom = this.preview ? 0 : (hudH || (!document.body.classList.contains('started') ? Math.min(this.height * .35, 222) : 0)) + 22;
    this.usable = Math.max(110, this.height - topPad - bottom);
    this.centerY = topPad + this.usable / 2;
    this.focalLength = Math.min(this.width * .89, this.usable * 1.15);
    // Gentle organic idle drift + smooth orbit interpolation
    if (!this.pointer.down && !this.preview) {
      this.targetYaw += dt * 0.14;
    }
    this.yaw += (this.targetYaw - this.yaw) * Math.min(1, dt * 6);
    this.pitch += (this.targetPitch - this.pitch) * Math.min(1, dt * 6);
    this.zoom += (this.targetZoom - this.zoom) * Math.min(1, dt * 6);

    const ctx = this.ctx;
    const pal = PALETTES[this.paletteIndex];
    const [bgTop, bgBot] = this.lightTheme ? pal.bgLight : pal.bgDark;

    // 1. Atmospheric gradient backdrop + beat glow
    const grad = ctx.createRadialGradient(
      this.width * 0.5, this.height * 0.42, 20,
      this.width * 0.5, this.height * 0.5, Math.max(this.width, this.height) * 0.72
    );
    grad.addColorStop(0, this.preview ? "#000" : bgBot);
    grad.addColorStop(1, this.preview ? "#000" : bgTop);
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, this.width, this.height);

    if (!this.preview && !this.calmMode && features.pulse > 0.08) {
      ctx.fillStyle = rgba(pal.colors[0], features.pulse * (this.lightTheme ? 0.08 : 0.14));
      ctx.fillRect(0, 0, this.width, this.height);
    }

    // 2. Starfield + subtle floor rings
    if (!this.preview) this.drawSpaceFloor(ctx, features, pal);

    // 3. Active 3D scene
    const id = SCENES[this.sceneIndex].id;
    ctx.save();
    if (!this.lightTheme) ctx.globalCompositeOperation = 'lighter';
    switch (id) {
      case 'chandelier': this.drawChandelier(ctx, features, pal); break;
      case 'pulsar':     this.drawPulsarRidge(ctx, features, pal, dt); break;
      case 'mobius':     this.drawMobiusRidge(ctx, features, pal); break;
      case 'laser':      this.drawLaserHall(ctx, features, pal); break;
      case 'crown':      this.drawCrownBars(ctx, features, pal); break;
      case 'vinyl':      this.drawVinylGrooves(ctx, features, pal); break;
      case 'radar':      this.drawRadarSweep(ctx, features, pal, dt); break;
      case 'totem':      this.drawSpectralTotem(ctx, features, pal); break;
      case 'ducks':      this.drawWaveDucks(ctx, features, pal); break;
      case 'mandel':     this.drawMandelbulb(ctx, features, pal); break;
      case 'marble':     this.drawInkMarble(ctx, features, pal); break;
      case 'meadow':     this.drawFilamentMeadow(ctx, features, pal); break;
    }
    ctx.restore();

    // 4. Doctor Strange Eldritch Cursor Mandala, Shockwaves & Ember Sparks
    this.drawEldritchOverlay(ctx, features, dt);
  }

  drawSpaceFloor(ctx, features, pal) {
    // Stars
    for (const s of this.stars) {
      const p = this.project(s.x, s.y + 0.5, s.z);
      if (!p) continue;
      const tw = 0.35 + 0.65 * (0.5 + 0.5 * Math.sin(this.time * 2.2 + s.p));
      ctx.fillStyle = this.lightTheme
        ? rgba(pal.colors[2], tw * 0.25)
        : `rgba(235,230,255,${(tw * 0.55).toFixed(3)})`;
      const r = Math.max(0.7, s.s * (p.scale / 180));
      ctx.beginPath();
      ctx.arc(p.x, p.y, r, 0, Math.PI * 2);
      ctx.fill();
    }

    if (["mobius", "laser", "pulsar", "meadow", "totem"].includes(SCENES[this.sceneIndex].id)) return;
    // Concentric subtle XR floor rings
    ctx.lineWidth = 1;
    for (let ring = 1; ring <= 5; ring++) {
      const rad = ring * 1.15;
      ctx.strokeStyle = rgba(pal.colors[0], (this.lightTheme ? 0.14 : 0.16) * (1 - ring * 0.14));
      ctx.beginPath();
      let started = false;
      for (let i = 0; i <= 48; i++) {
        const a = (i / 48) * Math.PI * 2;
        const p = this.project(Math.cos(a) * rad, -1.65, Math.sin(a) * rad);
        if (!p) continue;
        if (!started) { ctx.moveTo(p.x, p.y); started = true; }
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
  }

  // 1. Phosphor Chandelier — 3-tier crystal loops + live waveform phosphor ribbons + glowing drops
  drawChandelier(ctx, features, pal) {
    const tau = Math.PI * 2;
    const time = this.time;
    // A short trail follows each tier. Use one path per echo, with the
    // brightest strand passing through the anchors of the glass pendants.
    for (let layer = 0; layer < 3; layer++) {
      const radius = (1.55 - .43 * layer) * (1 + features.bass * .25);
      const level = .74 - layer * .55;
      const color = pal.colors[[0, 2, 1][layer]];
      const speed = [.43, -.66, .81][layer];
      const count = 36 - layer * 8;
      const steps = count * 4;
      const anchors = [];
      for (let trail = 8; trail >= 0; trail--) {
        ctx.strokeStyle = rgba(color, trail === 0 ? .95 : .32 - trail*.031);
        ctx.lineWidth = trail === 0 ? 1.9 : 1.1;
        ctx.shadowBlur = trail === 0 ? 12 : 0;
        ctx.shadowColor = color;
        ctx.beginPath();
        for (let i = 0; i < steps; i++) {
          const u = i / steps;
          const a = tau * u + time * speed - trail * .048;
          const w = features.waveform[Math.floor(u * features.waveform.length)];
          const band = features.bands[(Math.floor(u*48) + layer*15) % 48];
          const r = radius + .12 * w + band * .15 + .1 * Math.sin(a*3 + time - trail*.35);
          const y = level + .14 * Math.sin(a*4 + time - trail*.36) + w*.18 + .012*trail;
          const x = Math.cos(a) * r, z = Math.sin(a) * r;
          const point = this.project(x, y, z);
          if (!point) continue;
          ctx.lineTo(point.x, point.y);
          if (!trail && !(i % 4)) {
            anchors.push({x,y,z,point,len:.32 + band*.45 + .1*Math.cos(6*a)});
          }
        }
        ctx.closePath();
        ctx.stroke();
      }
      ctx.shadowBlur = 0;
      for (const {x,y,z,point,len} of anchors) {
        const drop = this.project(x, y-len, z);
        if (!drop) continue;
        const size = Math.max(1.3, drop.scale * (.02 + .012*features.treble));
        const light = pal.colors[(layer+2)%4];
        ctx.lineWidth = .95;
        ctx.strokeStyle = rgba(light,.62);
        ctx.beginPath();
        ctx.moveTo(point.x, point.y);
        ctx.lineTo(drop.x, drop.y);
        ctx.stroke();
        for (const side of [-1,1]) {
          ctx.fillStyle = rgba(light,side > 0 ? .95 : .45);
          ctx.beginPath();
          ctx.moveTo(drop.x, drop.y - size*4);
          ctx.lineTo(drop.x + side*size, drop.y - size*.3);
          ctx.lineTo(drop.x, drop.y + size*2.6);
          ctx.fill();
        }
        ctx.fillStyle = this.lightTheme ? light : '#fff';
        ctx.fillRect(drop.x-.6,drop.y-size*2,1.2,size*2.5);
      }
    }
  }

  // 2. Pulsar Ridge — scrolling 3D topographic spectrum mountain range
  drawPulsarRidge(ctx, features, pal, dt) {
    this.pulsarTimer += dt;
    if (this.pulsarTimer >= 0.045) {
      this.pulsarTimer = 0;
      const recycled = this.pulsarRows.pop();
      for (let i = 0; i < 48; i++) recycled[i] = features.bands[i];
      this.pulsarRows.unshift(recycled);
    }

    const rows = this.pulsarRows.length;
    ctx.shadowBlur = 6;
    for (let r = rows - 1; r >= 0; r--) {
      const z = (r / (rows - 1) - 0.5) * 3.8;
      const row = this.pulsarRows[r];
      const fade = 1 - (r / rows) * 0.65;
      ctx.strokeStyle = this.paletteColor(r / rows);
      ctx.shadowColor = ctx.strokeStyle;
      ctx.globalAlpha = fade;
      ctx.lineWidth = r === 0 ? 3.0 : 1.7;
      ctx.beginPath();
      let started = false;
      for (let i = 0; i < 48; i++) {
        const u = i / 47;
        const x = (u - 0.5) * 5.7;
        const bell = Math.sin(u * Math.PI);
        const peak = Math.exp(-Math.pow((u-.42-.13*Math.sin(z*1.7))*7, 2));
        const y = -.74 + (row[i] * 1.18 + peak * .76 + .15*Math.sin(u*24 + z*4)) * (.25 + .75 * bell);
        const p = this.project(x, y, z);
        if (!p) continue;
        if (!started) { ctx.moveTo(p.x, p.y); started = true; }
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
    ctx.globalAlpha = 1;
  }

  // 3. Mobius Ridge — glowing twisted 3D Möbius spectrum ribbon
  drawMobiusRidge(ctx, features, pal) {
    const width = Math.min(this.width * 1.15, this.usable * 1.52);
    if (!this.flow) this.flow = new FlowSurface(this.preview ? 960 : 760);
    if (this.lightTheme) {
      // Convert light on black to pigment on paper, keeping the hue order.
      ctx.globalCompositeOperation = 'difference';
      if ('filter' in ctx) {
        ctx.filter = 'invert(1) hue-rotate(180deg)';
        ctx.globalCompositeOperation = 'multiply';
      }
    }
    this.flow.draw(ctx, this.width / 2, this.centerY, width, 4.05 + this.time * .36, {
      energy: features.bass, bands: features.bands,
      pitch: this.pitch - .24, yaw: this.yaw - .25, zoom: this.zoom,
      colors: this.paletteIndex === 0 ? undefined : pal.colors.map(hexToRgb),
    });
  }

  // 4. Laser Hall — nested perspective gates and long beams at the corners.
  drawLaserHall(ctx, features, pal) {
    const t = this.time;
    const n = 32;
    const focus = Math.min(this.width, this.usable) * this.zoom;
    const cx = this.width/2 + Math.sin(this.yaw - .25)*focus*.22;
    const cy = this.centerY + Math.sin(this.pitch - .24)*focus*.22;
    ctx.translate(cx, cy);
    ctx.rotate(.13 * Math.sin(this.yaw - .25));
    for (let i = n; i >= 0; i--) {
      const distance = i + 1 - (t * 1.35) % 1;
      const size = focus * 1.65 / (distance + 1);
      const k = features.bands[(i * 3) % 48];
      const c = pal.colors[Math.floor(i/6) % 3];
      const w = size * (1 + .07*k);
      const h = size*.65;
      ctx.strokeStyle = rgba(c, Math.min(1, (1-i/n)*(.5 + .5*k)));
      ctx.lineWidth = Math.max(.5, size * .01);
      ctx.shadowColor = c;
      ctx.shadowBlur = 14;
      ctx.beginPath();
      ctx.moveTo(-w, h);
      ctx.lineTo(-w, -.54*h);
      ctx.lineTo(-w*.68, -h);
      ctx.lineTo(w*.68, -h);
      ctx.lineTo(w, -.54*h);
      ctx.lineTo(w, h);
      ctx.closePath();
      ctx.stroke();
    }
    ctx.shadowBlur = 0;
    // Scattered light and shafts converge at the far end of the hall.
    const halo = ctx.createRadialGradient(0, 0, 1, 0, 0, focus * .62);
    halo.addColorStop(0, rgba(pal.colors[1], .54));
    halo.addColorStop(.25, rgba(pal.colors[2], .18));
    halo.addColorStop(1, rgba(pal.colors[0], 0));
    ctx.fillStyle = halo;
    ctx.fillRect(-this.width, -this.height, this.width*2, this.height*2);
    for (let i = 0; i < 1000; i++) {
      const depth = ((i*.618 + t * .15) % 1) ** 2;
      const x = (Math.sin(i*15.75) + .19 * Math.cos(i*1.8))*depth;
      const y = Math.cos(i*17.1)*.66*depth;
      const length = 2 + depth*9;
      ctx.strokeStyle = rgba(pal.colors[i%3], .52 * depth);
      ctx.beginPath();
      ctx.moveTo(x*focus,y*focus);
      ctx.lineTo(x*(focus + length), y*(focus + length));
      ctx.stroke();
    }
    for (let i = 0; i < 52; i++) {
      const side = i%2 === 0 ? 1 : -1;
      const offset = .22 + .42 * (i/51) + .04*Math.sin(3*t+i/3);
      const angle = (i%4 < 2 ? -1 : 1) * offset;
      ctx.strokeStyle = rgba(pal.colors[i % 3], .12 + features.bands[i%48]*.6);
      ctx.lineWidth = (i%6 === 1 ? 2 : .8);
      ctx.beginPath();
      ctx.moveTo(side*focus*.075, angle*focus*.075);
      ctx.lineTo(side*this.width, angle*this.width);
      ctx.stroke();
    }
  }

  // 5. Crown Bars — circular crown of 48 glowing 3D spectrum pillars
  drawCrownBars(ctx, features, pal) {
    const N = 48;
    const R = 1.8 + features.bass * 0.25;
    for (let i = 0; i < N; i++) {
      const a = (i / N) * Math.PI * 2 + this.time * 0.22;
      const b = features.bands[i];
      const x = Math.cos(a) * R;
      const z = Math.sin(a) * R;
      const h = .20 + b * 1.76;
      const p0 = this.project(x, -.74, z);
      const p1 = this.project(x, -.74 + h, z);
      if (!p0 || !p1) continue;
      ctx.strokeStyle = this.paletteColor(i / N);
      ctx.shadowBlur = 14;
      ctx.shadowColor = ctx.strokeStyle;
      ctx.lineWidth = Math.max(3, .064 * p0.scale);
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.moveTo(p0.x, p0.y);
      ctx.lineTo(p1.x, p1.y);
      ctx.stroke();
    }
    ctx.lineCap = 'butt';
  }

  // 6. Vinyl Grooves — spinning 3D audio-reactive vinyl record + glowing tonearm
  drawVinylGrooves(ctx, features, pal) {
    const tau = 2 * Math.PI;
    const spin = this.time * 1.05;
    const [mint, blue, violet, pink] = pal.colors;
    const radius = Math.min(this.width * .39, this.usable * .474) * this.zoom;
    ctx.translate(this.width / 2 - radius * .045, this.centerY + radius * .045);
    ctx.rotate(-.15 + .14 * Math.sin(this.yaw - .25));
    ctx.scale(radius, radius * (.62 + .2 * Math.sin(this.pitch)));
    ctx.globalCompositeOperation = 'source-over';

    const disc = (x, y, r, fill, line, width = .006) => {
      ctx.beginPath();
      ctx.arc(x, y, r, 0, tau);
      if (fill) { ctx.fillStyle = fill; ctx.fill(); }
      if (line) { ctx.strokeStyle = line; ctx.lineWidth = width; ctx.stroke(); }
    };
    // Stacked platter and stroboscope marks.
    ctx.shadowBlur = 16;
    ctx.shadowColor = violet;
    disc(0, .074, 1.008, '#17122e', violet, .012);
    ctx.shadowBlur = 0;
    ctx.setLineDash([.009, .016]);
    disc(0, .046, 1.006, null, mint, .023);
    ctx.setLineDash([]);
    disc(0, 0, 1, '#080917', mint, .009);
    const sheen = ctx.createConicGradient(spin * .18, 0, 0);
    for (let i = 0; i <= 16; i++) {
      sheen.addColorStop(i / 16, rgba([blue, mint, violet, pink][i % 4], [.08, .45, .12, .04, .08, .32, .08, .02][i % 8]));
    }
    disc(0, 0, .983, sheen);

    // A moving trace winds through each band of the pressing.
    ctx.globalCompositeOperation = 'lighter';
    for (let i = 0; i < 88; i++) {
      const u = i / 87;
      const b = features.bands[Math.floor(u * 47)];
      const r = .32 + .646 * u;
      const colour = this.paletteColor(.99 * u);
      ctx.strokeStyle = colour;
      ctx.lineWidth = i % 5 === 0 ? .0055 : .0025;
      ctx.globalAlpha = .18 + b * .69;
      ctx.beginPath();
      for (let j = 0; j <= 128; j++) {
        const a = j * tau / 128 + spin;
        const ripple = features.waveform[j % 128] * .038 + .032 * Math.sin(a * 5 - u * 14);
        const rr = r + ripple * b * Math.sin(u * Math.PI);
        ctx.lineTo(Math.cos(a) * rr, Math.sin(a) * rr);
      }
      ctx.closePath();
      ctx.stroke();
    }
    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
    const label = ctx.createLinearGradient(-.21, -.2, .2, .2);
    label.addColorStop(0, mint);
    label.addColorStop(.45, violet);
    label.addColorStop(1, pink);
    disc(0, 0, .298, label, '#ffffff');
    disc(0, 0, .24, null, '#100f30', .004);
    ctx.save();
    ctx.rotate(spin);
    ctx.setLineDash([.015, .012]);
    disc(0, 0, .265, null, '#13122b', .022);
    ctx.restore();
    disc(0, 0, .056, '#151530', '#e3f7ff');
    disc(0, -.014, .026, '#ffffff');

    // Counterweight, pivot and bent metal arm with a lit stylus.
    const x = .40 + .16 * Math.sin(this.time * .26 + .8);
    const y = .4 + .025 * features.mid;
    disc(.99, -.68, .155, '#080f22', violet, .014);
    disc(.99, -.68, .113, '#282a4b', mint, .009);
    ctx.lineJoin = ctx.lineCap = 'round';
    ctx.beginPath();
    ctx.moveTo(1.051, -.894);
    ctx.lineTo(.80, .095);
    ctx.lineTo(x, y);
    for (const [width, colour] of [[.094, '#09081c'], [.06, blue], [.022, '#e9ffff']]) {
      ctx.lineWidth = width;
      ctx.strokeStyle = colour;
      ctx.stroke();
    }
    disc(.99, -.68, .06, '#0c0d21', '#cfefff');
    ctx.translate(x, y);
    ctx.rotate(-.74);
    ctx.fillStyle = '#171527';
    ctx.fillRect(-.074, -.06, .195, .12);
    ctx.strokeStyle = pink;
    ctx.lineWidth = .012;
    ctx.strokeRect(-.074, -.06, .195, .12);
    ctx.shadowBlur = 18;
    ctx.shadowColor = pink;
    disc(-.08, 0, .021 + features.treble * .016, '#fff6ff', pink);
  }

  // 7. Radar Sweep — rotating polar sonar ring with persistent glowing blips
  drawRadarSweep(ctx, features, pal, dt) {
    const tau = Math.PI * 2;
    const [signal, blue, violet, white] = pal.colors;
    const radius = Math.min(this.width * .44, this.usable * .408) * this.zoom;
    const sweep = this.time * 1.6 + 2.93;
    ctx.translate(this.width / 2, this.centerY);
    ctx.scale(radius, radius * (.87 + .11 * Math.cos(this.pitch * 2)));
    ctx.rotate(.36 * Math.sin(this.yaw - .25));

    const ring = (r, colour, width, a = 0, b = tau) => {
      ctx.beginPath();
      ctx.arc(0, 0, r, a, b);
      ctx.strokeStyle = colour;
      ctx.lineWidth = width;
      ctx.stroke();
    };
    const wash = ctx.createRadialGradient(0, 0, 0, 0, 0, .855);
    wash.addColorStop(0, rgba(signal, .19));
    wash.addColorStop(.7, rgba(blue, .055));
    wash.addColorStop(1, rgba(blue, .22));
    ctx.beginPath();
    ctx.arc(0, 0, .855, 0, tau);
    ctx.fillStyle = wash;
    ctx.fill();
    for (let i = 1; i <= 10; i++) {
      ring(.085 * i, rgba(blue, i % 2 ? .24 : .58), i % 2 ? .002 : .004);
    }
    for (let i = 0; i < 192; i++) {
      const a = i / 192 * tau;
      const x = Math.cos(a), y = Math.sin(a);
      const b = features.bands[i % 48];
      ctx.beginPath();
      if (i % 8 === 0) {
        ctx.moveTo(x * .07, y * .07);
        ctx.lineTo(x * .855, y * .855);
      }
      const r = .89 + b * .125 + (i % 4 ? 0 : .014);
      ctx.moveTo(x * .868, y * .868);
      ctx.lineTo(x * r, y * r);
      ctx.lineWidth = i % 8 ? .009 : .004;
      ctx.strokeStyle = rgba(i % 8 ? violet : signal, .44 + .54 * b);
      ctx.stroke();
    }
    for (let i = 0; i < 8; i++) {
      const a = i * tau / 8 - this.time * .14;
      ring(1.015, rgba(blue, .73), .006, a, a + .64);
      ring(1.015, signal, .012, a + .03, a + .19);
    }
    // The fading fan and the blips share one polar clock so even the first
    // frame contains a complete sweep history at any refresh rate.
    const fan = ctx.createConicGradient(sweep, 0, 0);
    fan.addColorStop(0, rgba(signal, 0));
    fan.addColorStop(.69, rgba(signal, 0));
    fan.addColorStop(.92, rgba(signal, .17));
    fan.addColorStop(1, rgba(signal, .59));
    ctx.fillStyle = fan;
    ctx.beginPath();
    ctx.arc(0, 0, .853, 0, tau);
    ctx.fill();
    ctx.strokeStyle = white;
    ctx.lineWidth = .011;
    ctx.shadowColor = signal;
    ctx.shadowBlur = 12;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(Math.cos(sweep) * .859, Math.sin(sweep) * .859);
    ctx.stroke();
    ring(.043, signal, .014);
    ctx.shadowBlur = 0;
    for (let i = 0; i < 420; i++) {
      const a = i * 2.39996;
      const r = .105 + .702 * Math.sqrt((i * .41793) % 1);
      const age = ((sweep - a) % tau + tau) % tau;
      const b = features.bands[i % 48];
      const hit = i % 23 === 1;
      const energy = (.54 + b * .46) * (.23 + .77 * Math.exp(-age * .76));
      const size = hit ? .012 + .013 * energy : .0025 + .005 * energy;
      const x = Math.cos(a) * r, y = Math.sin(a) * r;
      ctx.fillStyle = rgba(hit ? white : signal, Math.min(1, energy * (hit ? 3 : 1.4)));
      ctx.beginPath();
      ctx.arc(x, y, size, 0, tau);
      ctx.fill();
      if (!hit) continue;
      ctx.save();
      ctx.translate(x, y);
      ring(size + .026 + .027 * Math.sin(age), rgba(signal, energy), .005);
      ring(size * 1.6, rgba(blue, energy * .46), size);
      ctx.restore();
    }
  }

  // 8. Spectral Totem — stacked harmonic neon rings along a vertical spire
  drawSpectralTotem(ctx, features, pal) {
    const pBot = this.project(0, -1.25, 0);
    const pTop = this.project(0, 1.45, 0);
    if (pBot && pTop) {
      ctx.strokeStyle = rgba(pal.colors[1], 0.8);
      ctx.lineWidth = 5;
      ctx.beginPath();
      ctx.moveTo(pBot.x, pBot.y);
      ctx.lineTo(pTop.x, pTop.y);
      ctx.stroke();
    }
    for (let i = 0; i < 520; i++) {
      const angle = i * 5.18 + this.time * .32;
      const y = ((i*.035 + this.time * .1) % 1 - .5) * 3.7;
      const r = 1.4 + .65*Math.sin(i*2) + .4 * Math.cos(y*3);
      const p = this.project(Math.cos(angle)*r,y,Math.sin(angle)*r);
      if (!p) continue;
      ctx.fillStyle = rgba(pal.colors[i%4], .55);
      ctx.fillRect(p.x,p.y,1.8,1.8);
    }
    const rings = 49;
    ctx.shadowBlur = 7;
    for (let r = 0; r < rings; r++) {
      const u = r / (rings - 1);
      const y = -1.3 + u * 2.65;
      const b = features.bands[Math.floor(u * 47)];
      const baseR = (.25 + Math.sin(u * Math.PI) * .91) * (.85 + b * .87);
      ctx.strokeStyle = this.paletteColor(.96 - .87 * u);
      ctx.shadowColor = ctx.strokeStyle;
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      for (let i = 0; i <= 48; i++) {
        const a = (i / 48) * Math.PI * 2 + this.time * (0.5 + u);
        const jag = 1 + 0.18 * b * Math.sin(a * 8 + this.time * 4);
        const p = this.project(Math.cos(a) * baseR * jag, y, Math.sin(a) * baseR * jag);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
  }

  // 9. Wave Ducks — interactive rubber ducks surfing live 3D waves!
  drawWaveDucks(ctx, features, pal) {
    const t = this.time;
    const tau = 2 * Math.PI;
    const size = Math.min(this.width * .88, this.usable * 1.16) * this.zoom;
    const cx = this.width / 2, cy = this.centerY + size * .055;
    const tilt = .315 + .106 * Math.sin(this.pitch);
    const orbit = .085 * Math.sin(this.yaw - .25);
    const px = this.pointer.x * this.width, py = this.pointer.y * this.height;

    // Mesh and swimmers use the same moving surface, including pointer waves.
    const water = (u, z) => {
      const x = cx + size * (u * (.812 + z * .24) + orbit * (.5 - z));
      const y = cy + size * (tilt * (z - .5) + orbit * u);
      const band = features.bands[Math.min(47, Math.floor((u + .5) * 48))];
      const swell = Math.sin(12 * u + 5 * z - 2.5 * t) * (.023 + band * .034)
        + Math.cos(28 * u - 9 * z + 2 * t) * .008;
      const d = this.pointer.active ? Math.hypot(x - px, y - py) / size : 0;
      const ripple = this.pointer.active ? Math.sin(69 * d - 9 * t) * Math.exp(-8 * d) * .064 : 0;
      return {x, y: y + (swell + ripple) * size};
    };
    for (let j = 0; j < 41; j++) {
      const z = j / 40;
      ctx.lineWidth = size * (j % 4 ? .0013 : .0022);
      ctx.strokeStyle = this.paletteColor(.08 + .68 * z);
      ctx.globalAlpha = .58 + .25 * Math.cos(20 * z + t);
      ctx.beginPath();
      for (let i = 0; i <= 96; i++) {
        const p = water(i / 96 - .5, z);
        ctx.lineTo(p.x, p.y);
        if ((i * 23 + j * 7) % 41 === 0) {
          const w = size * (.001 + .003 * Math.sin(4 * t + i) ** 2);
          ctx.fillStyle = pal.colors[3];
          ctx.fillRect(p.x, p.y - 4 * w, w, w);
        }
      }
      ctx.stroke();
    }
    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
    const ducks = [
      [-.29, .13, .061, 1], [.29, .16, .056, -1], [0, .55, .128, 1],
      [-.31, .81, .075, 1], [.285, .84, .073, -1],
    ];
    ducks.forEach(([u, depth, scale, facing], i) => {
      const p = water(u + .037 * Math.sin(t * .74 + i), depth);
      const r = size * scale;
      ctx.save();
      ctx.translate(p.x, p.y);
      ctx.scale(facing * r, r);
      const oval = (x, y, w, h, fill, angle = 0) => {
        ctx.fillStyle = fill;
        ctx.beginPath();
        ctx.ellipse(x, y, w, h, angle, 0, tau);
        ctx.fill();
      };
      oval(0, .016, 1.08, .21, '#090c30');
      ctx.strokeStyle = rgba(pal.colors[0], .84);
      ctx.lineWidth = .025;
      ctx.beginPath();
      ctx.ellipse(0, 0, 1.16 + .14 * features.bass, .26, 0, -.24, 3.37);
      ctx.stroke();
      ctx.rotate(.09 * Math.sin(2.6 * t + i));
      // The rounded tail and wing catch the same warm light as the head.
      const body = ctx.createLinearGradient(0, -1.16, 0, .06);
      body.addColorStop(0, '#fff579');
      body.addColorStop(.57, '#ffbd08');
      body.addColorStop(1, '#ef6d10');
      ctx.fillStyle = body;
      ctx.beginPath();
      ctx.moveTo(-1.05, -.99);
      ctx.bezierCurveTo(-.55, -.75, -.19, -1.21, .43, -.99);
      ctx.bezierCurveTo(1.07, -.88, 1.06, -.05, .29, .035);
      ctx.bezierCurveTo(-.61, .17, -.98, -.22, -1.05, -.99);
      ctx.fill();
      oval(-.25, -.47, .51, .266, '#ea7005', .18);
      oval(-.26, -.52, .52, .27, '#ffd02e', .18);
      oval(-.44, -.68, .20, .04, '#fff284', .07);
      const head = ctx.createRadialGradient(.24, -1.68, .04, .35, -1.47, .73);
      head.addColorStop(0, '#fff985');
      head.addColorStop(.65, '#ffc814');
      head.addColorStop(1, '#f18300');
      oval(.435, -1.29, .617, .609, head);
      oval(.185, -1.68, .16, .055, '#ffffbf', -.52);
      oval(.627, -1.38, .102, .126, '#171024');
      oval(.66, -1.424, .033, .039, '#fff');
      oval(.44, -1.13, .117, .051, '#ff8f23');
      oval(1.08, -1.03, .272, .115, '#c13b07', -.08);
      oval(1.1, -1.117, .308, .117, '#ff5505', -.087);
      oval(1.145, -1.176, .118, .025, '#ffa23a', -.09);
      ctx.restore();
    });
  }

  // 10. Mandelbulb Halo — breathing 3D harmonic crystal fractal shell
  drawMandelbulb(ctx, features, pal) {
    const tau = Math.PI * 2;
    // A Fibonacci lattice gives even coverage at the poles. Cache the
    // power-eight escape boundary, then move just the shell to the audio.
    if (!this.bulb) {
      const count = this.preview ? 22000 : 12500;
      this.bulb = new Float32Array(4 * count);
      for (let i = 0; i < count; i++) {
        const z = 1 - 2 * (i + .5) / count;
        const xy = Math.sqrt(1 - z * z);
        const x = Math.cos(i * 2.39996323) * xy;
        const y = Math.sin(i * 2.39996323) * xy;
        let inside = .55, outside = 1.19;
        for (let step = 0; step < 7; step++) {
          const r = (inside + outside) * .5;
          let a = x * r, b = y * r, c = z * r, len = r;
          for (let k = 0; k < 5 && len > 0 && len < 2; k++) {
            const plane = Math.sqrt(a * a + b * b);
            let ct = c / len, st = plane / len;
            let cp = plane ? a / plane : 1, sp = plane ? b / plane : 0;
            // Three double-angle steps multiply both angles by eight.
            for (let d = 0; d < 3; d++) {
              st *= 2 * ct;
              ct = 2 * ct * ct - 1;
              sp *= 2 * cp;
              cp = 2 * cp * cp - 1;
            }
            const power = len ** 8;
            a = power * st * cp + x * r;
            b = power * st * sp + y * r;
            c = power * ct + z * r;
            len = Math.sqrt(a * a + b * b + c * c);
          }
          if (len < 2) inside = r;
          else outside = r;
        }
        this.bulb.set([x * inside, y * inside, z * inside, inside], i * 4);
      }
    }

    const size = Math.min(this.width * .29, this.usable * .287) * this.zoom;
    const t = this.time;
    const angle = .6 * (this.yaw - .25) + t * .17;
    const ca = Math.cos(angle), sa = Math.sin(angle);
    const cp = Math.cos(this.pitch), sp = Math.sin(this.pitch);
    ctx.translate(this.width / 2, this.centerY);
    for (let orbit = 0; orbit < 3; orbit++) {
      ctx.save();
      ctx.rotate(-.43 + .16 * Math.sin(angle) + orbit * .085);
      const r = size * (1.388 + orbit * .07);
      ctx.strokeStyle = rgba(pal.colors[orbit], .42);
      ctx.lineWidth = size * .004;
      ctx.beginPath();
      ctx.ellipse(0, 0, r, .35 * r, 0, 0, tau);
      ctx.stroke();
      ctx.fillStyle = pal.colors[orbit];
      for (let i = 0; i < 125; i++) {
        const a = i * 2.39996 + t * (.31 + orbit * .12);
        const scatter = 1 + .028 * Math.sin(i * 8 + t);
        const w = (i % 18 ? .008 : .024) * size;
        ctx.fillRect(Math.cos(a) * r * scatter, Math.sin(a) * .35 * r * scatter, w, w);
      }
      ctx.restore();
    }
    // Group by colour to avoid changing paint for every particle.
    const tones = [pal.colors[3], pal.colors[2], pal.colors[0], pal.colors[1]];
    const pulse = .94 + features.bass * .105;
    for (let j = 0; j < tones.length; j++) {
      ctx.fillStyle = tones[j];
      for (let i = 0; i < this.bulb.length; i += 4) {
        const radius = this.bulb[i + 3];
        if (Math.max(0, Math.min(3, Math.floor((radius - .715) * 10))) !== j) continue;
        const x = this.bulb[i], y = this.bulb[i + 1], z = this.bulb[i + 2];
        const depth = (x * sa + z * ca) * cp + y * sp;
        const energy = features.bands[Math.floor((z + 1.2) * 20)];
        const scale = size * (pulse + .076 * energy) / (1 + .12 * depth);
        const width = Math.max(.68, (.006 + .0042 * (1 - depth) + .002 * energy) * size * (this.preview ? 1 : 1.35));
        ctx.globalAlpha = Math.min(1, .12 + .54 * Math.max(0, -depth) + .25 * energy);
        ctx.fillRect((x * ca - z * sa) * scale, (y * cp - (x * sa + z * ca) * sp) * scale, width, width);
      }
    }
  }

  // 11. Ink Marble — swirling iridescent multi-band fluid vortex
  drawInkMarble(ctx, features, pal) {
    const ribbons = 16;
    for (let r = 0; r < ribbons; r++) {
      const u = r / ribbons;
      const b = features.bands[(r * 3) % 48];
      ctx.strokeStyle = this.paletteColor((u + this.time * 0.05) % 1);
      ctx.lineWidth = 2.2 + b * 4.5;
      ctx.beginPath();
      for (let i = 0; i <= 64; i++) {
        const t = i / 64;
        const a = t * Math.PI * 4 + u * Math.PI * 2 + this.time * (0.45 + u * 0.4);
        const rad = 0.25 + t * (1.85 + features.bass * 0.5);
        const swirl = Math.sin(a * 2 + this.time) * 0.35 * b;
        const p = this.project(Math.cos(a) * rad + swirl, (u - 0.5) * 1.4 + Math.sin(t * 6 + this.time) * 0.3, Math.sin(a) * rad);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
  }

  // 12. Filament Meadow — bioluminescent tendrils reacting to your Eldritch cursor
  drawFilamentMeadow(ctx, features, pal) {
    const t = this.time;
    const size = Math.min(this.width * .74, this.usable * .938) * this.zoom;
    const cx = this.width / 2, cy = this.centerY;
    const px = this.pointer.x * this.width, py = this.pointer.y * this.height;
    const depth = .068 + .038 * Math.sin(this.pitch);
    const tau = 2 * Math.PI;
    // Branches in each patch catch the same gust and frequency band.
    for (let i = 0; i < 470; i++) {
      const z = i / 470;
      const u = (i * .61803399) % 1;
      const seed = (i * .32771) % 1;
      const drift = this.yaw + z * 3;
      const b = features.bands[Math.floor(u * 48)];
      const x = cx + size * ((u - .5) * (.87 + z * .12) + Math.sin(drift) * .023);
      const y = cy + size * (.229 + depth * (z - .5) + .016 * Math.sin(9 * u + drift));
      const wave = Math.sin(10 * u + z * 2.6 - t * 1.58);
      const height = size * (.113 + .103 * seed + .105 * b + .112 * (1 - z)
        + .065 * wave + .066 * Math.sin(Math.PI * u));
      const gust = Math.sin(5 * u + z * 2 + t * 1.45);
      let tipX = x + height * (.28 * gust + .105 * Math.sin(i));
      let tipY = y - height;
      if (this.pointer.active) {
        const dx = px - tipX, dy = py - tipY;
        const pull = (this.pointer.down ? .74 : -.48) * Math.exp(-20 * (dx * dx + dy * dy) / (size * size));
        tipX += dx * pull;
        tipY += dy * pull;
      }
      const colour = this.paletteColor(.49 + .38 * Math.sin(5.4 * u + drift * .36 - 2.4) + .17 * (seed - .5));
      const twinkle = .5 + .5 * Math.sin(4 * t + i * 7.31);
      const light = .29 + .34 * z + .19 * b + .18 * twinkle;
      const thickness = Math.max(.52, size * (.00085 + .0014 * z * z));
      ctx.globalAlpha = light * (.38 + .36 * wave ** 2);
      ctx.strokeStyle = colour;
      ctx.lineWidth = thickness;
      ctx.beginPath();
      ctx.moveTo(x, y);
      ctx.bezierCurveTo(x, y - .44 * height, tipX + .14 * height * wave, tipY + .36 * height, tipX, tipY);
      ctx.stroke();
      const r = thickness * (1.06 + .85 * b + .58 * seed);
      ctx.fillStyle = colour;
      ctx.globalAlpha = light * .13;
      ctx.beginPath();
      ctx.arc(tipX, tipY, r * 2.8, 0, tau);
      ctx.fill();
      ctx.globalAlpha = light;
      ctx.beginPath();
      ctx.arc(tipX, tipY, r, 0, tau);
      ctx.fill();
      if (i % 3 === 0) {
        const phase = (seed + t * .29) % 1;
        ctx.globalAlpha = Math.sin(phase * Math.PI) * .85;
        ctx.fillRect(tipX + Math.sin(t + i) * phase * size * .074, tipY - phase * size * .09, r, r);
      }
    }
  }

  // Doctor Strange Eldritch Mandala cursor, shockwave rings & rising ember sparks
  drawEldritchOverlay(ctx, features, dt) {
    ctx.save();
    if (!this.lightTheme) ctx.globalCompositeOperation = 'lighter';

    // Shockwave rings
    for (let i = this.shockwaves.length - 1; i >= 0; i--) {
      const sw = this.shockwaves[i];
      sw.life -= dt;
      if (sw.life <= 0) { this.shockwaves.splice(i, 1); continue; }
      const u = 1 - sw.life / sw.maxLife;
      const r = sw.r + u * sw.maxR;
      ctx.strokeStyle = rgba(sw.color, (1 - u) * 0.85);
      ctx.lineWidth = 3 * (1 - u) + 1;
      ctx.beginPath();
      ctx.arc(sw.x, sw.y, r, 0, Math.PI * 2);
      ctx.stroke();
    }

    // Rising ember sparks
    for (let i = this.sparks.length - 1; i >= 0; i--) {
      const sp = this.sparks[i];
      sp.life -= dt;
      if (sp.life <= 0) { this.sparks.splice(i, 1); continue; }
      sp.x += sp.vx * dt;
      sp.y += sp.vy * dt;
      sp.vy -= 42 * dt; // fiery buoyant rise
      sp.vx *= 0.96;
      const a = Math.min(1, sp.life / sp.maxLife);
      ctx.fillStyle = rgba(sp.color, a);
      ctx.beginPath();
      ctx.arc(sp.x, sp.y, sp.size * a, 0, Math.PI * 2);
      ctx.fill();
    }

    // Subtle fiery Doctor Strange octagram mandala around pointer when interacting or in Harp mode
    if (this.pointer.active && (this.pointer.down || this.pointer.harp)) {
      const cx = this.pointer.x * this.width;
      const cy = this.pointer.y * this.height;
      const rad = (this.pointer.harp ? 46 : 34) + features.bass * 16;
      const rot = this.time * 1.8;

      ctx.strokeStyle = 'rgba(255, 174, 66, 0.88)';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(cx, cy, rad, 0, Math.PI * 2);
      ctx.stroke();

      ctx.strokeStyle = 'rgba(255, 118, 42, 0.65)';
      ctx.beginPath();
      ctx.arc(cx, cy, rad * 0.76, 0, Math.PI * 2);
      ctx.stroke();

      // Inscribed 8-point double-square Sanctum octagram
      for (let sq = 0; sq < 2; sq++) {
        const off = rot * (sq === 0 ? 1 : -1) + sq * (Math.PI / 4);
        ctx.strokeStyle = sq === 0 ? 'rgba(255, 206, 108, 0.82)' : 'rgba(255, 134, 56, 0.72)';
        ctx.lineWidth = 1.6;
        ctx.beginPath();
        for (let k = 0; k <= 4; k++) {
          const a = off + k * (Math.PI / 2);
          const x = cx + Math.cos(a) * rad * 0.92;
          const y = cy + Math.sin(a) * rad * 0.92;
          if (k === 0) ctx.moveTo(x, y);
          else ctx.lineTo(x, y);
        }
        ctx.stroke();
      }
    }

    ctx.restore();
  }
}
