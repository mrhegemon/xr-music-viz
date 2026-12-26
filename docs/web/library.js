import {show} from './showcase.js';
const byId = id => document.getElementById(id);
const web = byId('web');
const native = byId('native');
const search = document.querySelector('.search input');
const modes = document.querySelectorAll('.modes button');
const groups = document.querySelectorAll('.groups button');
const clear = byId('clear');
let collection = location.hash === '#native' ? native : web;
let group = 'All';

for (const scene of show) {
  const link = document.createElement('a');
  link.className = 'scene';
  link.href = scene.url;
  link.dataset.group = scene.group;
  link.innerHTML = `<img src="media/scenes/${scene.id}.webp" alt="" width="640" height="400" loading="lazy">
    <div class="caption"><h3>${scene.name}</h3><span>${scene.group}</span>
      <svg class="icon" aria-hidden="true"><use href="assets/icons.svg#up"/></svg>
    </div>`;
  web.append(link);
}

function update() {
  let count = 0;
  const filter = search.value.trim().toLowerCase();
  web.hidden = collection !== web;
  native.hidden = collection !== native;
  for (const choice of modes) choice.setAttribute('aria-pressed', choice.getAttribute('aria-controls') === collection.id);
  for (const choice of groups) choice.setAttribute('aria-pressed', choice.textContent === group);
  for (const entry of collection.children) {
    const match = group === 'All' || group === entry.dataset.group;
    const items = collection === web ? [entry] : entry.querySelectorAll('li');
    let any = false;
    for (const item of items) {
      const title = collection === web ? item.querySelector('h3') : item;
      item.hidden = !match || !title.textContent.toLowerCase().includes(filter);
      if (!item.hidden) { count++; any = true; }
    }
    entry.hidden = !any;
  }
  clear.hidden = count > 0;
  byId('count').textContent = !count ? 'No matching scenes.' :
    count + (count === 1 ? ' scene' : ' scenes') +
    (collection === web ? ' · Select a scene to play' : ' · Available in the native app');
}
for (const button of modes) {
  button.addEventListener('click', () => {
    collection = byId(button.getAttribute('aria-controls'));
    history.replaceState(null, '', '#' + collection.id);
    update();
  });
}
for (const button of groups) {
  button.addEventListener('click', () => { group = button.textContent; update(); });
}
search.addEventListener('input', update);
clear.addEventListener('click', () => {
  group = 'All';
  search.value = '';
  update();
  search.focus();
});
update();
document.querySelector('.filters').hidden = false;
