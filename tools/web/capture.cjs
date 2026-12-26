// Run against a local server rooted at docs/. No audio is played or fetched.
const {chromium} = require('playwright');
const {writeFileSync} = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '../../docs/media');
const base = process.argv[2] || 'http://127.0.0.1:4317/';

async function capture() {
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    await page.goto(new URL('web/showcase.js', base).href);
    const stills = await page.evaluate(async () => {
      const {show, preview, selectLook, demoFrame} = await import('./showcase.js');
      const canvas = document.createElement('canvas');
      const renderer = preview(canvas);
      const results = {};
      for (const look of show) {
        renderer.time = look.id === 'mobius' ? 0 : 1.6;
        selectLook(renderer, look);
        const frame = demoFrame(renderer.time);
        renderer.render(frame, 0);
        if (look.id === 'mobius') results['mobius-hero'] = canvas.toDataURL('image/webp', .95);
        const tile = document.createElement('canvas');
        tile.width = 640;
        tile.height = 400;
        const ctx = tile.getContext('2d');
        ctx.fillStyle = '#090910';
        ctx.fillRect(0,0,640,400);
        ctx.globalCompositeOperation = 'lighter';
        const scale = look.id === 'mobius' ? 1 : 1.04;
        const w = 640*scale, h = canvas.height * w/canvas.width;
        ctx.drawImage(canvas,320-w/2,200-h/2,w,h);
        ctx.filter = 'blur(12px)';
        ctx.globalAlpha = .7;
        ctx.drawImage(canvas,320-w/2,200-h/2,w,h);
        results['scenes/' + look.id] = tile.toDataURL('image/webp',.91);
      }
      return results;
    });
    for (const [name, dataUrl] of Object.entries(stills)) {
      if (!dataUrl.startsWith('data:image/webp;base64,')) throw Error('WebP not supported');
      writeFileSync(path.join(root, name+'.webp'), Buffer.from(dataUrl.split(',')[1], 'base64'));
    }
    // Share card from the same typography, brand and renderer as the site.
    await page.setViewportSize({width:1200,height:630});
    await page.emulateMedia({reducedMotion:'reduce'});
    await page.goto(base);
    await page.waitForSelector('.art.ready');
    await page.addStyleTag({content:`
      .bar { height:112px }
      .brand { font-size:33px }
      .brand img { width:52px; height:auto }
      .site,.hero { border:none; overflow:visible }
      .head-actions, .site nav, .actions,.transport,.eyebrow { display:none }
      .stage { min-height:518px }
      .intro { padding:0 0 55px }
      .art { width:126%; top:37% }
      .intro h1 { font-size:106px; margin-top:0 }
      .intro .lead { max-width:390px; font-size:28px; line-height:1.22 }
    `});
    await page.locator('.lead').evaluate(node => node.textContent='Real-time music visualizer and spatial synth');
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({path:path.join(root,'vibe-vision.jpg'),quality:94});
  } finally {
    await browser.close();
  }
}
capture().catch(e => { console.error(e); process.exitCode = 1; });
