const assert = require('node:assert/strict');
const {chromium} = require('playwright');
const path = require('node:path');
const fs = require('node:fs');
const base = 'https://vibeviz.invalid/VibeViz/';
const root = path.resolve(__dirname,'../../docs') + '/';

function silence() {
  const wav = Buffer.alloc(44 + 8000);
  wav.write('RIFF', 0);
  wav.writeUInt32LE(36 + 8000, 4);
  wav.write('WAVEfmt ', 8);
  wav.writeUInt32LE(16, 16);
  wav.writeUInt16LE(1, 20);
  wav.writeUInt16LE(1, 22);
  wav.writeUInt32LE(8000, 24);
  wav.writeUInt32LE(16000, 28);
  wav.writeUInt16LE(2, 32);
  wav.writeUInt16LE(16, 34);
  wav.write('data', 36);
  wav.writeUInt32LE(8000, 40);
  return wav;
}

(async () => {
  const browser = await chromium.launch({headless: true});
  try {
    const context = await browser.newContext({serviceWorkers:'block', reducedMotion:'reduce'});
    const page = await context.newPage();
    page.setDefaultTimeout(4500);
    const errors = [];
    page.on('pageerror', e => { errors.push(e.message); console.error(e.message); });
    const missing = new Set();
    await context.route('**/*', async route => {
      const url = route.request().url();
      if (!url.startsWith(base)) { errors.push('Blocked ' + url); return route.abort(); }
      const file = path.resolve(root, url.substring(base.length).split(/[?#]/)[0]);
      if (!file.startsWith(root) || !fs.existsSync(file)) { missing.add(url); return route.fulfill({status:404,body:'Not found'}); }
      return route.fulfill({path:file});
    });
    await page.addInitScript(() => {
      localStorage.setItem('vibevision.web.prefs', JSON.stringify({scene:4, palette:1, feel:2}));
      Object.defineProperty(navigator, 'mediaDevices', {value:{getUserMedia: async () => {throw new DOMException('Simulated denial', 'NotAllowedError')}}});
    });
    const text = id => page.locator('#'+id).textContent();
    const focused = () => page.evaluate(() => document.activeElement.id);
    const key = k => page.keyboard.press(k);
    const waitFor = msg => page.waitForFunction(m => document.querySelector('#toast').textContent.includes(m), msg);
    // All routes and assets must also work under the GitHub project prefix.
    for (const name of ['index','scenes','guide','compare','privacy']) {
      await page.goto(base+name+'.html');
      const links = await page.locator('a[href],img[src],video[poster]').evaluateAll(nodes =>
        nodes.map(n => n.href || n.src || n.poster));
      for (const link of links) {
        if (!link.startsWith(base)) { assert(!link.startsWith('https://vibeviz.invalid/'),link); continue; }
        const relative = link.slice(base.length).split(/[?#]/)[0];
        assert(fs.existsSync(path.join(root,relative)), 'Missing ' + relative);
      }
      for (const width of [320,390,768,1024,1440]) {
        await page.setViewportSize({width,height:800});
        assert(await page.evaluate(() => document.documentElement.scrollWidth<=innerWidth), name+' overflow at '+width);
      }
    }
    await page.goto(base+'index.html');
    await page.waitForSelector('.art.ready');
    const label = () => page.locator('#motion').getAttribute('aria-label');
    assert.equal(await label(),'Play animation');
    await page.click('#motion');
    assert.equal(await label(),'Pause animation');
    await page.click('#audio');
    assert.equal(await page.locator('#audio').getAttribute('aria-label'),'Mute synth');
    await page.click('#audio');
    await page.click('#motion');
    for (const id of ['mobius','pulsar','laser','totem','meadow','chandelier','crown','vinyl','radar','ducks','mandel','marble']) {
      assert.match(await page.locator('#launch').getAttribute('href'),new RegExp('scene=' + id + '&'));
      await page.click('#next');
    }
    await page.click('#previous');
    assert.equal(await text('preview-title'),'Ink Marble');
    await page.click('a[href="media/hand-controls.mp4"]');
    await page.waitForSelector('#cinema[open]');
    assert.equal(await text('movie-source'),'Scripted Unity preview');
    assert.equal(await page.getAttribute('#cinema video','src'),base+'media/hand-controls.mp4');
    assert.equal(await page.getAttribute('#cinema video','poster'),base+'media/hand-controls.webp');
    await key('Escape');
    await page.waitForSelector('#cinema[open]',{state:'hidden'});
    await page.click('.intro [data-film]');
    assert.equal(await text('movie-source'),'Meta XR Simulator');
    await page.waitForSelector('#cinema[open]');
    assert.match(await page.locator('#cinema video').getAttribute('src'),/vision-reel.mp4$/);
    await key('Escape');
    await page.waitForSelector('#cinema[open]',{state:'hidden'});
    await page.setViewportSize({width:390,height:844});
    await page.click('.menu');
    await page.click('nav a[href="scenes.html"]');
    await page.waitForSelector('#web .scene');
    assert.equal(await page.locator('#web .scene').count(),12);
    await page.click('.groups button:text-is("Waves")');
    assert.equal(await page.locator('#web .scene:visible').count(),3);
    await page.fill('.search input','zzz');
    await page.click('#clear');
    await page.click('[aria-controls="native"]');
    assert.equal(await page.locator('#native li:visible').count(),80);
    const catalog = fs.readFileSync(path.resolve(root,'../Assets/XrMusicViz/Core/VisualCategories.cs'),'utf8');
    const groups = Array.from(catalog.matchAll(/\{ "([^"]+)", (\w+) \}/g),m=>m[2]+'/'+m[1]).sort();
    const names = await page.locator('#native li').evaluateAll(items =>
      items.map(item => item.closest('section').dataset.group+'/'+item.textContent).sort());
    assert.deepEqual(names,groups);
    await page.fill('.search input','pulsar');
    assert.equal(await page.locator('#native li:visible').count(),1);
    await page.click('[aria-controls="web"]');
    await page.click('#web .scene:visible');
    // The static Start button can appear before the player applies the URL.
    await page.waitForURL(base+'play.html?scene=pulsar&palette=aurora', {waitUntil:'load'});
    assert.equal(await text('sceneName'),'Pulsar Ridge');
    await page.click('#btnStart');
    await page.click('#btnPadsToggle');
    assert(await page.locator('.hex-pad').first().isVisible());
    await page.click('#btnBrowse');
    await page.click('.scene-tile:has-text("Laser Hall")');
    assert.equal(await text('sceneName'),'Laser Hall');
    console.log('OK subdirectory links, responsive layouts, motion, synth, films, filters, native catalog and mobile launch');
    await page.setViewportSize({width:1280,height:800});
    await page.goto(base+'play.html?scene=invalid&palette=invalid&feel=invalid');
    assert.equal(await text('sceneName'),'Crown Bars');
    assert.match(await text('btnPalette'),/Ocean/);
    assert.match(await text('btnFeel'),/Live/);
    await page.goto(base+'play.html?scene=laser&palette=ember&feel=calm');
    assert.equal(await text('sceneName'),'Laser Hall');
    assert.match(await text('btnPalette'),/Ember/);
    assert.match(await text('btnFeel'),/Calm/);
    console.log('OK persisted settings, unknown values and launch overrides');
    assert.equal(await text('startScene'),'Laser Hall');
    for (let i = 0; i < 10 && await focused() !== 'btnStart'; i++) await key('Tab');
    assert.equal(await focused(),'btnStart');
    await key('Enter');
    await page.waitForSelector('body.started');
    await key('s');
    await page.waitForSelector('#drawerScenes.open');
    await key('Tab');
    assert.equal(await page.evaluate(() => document.activeElement.className.includes('scene-tile')),true);
    await key('Enter');
    assert.equal(await text('sceneName'),'Phosphor Chandelier');
    assert.equal(await focused(),'btnBrowse');
    await page.focus('#sceneLabel');
    await key('Space');
    await page.waitForSelector('#drawerScenes.open');
    await key('Escape');
    assert.equal(await focused(),'sceneLabel');
    await key('h');
    assert.equal(await focused(),'btnShowUi');
    await key('Escape');
    assert.equal(await focused(),'btnHide');
    assert.equal(await text('btnPlayPause'),'Pause');
    await page.focus('.hex-pad');
    await key('Space');
    assert.equal(await text('btnPlayPause'),'Pause');
    await page.click('#btnBeat');
    assert.equal(await text('btnPlayPause'),'Play');
    await page.click('#btnPlayPause');
    assert.equal(await text('btnPlayPause'),'Pause');
    assert.equal(await page.getAttribute('#btnPlayPause use','href'), 'assets/icons.svg#pause');
    await page.focus('#volSlider');
    await key('ArrowLeft');
    const beforeMute = await page.inputValue('#volSlider');
    await page.click('#btnMute');
    assert.equal(await page.inputValue('#volSlider'), '0');
    assert.equal(await page.getAttribute('#btnMute','aria-label'), 'Unmute');
    assert.equal(await page.getAttribute('#btnMute use','href'), 'assets/icons.svg#mute');
    await page.click('#btnMute');
    assert.equal(await page.inputValue('#volSlider'), beforeMute);
    assert.equal(await page.getAttribute('#btnMute','aria-label'), 'Mute');
    await page.click('#btnBrowse');
    assert.equal(await page.getAttribute('#sceneLabel','aria-expanded'), 'true');
    assert.equal(await page.locator('.scene-tile[aria-pressed=true] .check:visible').count(), 1);
    await key('Escape');
    assert.equal(await page.getAttribute('#btnBrowse','aria-expanded'), 'false');
    console.log('OK keyboard, scene picker, active markers, pause state and mute restoration');
    await page.click('#btnAudio');
    await page.focus('#eqLow');
    await key('ArrowRight');
    assert.equal(await text('eqLowVal'),'+1 dB');
    await page.click('#btnBitExact');
    assert.equal(await text('eqLowVal'),'+1 dB');
    await key('Escape');
    console.log('OK EQ slider and bypass');
    await page.click('#btnSources');
    await page.click('#srcMic');
    await waitFor('Microphone permission denied');
    assert.equal(await text('btnPlayPause'),'Pause');
    assert.match(await text('npTitle'),/Synth/);
    await page.setInputFiles('#fileInput',{name:'invalid.wav',mimeType:'audio/wav',buffer:Buffer.from('bad file')});
    await waitFor('Could not decode');
    assert.equal(await text('btnPlayPause'),'Pause');
    await page.setInputFiles('#fileInput',{name:'blank.wav',mimeType:'audio/wav',buffer:silence()});
    await waitFor('Playing: blank.wav');
    assert.equal(await text('npTitle'),'blank');
    await page.click('#btnPlayPause');
    assert.equal(await text('btnPlayPause'),'Play');
    await page.click('#btnPlayPause');
    await page.waitForFunction(() => document.querySelector('#btnPlayPause').textContent==='Pause');
    await page.click('#btnSources');
    await page.click('#srcSynth');
    assert.match(await text('npTitle'),/Synth/);
    assert.equal(await text('btnPlayPause'),'Pause');
    console.log('OK denied mic, failed and valid silent local file, play/pause/restoration');
    await key('Escape');
    await page.evaluate(() => document.fonts.ready);
    for (const [width, height] of [[320,630],[390,844],[568,320],[844,390],[721,740],[960,768],[1440,900]]) {
      await page.setViewportSize({width, height});
      const clipped = await page.evaluate(() =>
        [...document.querySelectorAll('.hud-top button, .hud-bottom button')].filter(button => {
          const box = button.getBoundingClientRect();
          if (!box.width) return false;
          return box.left < -0.5 || box.right > innerWidth + 0.5 || box.top < -0.5 || box.bottom > innerHeight + 0.5
            || Math.round(box.width) < 44 || Math.round(box.height) < 44 || button.scrollWidth > button.clientWidth + 2;
        }).map(button => button.id || button.className));
      assert.deepEqual(clipped, [], 'Clipped or undersized player controls at '+width+'×'+height);
    }
    console.log('OK player buttons fit and have 44px targets in portrait, landscape and desktop layouts');
    assert.deepEqual(errors,[]);
    assert.deepEqual([...missing], []);
    console.log('OK no missing assets');
  } finally { await browser.close(); }
})().catch(e => { console.error(e); process.exitCode = 1; });
