const $ = selector => document.querySelector(selector);
const menu = $('.menu');
const navigation = $('#navigation');
function toggleMenu(open) {
  navigation.classList.toggle('open', open);
  menu.setAttribute('aria-expanded', open);
  menu.querySelector('use').setAttribute('href', 'assets/icons.svg#' + (open ? 'close' : 'menu'));
}
menu.addEventListener('click', () => {
  const open = !navigation.classList.contains('open');
  toggleMenu(open);
  if (open) navigation.querySelector('a').focus();
});
document.addEventListener('click', event => {
  if (!event.target.closest('.site')) toggleMenu(false);
});
document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && navigation.classList.contains('open')) {
    toggleMenu(false);
    menu.focus();
  }
});

const cinema = $('#cinema');
if (cinema) {
  const movie = cinema.querySelector('video');
  for (const link of document.querySelectorAll('[data-film]')) {
    link.addEventListener('click', e => {
      if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
      e.preventDefault();
      cinema.classList.toggle('vertical', link.href.endsWith('vision-portrait.mp4'));
      $('#movie-title').textContent = link.querySelector('h3')?.textContent || 'Vibe Vision trailer';
      $('#movie-source').textContent = link.dataset.film || 'Meta XR Simulator';
      cinema.showModal();
      movie.poster = link.querySelector('img')?.src || 'media/vision-reel.webp';
      movie.src = link.href;
      movie.play().catch(() => {}); // Native controls remain available.
    });
  }
  $('#close').addEventListener('click', () => cinema.close());
  cinema.addEventListener('click', e => { if (e.target === cinema) cinema.close(); });
  cinema.addEventListener('close', () => {
    movie.pause();
    movie.removeAttribute('src');
    movie.load();
  });
}

if ($('.demo')) import('./demo.js');
if ($('#library')) import('./library.js');
