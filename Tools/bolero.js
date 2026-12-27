// Draws the paint of the police jeep on one sheet:  osascript -l JavaScript bolero.js <out.png>   Panels are measured in bolero.py (PANEL), 600 dots to the metre on the sides
ObjC.import('AppKit');
function run(argv) {
  const W = 2400, H = 2048, rep = $.NSBitmapImageRep.alloc.initWithBitmapDataPlanesPixelsWidePixelsHighBitsPerSampleSamplesPerPixelHasAlphaIsPlanarColorSpaceNameBytesPerRowBitsPerPixel(null, W, H, 8, 4, true, false, $.NSCalibratedRGBColorSpace, 0, 0);
  $.NSGraphicsContext.saveGraphicsState; $.NSGraphicsContext.setCurrentContext($.NSGraphicsContext.graphicsContextWithBitmapImageRep(rep));
  const col = c => $.NSColor.colorWithCalibratedRedGreenBlueAlpha(c[0], c[1], c[2], 1), rect = (x, y, w, h, c) => { col(c).setFill; $.NSBezierPath.fillRect($.NSMakeRect(x, y, w, h)); };
  const HI = 'KohinoorDevanagari-Bold', EN = 'Arial-BoldMT', WHITE = [.91, .905, .88], YEL = [.93, .60, .07], NAVY = [.06, .09, .30], RED = [.78, .07, .08], BLUE = [.07, .14, .48];
  function text(s, cx, cy, maxw, size, c, font) { let a, z; for (;;) { a = $.NSMutableDictionary.alloc.init; a.setObjectForKey($.NSFont.fontWithNameSize(font || (/[\u0900-\u097f]/.test(s) ? HI : EN), size), $.NSFontAttributeName); a.setObjectForKey(col(c), $.NSForegroundColorAttributeName); z = $(s).sizeWithAttributes(a); if (z.width <= maxw || size < 8) break; size *= Math.max(.5, maxw / z.width * .99); } $(s).drawAtPointWithAttributes($.NSMakePoint(cx - z.width / 2, cy - z.height / 2), a); }
  // the two sides, seen from outside: 3.8 m long, from .45 m to 1.24 m above the road. Bands in yellow, navy and red as on Mumbai's jeeps
  [[1536, y => (1.8 - y) * 600], [1024, y => (y + 2) * 600]].forEach(([oy, X], side) => {
    const Z = z => oy + (z - .45) * 600; rect(0, Z(.50), 2280, Z(1.112) - Z(.50), WHITE);
    const front = X(-1.99), back = X(1.76), x0 = Math.min(front, back), w = Math.abs(back - front); [[.972, 1.088, YEL], [.888, .972, NAVY], [.775, .888, RED]].forEach(([a, b, c]) => rect(x0, Z(a), w, Z(b) - Z(a), c));
    const doorF = X(-.33), doorB = X(.48), left = side ? doorF : doorB, right = side ? doorB : doorF;
    text('घी टाउन', left, Z(1.034), 400, 58, NAVY); text('पोलीस', right, Z(1.034), 400, 58, NAVY); text('हेल्पलाईन', doorF, Z(.835), 420, 53, WHITE); text('१०९०', doorB, Z(.835), 420, 58, WHITE); text('GHEE TOWN POLICE', X(1.33), Z(1.030), 400, 46, NAVY); text('डायल 100', doorF, Z(.692), 420, 88, NAVY); text('सदैव तुमच्या सेवेत', doorF, Z(.585), 420, 44, NAVY); text('मामू नाका', X(.345), Z(.700), 190, 54, NAVY); text('ठाणे', X(.345), Z(.605), 250, 54, NAVY);
  });
  text('POLICE', 240, 960, 460, 104, BLUE);                                                            // over the back window
  text('POLICE', 760, 950, 460, 124, RED);                                                             // on the bonnet
  rect(1040, 910, 1080, 100, [.90, .36, .03]); text('घी टाउन पोलीस', 1580, 962, 900, 84, WHITE);              // visor on the windscreen
  rect(0, 776, 640, 104, BLUE); rect(6, 782, 628, 92, WHITE); rect(12, 788, 616, 80, BLUE); text('POLICE', 320, 829, 500, 84, WHITE);   // plate on the back bumper
  rect(700, 744, 640, 160, [.05, .05, .05]); rect(708, 752, 624, 144, [.93, .93, .91]); text('GT 01 BA 4099', 1020, 824, 590, 112, [.05, .05, .06], 'ArialNarrow-Bold');   // number plate
  rect(0, 0, 640, 640, WHITE); { const ring = (r, c, w) => { const p = $.NSBezierPath.bezierPathWithOvalInRect($.NSMakeRect(320 - r, 320 - r, 2 * r, 2 * r)); col(c).setStroke; p.lineWidth = w; p.stroke; }; ring(268, YEL, 16); ring(252, NAVY, 14); ring(238, RED, 14); text('पोलीस', 320, 350, 380, 150, NAVY); text('GHEE TOWN', 320, 236, 340, 52, NAVY); }   // cover of the spare wheel
  $.NSGraphicsContext.restoreGraphicsState; rep.representationUsingTypeProperties($.NSBitmapImageFileTypePNG, $.NSDictionary.dictionary).writeToFileAtomically(argv[0], true);
}
