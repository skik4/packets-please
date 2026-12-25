// Рисует Assets/app.ico из тех же контуров, что и значок в трее: node tools/make-icon.js
const fs = require('fs'), zlib = require('zlib'), path = require('path');
const c = { color: '#5C8A34', light: '#A5CB74', dark: '#36531E', pad: '#8FA872' };
const big = [
  ['M11 0h10v1h2v2h1v4h-1v2h-2v1h-10v-1h-2v-2h-1v-4h1v-2h2z', '#1A120B'], ['M11 1h10v1h2v5h-2v2h-10v-2h-2v-5h2z', '#7A5430'],
  ['M11 2h8v1h-8zM10 3h1v2h-1z', '#C79A66'], ['M11 7h10v2h-10z', '#4C321B'], ['M13 10h6v6h-6z', '#1A1A17'], ['M14 10h4v5h-4z', '#6E6F65'],
  ['M14 10h2v5h-2z', '#B3B4A8'], ['M1 15h30v12h-30z', '#121110'], ['M2 16h28v10h-28z', c.color], ['M2 16h28v1h-28zM2 17h1v8h-1z', c.light],
  ['M2 24h28v2h-28zM29 17h1v8h-1z', c.dark], ['M4 28h24v3h-24z', '#121110'], ['M4 28h24v1h-24z', c.dark]];
const small = [
  ['M5 0h6v1h1v3h-1v1h-6v-1h-1v-3h1z', '#8A5C33'], ['M5 1h4v1h-4z', '#C79A66'], ['M7 5h2v3h-2z', '#A3A49B'],
  ['M1 8h14v5h-14z', c.color], ['M1 8h14v1h-14z', c.light], ['M2 14h12v2h-12z', c.pad]];

function rasterize(shapes, grid) {
  const px = new Uint8Array(grid * grid * 4);
  for (const [d, color] of shapes) {
    const rgb = [1, 3, 5].map(i => parseInt(color.substr(i, 2), 16)), edges = [];
    let x = 0, y = 0, sx = 0, sy = 0;
    for (const m of d.matchAll(/([Mhvz])([-\d ]*)/g)) {
      const n = m[2].trim().split(/\s+/).map(Number);
      if (m[1] === 'M') { [x, y] = n; sx = x; sy = y; }
      else if (m[1] === 'h') x += n[0];
      else { const to = m[1] === 'v' ? y + n[0] : sy; edges.push([x, Math.min(y, to), Math.max(y, to)]); y = to; if (m[1] === 'z') x = sx; }
    }
    for (let j = 0; j < grid; j++) for (let i = 0; i < grid; i++)
      if (edges.filter(e => e[0] <= i && e[1] <= j && j < e[2]).length % 2) px.set([...rgb, 255], (j * grid + i) * 4);
  }
  return px;
}
// целые кратности повторяют точки, остальные размеры усредняют
function scale(src, from, to) {
  const out = new Uint8Array(to * to * 4), n = 16;
  for (let y = 0; y < to; y++) for (let x = 0; x < to; x++) {
    let r = 0, g = 0, b = 0, a = 0;
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
      const o = (Math.floor((y + (j + .5) / n) * from / to) * from + Math.floor((x + (i + .5) / n) * from / to)) * 4;
      if (src[o + 3]) { r += src[o]; g += src[o + 1]; b += src[o + 2]; a++; }
    }
    if (a) out.set([r / a, g / a, b / a, a * 255 / n / n].map(Math.round), (y * to + x) * 4);
  }
  return out;
}
function png(px, size) {
  const chunk = (type, data) => { const body = Buffer.concat([Buffer.from(type), data]), len = Buffer.alloc(4), crc = Buffer.alloc(4); len.writeUInt32BE(data.length); crc.writeUInt32BE(zlib.crc32(body)); return Buffer.concat([len, body, crc]); };
  const head = Buffer.alloc(13); head.writeUInt32BE(size, 0); head.writeUInt32BE(size, 4); head.set([8, 6, 0, 0, 0], 8);
  const raw = Buffer.concat(Array.from({ length: size }, (_, y) => Buffer.concat([Buffer.from([0]), Buffer.from(px.buffer, y * size * 4, size * 4)])));
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
const images = [16, 20, 24, 32, 48, 64, 256].map(s => [s, png(s < 24 ? scale(rasterize(small, 16), 16, s) : scale(rasterize(big, 32), 32, s), s)]);
const head = Buffer.alloc(6 + 16 * images.length); head.writeUInt16LE(1, 2); head.writeUInt16LE(images.length, 4);
let at = head.length;
images.forEach(([s, data], i) => { const o = 6 + i * 16; head[o] = head[o + 1] = s & 255; head.writeUInt16LE(1, o + 4); head.writeUInt16LE(32, o + 6); head.writeUInt32LE(data.length, o + 8); head.writeUInt32LE(at, o + 12); at += data.length; });
fs.writeFileSync(path.join(__dirname, '../src/PacketsPlease/Assets/app.ico'), Buffer.concat([head, ...images.map(i => i[1])]));
