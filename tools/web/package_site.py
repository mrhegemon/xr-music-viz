"""Package only the public website, without the Unity project or development tracks."""
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED

root = Path(__file__).resolve().parents[2]
docs = root / 'docs'
target = root / 'Builds' / 'Preview' / 'vibe-vision-site.zip'
target.parent.mkdir(exist_ok=True, parents=True)
files = {'.nojekyll', 'assets/fonts/OFL.txt', 'assets/fonts/geist.woff2'}
for pattern in ('*.html', 'web/*.js', 'web/*.css', 'media/scenes/*.webp'):
    files.update(p.relative_to(docs).as_posix() for p in docs.glob(pattern))
for page in docs.glob('*.html'):
    for url in re.findall(r'(?:src|href|content)="([^"]+)"', page.read_text()):
        if url.startswith('https://mrhegemon.github.io/VibeViz/'):
            url = url.split('/VibeViz/', 1)[1]
        name = re.split('[?#]', url)[0]
        if name.endswith(('.svg', '.css', '.webp', '.mp4', '.jpg', '.png')):
            files.add(name)

with ZipFile(target, 'w') as archive:
    for name in sorted(files):
        binary = name.endswith(('.mp4', '.webp', '.woff2', '.jpg', '.png'))
        archive.write(docs / name, name, ZIP_STORED if binary else ZIP_DEFLATED)
    archive.write(root / 'LICENSE', 'LICENSE')
print(f'Wrote {target} ({target.stat().st_size / 1e6:.1f} MB)')
