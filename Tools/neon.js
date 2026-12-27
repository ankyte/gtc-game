// Draws the neon signs into one picture:  osascript -l JavaScript neon.js <out.png>   (left to right, top to bottom: 8 square signs that hang over the street, 8 wide ones for the wall)
ObjC.import('AppKit');
function run(argv) {
  const N = 2048, col = (h, a) => $.NSColor.colorWithSRGBRedGreenBlueAlpha(parseInt(h.slice(0, 2), 16) / 255, parseInt(h.slice(2, 4), 16) / 255, parseInt(h.slice(4, 6), 16) / 255, a === undefined ? 1 : a);
  const rep = $.NSBitmapImageRep.alloc.initWithBitmapDataPlanesPixelsWidePixelsHighBitsPerSampleSamplesPerPixelHasAlphaIsPlanarColorSpaceNameBytesPerRowBitsPerPixel(null, N, N, 8, 4, true, false, $.NSCalibratedRGBColorSpace, 0, 0);
  $.NSGraphicsContext.saveGraphicsState; $.NSGraphicsContext.setCurrentContext($.NSGraphicsContext.graphicsContextWithBitmapImageRep(rep)); col('000000').setFill; $.NSBezierPath.fillRect($.NSMakeRect(0, 0, N, N));
  const HI = 'KohinoorDevanagari-Medium', ROUND = 'ArialRoundedMTBold', THIN = 'AvenirNext-Medium', SCRIPT = 'SnellRoundhand-Bold';
  const pale = h => { const f = i => Math.round(parseInt(h.slice(i, i + 2), 16) * .35 + 255 * .65).toString(16).padStart(2, '0'); return f(0) + f(2) + f(4); };
  function glow(h, blur) { const s = $.NSShadow.alloc.init; s.setShadowColor(col(h, 1)); s.setShadowBlurRadius(blur); s.setShadowOffset($.NSMakeSize(0, 0)); s.set; }
  // a tube: three passes, a wide weak glow, a narrow strong one and the pale core
  function tube(path, h, w) { [[w * 1.7, 46, .55], [w * 1.25, 20, 1]].forEach(q => { $.NSGraphicsContext.saveGraphicsState; glow(h, q[1]); col(h, q[2]).setStroke; path.lineWidth = q[0]; path.lineCapStyle = 1; path.lineJoinStyle = 1; path.stroke; $.NSGraphicsContext.restoreGraphicsState; }); col(pale(h)).setStroke; path.lineWidth = w * .62; path.stroke; }
  function text(s, cx, cy, maxw, size, h, font) {
    let a, z; for (;;) { a = $.NSMutableDictionary.alloc.init; a.setObjectForKey($.NSFont.fontWithNameSize(font || (/[\u0900-\u097f]/.test(s) ? HI : ROUND), size), $.NSFontAttributeName); z = $(s).sizeWithAttributes(a); if (z.width <= maxw || size < 12) break; size *= Math.max(.5, maxw / z.width * .99); }
    const at = $.NSMakePoint(cx - z.width / 2, cy - z.height / 2); [[46, .5], [18, 1]].forEach(q => { $.NSGraphicsContext.saveGraphicsState; glow(h, q[0]); a.setObjectForKey(col(h, q[1]), $.NSForegroundColorAttributeName); $(s).drawAtPointWithAttributes(at, a); $.NSGraphicsContext.restoreGraphicsState; });
    a.setObjectForKey(col(pale(h)), $.NSForegroundColorAttributeName); a.setObjectForKey(col(h), $.NSStrokeColorAttributeName); a.setObjectForKey($(-5), $.NSStrokeWidthAttributeName); $(s).drawAtPointWithAttributes(at, a);
  }
  const box = (x, y, w, h, r) => $.NSBezierPath.bezierPathWithRoundedRectXRadiusYRadius($.NSMakeRect(x, y, w, h), r, r), oval = (x, y, rx, ry) => $.NSBezierPath.bezierPathWithOvalInRect($.NSMakeRect(x - rx, y - ry, 2 * rx, 2 * ry));
  const line = (...p) => { const b = $.NSBezierPath.bezierPath; b.moveToPoint($.NSMakePoint(p[0], p[1])); for (let i = 2; i < p.length; i += 2) b.lineToPoint($.NSMakePoint(p[i], p[i + 1])); return b; };
  const PINK = 'FF2E88', CYAN = '22E0FF', AMBER = 'FF9A1E', GREEN = '3CFF6A', RED = 'FF3326', BLUE = '3E6BFF', VIOLET = 'B04CFF', YEL = 'FFE23C';
  const sq = [
    (x, y) => { tube(box(x + 34, y + 34, 444, 444, 40), AMBER, 13); text('चाय', x + 256, y + 318, 330, 190, PINK); tube(line(x + 170, y + 190, x + 186, y + 92, x + 306, y + 92, x + 322, y + 190, x + 170, y + 190), CYAN, 12); tube(oval(x + 340, y + 145, 26, 32), CYAN, 10); },
    (x, y) => { tube(oval(x + 256, y + 256, 218, 218), VIOLET, 14); text('BAR', x + 256, y + 300, 330, 150, PINK); tube(line(x + 190, y + 210, x + 256, y + 140, x + 322, y + 210, x + 190, y + 210), CYAN, 11); tube(line(x + 256, y + 140, x + 256, y + 84, x + 216, y + 84, x + 296, y + 84), CYAN, 11); },
    (x, y) => { tube(line(x + 196, y + 470, x + 316, y + 470, x + 316, y + 376, x + 410, y + 376, x + 410, y + 256, x + 316, y + 256, x + 316, y + 164, x + 196, y + 164, x + 196, y + 256, x + 102, y + 256, x + 102, y + 376, x + 196, y + 376, x + 196, y + 470), GREEN, 15); text('24', x + 256, y + 316, 200, 120, 'E8FFF0'); text('MEDICAL', x + 256, y + 84, 430, 92, GREEN); },
    (x, y) => { tube(box(x + 40, y + 40, 432, 432, 24), RED, 12); text('LODGE', x + 256, y + 350, 370, 130, YEL); text('AC · NON AC', x + 256, y + 236, 360, 60, CYAN); tube(line(x + 150, y + 126, x + 350, y + 126, x + 306, y + 166), PINK, 12); tube(line(x + 350, y + 126, x + 306, y + 86), PINK, 12); },
    (x, y) => { tube(oval(x + 256, y + 256, 222, 222), GREEN, 13); text('पान', x + 256, y + 296, 320, 190, GREEN); text('SHOP', x + 256, y + 130, 250, 84, AMBER); },
    (x, y) => { tube(box(x + 36, y + 36, 440, 440, 90), PINK, 12); text('JUICE', x + 256, y + 170, 360, 130, AMBER); tube(oval(x + 256, y + 340, 82, 82), AMBER, 12); [0, 60, 120].forEach(d => { const c = 58 * Math.cos(d * Math.PI / 180), e = 58 * Math.sin(d * Math.PI / 180); tube(line(x + 256 - c, y + 340 - e, x + 256 + c, y + 340 + e), YEL, 6); }); tube(line(x + 310, y + 410, x + 350, y + 446), GREEN, 11); },
    (x, y) => { tube(box(x + 40, y + 40, 432, 432, 30), CYAN, 12); text('SALON', x + 256, y + 360, 370, 130, PINK); [0, 1, 2, 3].forEach(i => tube(line(x + 150 + i * 60, y + 110, x + 180 + i * 60, y + 250), i % 2 ? RED : BLUE, 14)); },
    (x, y) => { tube(box(x + 160, y + 170, 192, 300, 30), BLUE, 13); tube(line(x + 224, y + 214, x + 288, y + 214), CYAN, 11); text('MOBILE', x + 256, y + 96, 420, 104, CYAN); text('₹', x + 256, y + 336, 120, 140, YEL); }];
  const wide = [
    (x, y) => { tube(box(x + 26, y + 26, 972, 204, 50), CYAN, 11); text('OPEN 24 x 7', x + 512, y + 128, 860, 140, PINK); }, (x, y) => { text('Ghee Town Talkies', x + 512, y + 144, 940, 170, AMBER, SCRIPT); tube(line(x + 130, y + 44, x + 894, y + 44), PINK, 11); },
    (x, y) => { tube(box(x + 26, y + 26, 972, 204, 24), YEL, 11); text('वडा पाव', x + 300, y + 128, 460, 150, RED); text('HOT', x + 750, y + 128, 360, 140, AMBER); }, (x, y) => { text('CYBER CAFE', x + 512, y + 140, 900, 160, CYAN, THIN); tube(line(x + 90, y + 40, x + 934, y + 40), VIOLET, 11); },
    (x, y) => { tube(box(x + 26, y + 26, 972, 204, 100), RED, 12); text('बिर्याणी HOUSE', x + 512, y + 128, 840, 136, YEL); }, (x, y) => { text('Thanda Soda', x + 512, y + 136, 880, 180, CYAN, SCRIPT); },
    (x, y) => { tube(box(x + 26, y + 26, 972, 204, 20), VIOLET, 11); text('TATTOO', x + 350, y + 128, 560, 150, PINK); text('PIERCING', x + 800, y + 128, 320, 80, CYAN); }, (x, y) => { tube(box(x + 26, y + 26, 972, 204, 20), GREEN, 11); text('CHINESE', x + 512, y + 128, 800, 150, RED); }];
  sq.forEach((f, i) => f((i % 4) * 512, N - 512 - Math.floor(i / 4) * 512)); wide.forEach((f, i) => f((i % 2) * 1024, 1024 - 256 - Math.floor(i / 2) * 256));
  $.NSGraphicsContext.restoreGraphicsState; rep.representationUsingTypeProperties($.NSBitmapImageFileTypePNG, $.NSDictionary.dictionary).writeToFileAtomically(argv[0], true);
}
