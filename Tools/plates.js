// Draws the sheet of number plates:  osascript -l JavaScript Tools/plates.js Assets/Textures/Vehicles/plates.png
// 2048 x 2048. From the top: 9 rows of 4 white plates (private), 5 rows of 4 yellow ones (taxis, autos, goods, buses), 2 rows of 8 yellow ones with two lines.
ObjC.import('AppKit');
function run(argv) {
  const S = 2048, out = argv[0], col = c => $.NSColor.colorWithSRGBRedGreenBlueAlpha(c[0], c[1], c[2], 1), BLK = [.04, .04, .05], WHITE = [.93, .93, .91], YEL = [.96, .74, .06], BLUE = [.05, .16, .5];
  const rect = (x, y, w, h, c, r) => { col(c).setFill; $.NSBezierPath.bezierPathWithRoundedRectXRadiusYRadius($.NSMakeRect(x, y, w, h), r || 0, r || 0).fill; };
  function text(s, cx, cy, maxw, size, c, font) { let a, z; for (;;) { a = $.NSMutableDictionary.alloc.init; a.setObjectForKey($.NSFont.fontWithNameSize(font || 'Arial-BoldMT', size), $.NSFontAttributeName); a.setObjectForKey(col(c), $.NSForegroundColorAttributeName); z = $(s).sizeWithAttributes(a); if (z.width <= maxw) break; size *= .98; } $(s).drawAtPointWithAttributes($.NSMakePoint(cx - z.width / 2, cy - z.height / 2), a); }
  let seed = 41; const rnd = n => { seed = (seed * 1103515245 + 12345) % 2147483648; return Math.floor(seed / 2147483648 * n); }, L = 'ABCDEFGHJKLMNPRSTUVWXYZ', used = {};
  const number = () => { for (;;) { const a = 'GT ' + ('0' + (1 + rnd(9))).slice(-2) + ' ' + L[rnd(L.length)] + L[rnd(L.length)], b = String(1000 + rnd(9000)); if (!used[a + b]) { used[a + b] = 1; return [a, b]; } } };
  const rep = $.NSBitmapImageRep.alloc.initWithBitmapDataPlanesPixelsWidePixelsHighBitsPerSampleSamplesPerPixelHasAlphaIsPlanarColorSpaceNameBytesPerRowBitsPerPixel(null, S, S, 8, 4, true, false, $.NSCalibratedRGBColorSpace, 0, 0);
  $.NSGraphicsContext.setCurrentContext($.NSGraphicsContext.graphicsContextWithBitmapImageRep(rep)); rect(0, 0, S, S, BLK);
  const yellow = [];
  for (let k = 0; k < 56; k++) {
    const x = (k % 4) * 512, y = S - 128 - Math.floor(k / 4) * 128, own = k === 0, n = own ? ['GT 01 GTC', '0001'] : number(), bg = k < 36 ? WHITE : YEL; if (k >= 36) yellow.push(n);   // the first one is the hero's own car
    rect(x, y, 512, 128, BLK); rect(x + 7, y + 7, 498, 114, bg, 8); rect(x + 14, y + 14, 40, 100, k < 36 ? BLUE : BLK, 4); text('GT', x + 34, y + 34, 34, 24, [1, 1, 1]); rect(x + 24, y + 72, 20, 20, [.95, .75, .2], 10);
    text(n.join(' '), x + 280, y + 57, 436, 84, BLK, 'DINCondensed-Bold');
  }
  for (let k = 0; k < 16; k++) { const x = (k % 8) * 256, y = 128 - Math.floor(k / 8) * 128, n = yellow[k];   // the same number as the long plate, for the other end of the vehicle
    rect(x, y, 256, 128, BLK); rect(x + 5, y + 5, 246, 118, YEL, 7); text(n[0], x + 128, y + 87, 226, 58, BLK, 'DINCondensed-Bold'); text(n[1], x + 128, y + 31, 226, 68, BLK, 'DINCondensed-Bold'); }
  $.NSGraphicsContext.currentContext.flushGraphics; rep.representationUsingTypeProperties($.NSBitmapImageFileTypePNG, $.NSDictionary.dictionary).writeToFileAtomically(out, true);
}
