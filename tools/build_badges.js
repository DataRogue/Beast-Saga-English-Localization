// Makes the badge icons (workspace/art/badges/*.png) from SOURCES.tsv in that folder.
//   node tools/build_badges.js [workspace/art/badges]
// Each row names an icon of game-icons.net (CC BY 3.0, see release/licenses/game-icons.txt) and a colour.
// The icon is fetched from the game-icons repository, its black background is dropped, the shape is
// filled with the colour and drawn 128 px square on a clear ground. Needs Node with the "playwright"
// package and its Chromium (any machine; the game's PC is not needed).
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const dir = path.resolve(process.argv[2] || 'workspace/art/badges');
const SIZE = 128, PAD = 6;
(async () => {
  const rows = fs.readFileSync(path.join(dir, 'SOURCES.tsv'), 'utf8').split(/\r?\n/)
    .filter(l => l.trim() && !l.startsWith('#')).map(l => l.split('\t'));
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: SIZE, height: SIZE }, deviceScaleFactor: 1 });
  for (const [file, , , colour, source] of rows) {
    const res = await fetch(`https://raw.githubusercontent.com/game-icons/icons/master/${source}.svg`);
    if (!res.ok) throw new Error(`${source}: ${res.status}`);
    let svg = await res.text();
    svg = svg.replace(/<path d="M0 0h512v512H0z"[^>]*\/>/, '').replace(/fill="#fff"/g, `fill="${colour}"`)
      .replace('<svg ', `<svg width="${SIZE - 2 * PAD}" height="${SIZE - 2 * PAD}" `);
    await page.setContent(`<body style="margin:0;padding:${PAD}px;background:transparent">${svg}</body>`);
    await page.screenshot({ path: path.join(dir, file + '.png'), omitBackground: true });
    console.log(file);
  }
  await browser.close();
})();
