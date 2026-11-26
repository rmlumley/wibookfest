// Builds favicon.ico from hand-drawn pixel grids (.txt) and/or PNGs.
//   node make-favicon.js <out.ico> favicon-16.txt favicon-32.txt blocks-48.png
// 16 and 32px are pixel art (G/O/B = brand green/orange/blue, . = clear) because
// the logo's striped blocks blur to mush when scaled that small; tabs on
// high-res screens use the 32px one. 48px is scaled from the real artwork.
// ICO entries are stored as PNG (supported by all current browsers).
const fs = require('fs'), zlib = require('zlib');

const COLORS = { G: [0x7A, 0xB4, 0x43], O: [0xE2, 0x7C, 0x1D], B: [0x98, 0xD4, 0xD4] };

const CRC = new Int32Array(256).map((_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; return c; });
const crc = b => { let c = -1; for (const x of b) c = CRC[(c ^ x) & 255] ^ (c >>> 8); return (c ^ -1) >>> 0; };
const chunk = (type, data) => {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type), data]);
  const c = Buffer.alloc(4); c.writeUInt32BE(crc(td));
  return Buffer.concat([len, td, c]);
};

function gridToPng(text) {
  const rows = text.split(/\r?\n/).filter(r => r.length);
  const h = rows.length, w = rows[0].length;
  if (rows.some(r => r.length !== w)) throw new Error('grid rows must all be the same width');
  const raw = Buffer.alloc(h * (w * 4 + 1));
  rows.forEach((row, y) => [...row].forEach((ch, x) => {
    const o = y * (w * 4 + 1) + 1 + x * 4, c = COLORS[ch];
    if (c) { raw[o] = c[0]; raw[o + 1] = c[1]; raw[o + 2] = c[2]; raw[o + 3] = 255; }
    else if (ch !== '.') throw new Error(`unknown colour "${ch}" in grid`);
  }));
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return { w, h, png: Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr),
    chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]) };
}

function pngSize(buf) { return { w: buf.readUInt32BE(16), h: buf.readUInt32BE(20) }; }

function ico(images) {
  const head = Buffer.alloc(6); head.writeUInt16LE(0, 0); head.writeUInt16LE(1, 2); head.writeUInt16LE(images.length, 4);
  let offset = 6 + 16 * images.length;
  const dir = images.map(({ w, h, png }) => {
    const e = Buffer.alloc(16);
    e[0] = w >= 256 ? 0 : w; e[1] = h >= 256 ? 0 : h; e.writeUInt16LE(1, 4); e.writeUInt16LE(32, 6);
    e.writeUInt32LE(png.length, 8); e.writeUInt32LE(offset, 12); offset += png.length;
    return e;
  });
  return Buffer.concat([head, ...dir, ...images.map(i => i.png)]);
}

const [out, ...inputs] = process.argv.slice(2);
const images = inputs.map(f => {
  if (f.endsWith('.txt')) return gridToPng(fs.readFileSync(f, 'utf8'));
  const png = fs.readFileSync(f); return { ...pngSize(png), png };
});
fs.writeFileSync(out, ico(images));
console.log(`${out}: ${images.map(i => i.w + 'px').join(', ')} (${fs.statSync(out).size} bytes)`);
