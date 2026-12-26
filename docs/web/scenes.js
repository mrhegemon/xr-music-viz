// Vibe Vision Web — 60 fps Interactive 3D Visual Engine
// 12 signature scenes across all 6 Vibe Vision groups + 6 palettes + Eldritch hand mandalas & ember sparks

export const PALETTES = [
  { name: 'Synthwave', colors: ['#ff3ec9', '#ff9b42', '#52e5ff', '#8f63ff'], bgDark: ['#070412', '#170a2b'], bgLight: ['#f4effb', '#e2d8f5'] },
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
  constructor(canvas) {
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
    this.pulsarRows = Array.from({ length: 22 }, () => new Float32Array(48));
    this.pulsarTimer = 0;
    this.radarBlips = [];
    this.stars = Array.from({ length: 130 }, () => ({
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
    this.width = window.innerWidth;
    this.height = window.innerHeight;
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
    const fov = Math.min(this.width, this.height) * 0.88;
    const scale = fov / z2;
    const styles = getComputedStyle(document.documentElement);
    const hudH = Math.max(0, parseFloat(styles.getPropertyValue('--hud-h')) || 0);
    const hudTop = Math.max(0, parseFloat(styles.getPropertyValue('--hud-top-h')) || 0);
    const topPad = Math.max(hudTop + 16, Math.min(88, this.height * 0.12));
    const usable = Math.max(220, this.height - hudH - topPad - 20);
    const cyScreen = topPad + usable * 0.50;
    return {
      x: this.width * 0.5 + x1 * scale,
      y: cyScreen - y2 * scale,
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
    // Gentle organic idle drift + smooth orbit interpolation
    if (!this.pointer.down) {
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
    grad.addColorStop(0, bgBot);
    grad.addColorStop(1, bgTop);
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, this.width, this.height);

    if (!this.calmMode && features.pulse > 0.08) {
      ctx.fillStyle = rgba(pal.colors[0], features.pulse * (this.lightTheme ? 0.08 : 0.14));
      ctx.fillRect(0, 0, this.width, this.height);
    }

    // 2. Starfield + subtle floor rings
    this.drawSpaceFloor(ctx, features, pal);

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
    const bassExpand = 1 + features.bass * 0.42;
    const tiers = [
      { y: 0.95, r: 1.55 * bassExpand, drops: 18, speed: 0.45, c: pal.colors[0] },
      { y: 0.30, r: 1.15 * bassExpand, drops: 14, speed: -0.65, c: pal.colors[2] },
      { y: -0.30, r: 0.72 * bassExpand, drops: 10, speed: 0.90, c: pal.colors[1] },
    ];

    // Central crystal spine
    const topP = this.project(0, 1.55, 0);
    const botP = this.project(0, -0.85, 0);
    if (topP && botP) {
      ctx.strokeStyle = rgba(pal.colors[3], 0.55);
      ctx.lineWidth = 2.5;
      ctx.beginPath();
      ctx.moveTo(topP.x, topP.y);
      ctx.lineTo(botP.x, botP.y);
      ctx.stroke();
    }

    tiers.forEach((tier, ti) => {
      // Waveform phosphor halo
      ctx.strokeStyle = rgba(tier.c, 0.85);
      ctx.lineWidth = 2.4 + features.loudness * 1.5;
      ctx.beginPath();
      const segs = 96;
      for (let i = 0; i <= segs; i++) {
        const u = i / segs;
        const a = u * Math.PI * 2 + this.time * tier.speed;
        const w = features.waveform[i % features.waveform.length] || 0;
        const b = features.bands[(i + ti * 12) % 48];
        const rr = tier.r + w * 0.42 + b * 0.28;
        const yy = tier.y + Math.sin(a * 3 + this.time * 2) * 0.08 + w * 0.22;
        const p = this.project(Math.cos(a) * rr, yy, Math.sin(a) * rr);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();

      // Hanging crystal drops
      for (let d = 0; d < tier.drops; d++) {
        const a = (d / tier.drops) * Math.PI * 2 + this.time * tier.speed * 0.6;
        const band = features.bands[(d * 3 + ti * 7) % 48];
        const x = Math.cos(a) * tier.r;
        const z = Math.sin(a) * tier.r;
        const len = 0.26 + band * 0.55;
        const p0 = this.project(x, tier.y, z);
        const p1 = this.project(x, tier.y - len, z);
        if (!p0 || !p1) continue;
        ctx.strokeStyle = rgba(pal.colors[(ti + 1) % 4], 0.45 + band * 0.5);
        ctx.lineWidth = 1.4;
        ctx.beginPath();
        ctx.moveTo(p0.x, p0.y);
        ctx.lineTo(p1.x, p1.y);
        ctx.stroke();

        ctx.fillStyle = rgba(pal.colors[(ti + 2) % 4], 0.75 + features.treble * 0.25);
        ctx.beginPath();
        ctx.arc(p1.x, p1.y, Math.max(2, (0.045 + band * 0.05) * p1.scale), 0, Math.PI * 2);
        ctx.fill();
      }
    });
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
    for (let r = rows - 1; r >= 0; r--) {
      const z = (r / (rows - 1) - 0.5) * 3.8;
      const row = this.pulsarRows[r];
      const fade = 1 - (r / rows) * 0.65;
      ctx.strokeStyle = this.paletteColor(r / rows);
      ctx.globalAlpha = fade;
      ctx.lineWidth = r === 0 ? 3.0 : 1.7;
      ctx.beginPath();
      let started = false;
      for (let i = 0; i < 48; i++) {
        const u = i / 47;
        const x = (u - 0.5) * 4.4;
        const bell = Math.sin(u * Math.PI);
        const y = -0.65 + row[i] * 1.95 * (0.25 + 0.75 * bell);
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
    const strands = 9;
    const segs = 96;
    const R = 1.65 + features.bass * 0.28;
    for (let s = 0; s < strands; s++) {
      const vBase = (s / (strands - 1) - 0.5) * 1.1;
      ctx.strokeStyle = this.paletteColor(s / strands);
      ctx.lineWidth = 1.9;
      ctx.beginPath();
      for (let i = 0; i <= segs; i++) {
        const u = (i / segs) * Math.PI * 2;
        const b = features.bands[i % 48];
        const v = vBase * (0.85 + b * 0.85);
        const twist = u * 0.5 + this.time * 0.35;
        const rr = R + v * Math.cos(twist);
        const x = Math.cos(u) * rr;
        const z = Math.sin(u) * rr;
        const y = 0.25 + v * Math.sin(twist) + b * 0.35 * Math.sin(u * 2);
        const p = this.project(x, y, z);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
  }

  // 4. Laser Hall — sweeping concert laser beams & glowing portal arch
  drawLaserHall(ctx, features, pal) {
    const beamCount = 24;
    for (let i = 0; i < beamCount; i++) {
      const u = i / (beamCount - 1);
      const b = features.bands[(i * 2) % 48];
      const ang = (u - 0.5) * Math.PI * 1.15 + Math.sin(this.time * (0.8 + (i % 4) * 0.3)) * 0.35;
      const sx = (u - 0.5) * 3.6;
      const p0 = this.project(sx, 1.55, -1.8);
      const p1 = this.project(sx + Math.sin(ang) * 3.8, -1.55 + b * 1.2, 2.2 + Math.cos(ang) * 1.4);
      if (!p0 || !p1) continue;
      const col = pal.colors[i % 4];
      const alpha = Math.min(1, (this.calmMode ? 0.35 : 0.55) + b * 0.65);
      ctx.strokeStyle = rgba(col, alpha);
      ctx.lineWidth = 1.6 + b * (this.calmMode ? 2.5 : 5.2);
      ctx.beginPath();
      ctx.moveTo(p0.x, p0.y);
      ctx.lineTo(p1.x, p1.y);
      ctx.stroke();
    }
    // Pulsing horizon light bar
    const l0 = this.project(-2.4, 1.55, -1.8);
    const l1 = this.project(2.4, 1.55, -1.8);
    if (l0 && l1) {
      ctx.strokeStyle = rgba(pal.colors[2], 0.85);
      ctx.lineWidth = 4 + features.bass * 6;
      ctx.beginPath();
      ctx.moveTo(l0.x, l0.y);
      ctx.lineTo(l1.x, l1.y);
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
      const h = 0.18 + b * 2.1;
      const p0 = this.project(x, -0.55, z);
      const p1 = this.project(x, -0.55 + h, z);
      if (!p0 || !p1) continue;
      ctx.strokeStyle = this.paletteColor(i / N);
      ctx.lineWidth = Math.max(3, 0.08 * p0.scale);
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
    const grooves = 18;
    const spin = this.time * 1.1;
    for (let g = 0; g < grooves; g++) {
      const u = g / (grooves - 1);
      const baseR = 0.45 + u * 1.65;
      const band = features.bands[Math.floor(u * 47)];
      ctx.strokeStyle = this.paletteColor(u);
      ctx.lineWidth = g === 0 ? 3 : 1.5;
      ctx.beginPath();
      for (let i = 0; i <= 72; i++) {
        const a = (i / 72) * Math.PI * 2 + spin;
        const w = features.waveform[i % 128] || 0;
        const rr = baseR + (band * 0.18 + w * 0.08) * Math.sin(a * 4 + g);
        const y = 0.1 + Math.sin(a) * rr * 0.22;
        const p = this.project(Math.cos(a) * rr, y, Math.sin(a) * rr);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
    // Glowing tonearm
    const arm0 = this.project(2.15, 0.55, -0.95);
    const arm1 = this.project(0.85, 0.25 + features.mid * 0.12, 0.35);
    if (arm0 && arm1) {
      ctx.strokeStyle = pal.colors[1];
      ctx.lineWidth = 5;
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.moveTo(arm0.x, arm0.y);
      ctx.lineTo(arm1.x, arm1.y);
      ctx.stroke();
      ctx.lineCap = 'butt';
    }
  }

  // 7. Radar Sweep — rotating polar sonar ring with persistent glowing blips
  drawRadarSweep(ctx, features, pal, dt) {
    const sweepAng = this.time * 1.6;
    // Polar grid
    for (let r = 1; r <= 4; r++) {
      const rad = r * 0.52;
      ctx.strokeStyle = rgba(pal.colors[2], 0.32);
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      for (let i = 0; i <= 60; i++) {
        const a = (i / 60) * Math.PI * 2;
        const p = this.project(Math.cos(a) * rad, Math.sin(a) * rad * 0.9 + 0.15, 0);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }
    // Spawn blips along sweep arm
    for (let k = 0; k < 3; k++) {
      const b = features.bands[(Math.floor(this.time * 24) + k * 14) % 48];
      if (b > 0.28) {
        this.radarBlips.push({ ang: sweepAng, rad: 0.35 + (k / 3 + b * 0.4) * 1.4, life: 1.4, size: 3 + b * 8, col: pal.colors[k % 4] });
      }
    }
    // Sweep beam
    const cP = this.project(0, 0.15, 0);
    const eP = this.project(Math.cos(sweepAng) * 2.15, Math.sin(sweepAng) * 1.95 + 0.15, 0);
    if (cP && eP) {
      ctx.strokeStyle = pal.colors[0];
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.moveTo(cP.x, cP.y);
      ctx.lineTo(eP.x, eP.y);
      ctx.stroke();
    }
    // Draw decaying blips
    for (let i = this.radarBlips.length - 1; i >= 0; i--) {
      const bl = this.radarBlips[i];
      bl.life -= dt;
      if (bl.life <= 0) { this.radarBlips.splice(i, 1); continue; }
      const p = this.project(Math.cos(bl.ang) * bl.rad, Math.sin(bl.ang) * bl.rad * 0.9 + 0.15, 0);
      if (!p) continue;
      ctx.fillStyle = rgba(bl.col, Math.min(1, bl.life * 0.75));
      ctx.beginPath();
      ctx.arc(p.x, p.y, bl.size * (bl.life / 1.4), 0, Math.PI * 2);
      ctx.fill();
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
    const rings = 24;
    for (let r = 0; r < rings; r++) {
      const u = r / (rings - 1);
      const y = -1.15 + u * 2.5;
      const b = features.bands[Math.floor(u * 47)];
      const baseR = (0.35 + Math.sin(u * Math.PI) * 0.85) * (0.7 + b * 0.95);
      ctx.strokeStyle = this.paletteColor(u);
      ctx.lineWidth = 1.8;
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
    // Live ocean wave mesh
    const rows = 12;
    const px = (this.pointer.x - 0.5) * 3.8;
    const pz = (this.pointer.y - 0.5) * 3.2;

    for (let r = 0; r < rows; r++) {
      const z = (r / (rows - 1) - 0.5) * 3.4;
      ctx.strokeStyle = rgba(pal.colors[2], 0.55);
      ctx.lineWidth = 1.8;
      ctx.beginPath();
      for (let i = 0; i < 40; i++) {
        const u = i / 39;
        const x = (u - 0.5) * 4.0;
        const b = features.bands[(i + r * 2) % 48];
        const dist = Math.hypot(x - px, z - pz);
        const ripple = this.pointer.active ? Math.sin(dist * 6 - this.time * 10) * Math.exp(-dist * 1.1) * 0.45 : 0;
        const y = -0.35 + Math.sin(x * 1.6 + this.time * 2.5 + r * 0.5) * 0.25 + b * 0.7 + ripple;
        const p = this.project(x, y, z);
        if (!p) continue;
        if (i === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();
    }

    // Floating 3D yellow rubber ducks!
    for (let d = 0; d < 7; d++) {
      const ang = (d / 7) * Math.PI * 2 + this.time * 0.32;
      const rad = 0.65 + (d % 3) * 0.52;
      const x = Math.cos(ang) * rad;
      const z = Math.sin(ang) * rad;
      const b = features.bands[(d * 6) % 48];
      const dist = Math.hypot(x - px, z - pz);
      const bounce = this.pointer.active ? Math.exp(-dist * 1.2) * 0.55 : 0;
      const y = -0.15 + Math.sin(this.time * 3 + d) * 0.14 + b * 0.65 + bounce;
      const p = this.project(x, y, z);
      if (!p) continue;
      const sz = Math.max(8, 0.16 * p.scale);

      // Duck body
      ctx.fillStyle = '#ffe03d';
      ctx.beginPath();
      ctx.ellipse(p.x, p.y, sz * 1.15, sz * 0.78, 0, 0, Math.PI * 2);
      ctx.fill();
      // Head
      ctx.beginPath();
      ctx.arc(p.x + sz * 0.62, p.y - sz * 0.72, sz * 0.58, 0, Math.PI * 2);
      ctx.fill();
      // Orange beak
      ctx.fillStyle = '#ff6b1a';
      ctx.beginPath();
      ctx.ellipse(p.x + sz * 1.22, p.y - sz * 0.65, sz * 0.36, sz * 0.18, 0, 0, Math.PI * 2);
      ctx.fill();
      // Eye
      ctx.fillStyle = '#14141c';
      ctx.beginPath();
      ctx.arc(p.x + sz * 0.82, p.y - sz * 0.85, Math.max(1.5, sz * 0.11), 0, Math.PI * 2);
      ctx.fill();
    }
  }

  // 10. Mandelbulb Halo — breathing 3D harmonic crystal fractal shell
  drawMandelbulb(ctx, features, pal) {
    const power = 6 + Math.floor(features.mid * 3);
    const pts = [];
    for (let lat = 0; lat < 14; lat++) {
      const th = ((lat + 0.5) / 14) * Math.PI;
      for (let lon = 0; lon < 24; lon++) {
        const ph = (lon / 24) * Math.PI * 2 + this.time * 0.35;
        const b = features.bands[(lat * 3 + lon) % 48];
        const lobe = 1 + 0.38 * Math.sin(th * power + this.time * 1.6) * Math.cos(ph * power - this.time);
        const r = (1.05 + b * 0.65) * lobe;
        const x = r * Math.sin(th) * Math.cos(ph);
        const y = r * Math.cos(th) + 0.15;
        const z = r * Math.sin(th) * Math.sin(ph);
        const p = this.project(x, y, z);
        if (p) pts.push({ p, b, u: (lat / 14 + b * 0.4) % 1 });
      }
    }
    pts.sort((a, b) => b.p.z - a.p.z);
    for (const pt of pts) {
      ctx.fillStyle = this.paletteColor(pt.u);
      ctx.beginPath();
      ctx.arc(pt.p.x, pt.p.y, Math.max(2, (0.045 + pt.b * 0.065) * pt.p.scale), 0, Math.PI * 2);
      ctx.fill();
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
    const count = 36;
    const px = (this.pointer.x - 0.5) * 4.0;
    const pz = (this.pointer.y - 0.5) * 3.0;
    for (let i = 0; i < count; i++) {
      const a = (i / count) * Math.PI * 2;
      const ring = 0.45 + (i % 4) * 0.48;
      const bx = Math.cos(a) * ring;
      const bz = Math.sin(a) * ring;
      const b = features.bands[(i * 2) % 48];
      const pull = this.pointer.active ? (this.pointer.down ? 0.55 : -0.35) : 0;

      ctx.strokeStyle = this.paletteColor(i / count);
      ctx.lineWidth = 2.0 + b * 2.5;
      ctx.beginPath();
      const segs = 12;
      let tip = null;
      for (let s = 0; s <= segs; s++) {
        const f = s / segs;
        const sway = Math.sin(this.time * 2.2 + i + f * 3) * 0.25 * f;
        const x = bx + sway + (px - bx) * pull * f * f;
        const z = bz + Math.cos(this.time * 1.9 + i) * 0.2 * f + (pz - bz) * pull * f * f;
        const y = -1.25 + f * (1.8 + b * 1.35);
        const p = this.project(x, y, z);
        if (!p) continue;
        tip = p;
        if (s === 0) ctx.moveTo(p.x, p.y);
        else ctx.lineTo(p.x, p.y);
      }
      ctx.stroke();

      if (tip) {
        ctx.fillStyle = pal.colors[3];
        ctx.beginPath();
        ctx.arc(tip.x, tip.y, 2.5 + b * 5.5, 0, Math.PI * 2);
        ctx.fill();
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
