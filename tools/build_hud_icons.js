// Makes the HUD button pictures (workspace/art/hud/*.png) for the Crushing Victory button.
//   node tools/build_hud_icons.js [workspace/art/hud]
// The look follows the game's own round HUD buttons (black disc, light ring): the glyph is "punch-blast"
// by Lorc from game-icons.net (CC BY 3.0, credited in THIRD_PARTY_NOTICES.txt), a fist breaking out of a
// burst. On: red burst and white fist, light ring. Off: the same in greys. 128 px on a clear ground.
// Needs Node with the "playwright" package and its Chromium (any machine; the game's PC is not needed).
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const dir = path.resolve(process.argv[2] || 'workspace/art/hud');
const SOURCE = 'lorc/punch-blast';
const LOOKS = {
  crush_on:  { ring: '#f2f0ea', burst: '#c8343a', fist: '#f2f0ea' },
  crush_off: { ring: '#a9a7a2', burst: '#5e5c58', fist: '#b4b2ad' },
};
function button(d, o) {
  return `<svg width="128" height="128" viewBox="0 0 128 128" xmlns="http://www.w3.org/2000/svg">
  <circle cx="64" cy="64" r="58" fill="#0d0d10" stroke="${o.ring}" stroke-width="7"/>
  <circle cx="64" cy="64" r="29" fill="${o.fist}"/>
  <g transform="translate(64 64) scale(0.19) translate(-256 -256)">
    <path d="${d}" fill="${o.burst}" stroke="#0d0d10" stroke-width="10" paint-order="stroke"/></g></svg>`;
}
(async () => {
  const res = await fetch(`https://raw.githubusercontent.com/game-icons/icons/master/${SOURCE}.svg`);
  if (!res.ok) throw new Error(`${SOURCE}: ${res.status}`);
  const d = (await res.text()).match(/<path fill="#fff" d="([^"]+)"/)[1];
  fs.mkdirSync(dir, { recursive: true });
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 128, height: 128 }, deviceScaleFactor: 1 });
  for (const [file, look] of Object.entries(LOOKS)) {
    await page.setContent(`<body style="margin:0;background:transparent">${button(d, look)}</body>`);
    await page.screenshot({ path: path.join(dir, file + '.png'), omitBackground: true });
    console.log(file);
  }
  await browser.close();
})();
