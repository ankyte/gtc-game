// Draws the painted boards that need proper Hindi and Marathi lettering:  osascript -l JavaScript boards.js <tools folder> <out folder>
ObjC.import('AppKit');
function run(argv) {
  const [here, out] = argv; $.NSFileManager.defaultManager.createDirectoryAtPathWithIntermediateDirectoriesAttributesError(out, true, $(), null);
  const col = (r, g, b, a) => $.NSColor.colorWithSRGBRedGreenBlueAlpha(r, g, b, a === undefined ? 1 : a), HI = 'KohinoorDevanagari-Bold', EN = 'Arial-BoldMT', NARROW = 'ArialNarrow-Bold';
  const rect = (x, y, w, h, c) => { col(...c).setFill; $.NSBezierPath.fillRect($.NSMakeRect(x, y, w, h)); };
  const ring = (x, y, r, w, c) => { const p = $.NSBezierPath.bezierPathWithOvalInRect($.NSMakeRect(x - r, y - r, 2 * r, 2 * r)); if (w) { col(...c).setStroke; p.lineWidth = w; p.stroke; } else { col(...c).setFill; p.fill; } };
  const star = (x, y, r, k, n, c) => { const p = $.NSBezierPath.bezierPath; for (let i = 0; i < 2 * n; i++) { const a = Math.PI / 2 + i * Math.PI / n, q = i % 2 ? r * k : r, t = $.NSMakePoint(x + q * Math.cos(a), y + q * Math.sin(a)); i ? p.lineToPoint(t) : p.moveToPoint(t); } p.closePath; col(...c).setFill; p.fill; };
  function text(s, cx, cy, maxw, size, c, font) {   // centred, shrunk to fit
    let f, a, z; for (;;) { f = $.NSFont.fontWithNameSize(font || (/[\u0900-\u097f]/.test(s) ? HI : EN), size); if (!f || f.isNil()) f = $.NSFont.boldSystemFontOfSize(size); a = $.NSMutableDictionary.alloc.init; a.setObjectForKey(f, $.NSFontAttributeName); a.setObjectForKey(col(...c), $.NSForegroundColorAttributeName); z = $(s).sizeWithAttributes(a); if (z.width <= maxw || size < 8) break; size *= Math.max(.5, maxw / z.width * .995); }
    $(s).drawAtPointWithAttributes($.NSMakePoint(cx - z.width / 2, cy - z.height / 2), a);
  }
  function board(name, w, h, draw) {
    const rep = $.NSBitmapImageRep.alloc.initWithBitmapDataPlanesPixelsWidePixelsHighBitsPerSampleSamplesPerPixelHasAlphaIsPlanarColorSpaceNameBytesPerRowBitsPerPixel(null, w, h, 8, 4, true, false, $.NSCalibratedRGBColorSpace, 0, 0);
    $.NSGraphicsContext.saveGraphicsState; $.NSGraphicsContext.setCurrentContext($.NSGraphicsContext.graphicsContextWithBitmapImageRep(rep)); draw(w, h); $.NSGraphicsContext.restoreGraphicsState;
    rep.representationUsingTypeProperties($.NSBitmapImageFileTypePNG, $.NSDictionary.dictionary).writeToFileAtomically(out + '/' + name + '.png', true);
  }
  const W = [.96, .95, .91], RED = [.70, .09, .09], NAVY = [.07, .13, .38], YEL = [.98, .80, .08], BLK = [.05, .05, .06], GOLD = [.95, .78, .25];
  const emblem = (x, y, r) => { star(x, y, r, .82, 16, GOLD); ring(x, y, r * .74, 0, NAVY); ring(x, y, r * .74, r * .06, W); star(x, y, r * .5, .42, 5, W); };
  // police: red over blue, as on the thana boards in the photos
  board('police_main', 2048, 512, (w, h) => { rect(0, 0, w, h, W); rect(14, h * .5, w - 28, h * .5 - 14, RED); rect(14, 14, w - 28, h * .5 - 14, NAVY); rect(14, h * .5 - 4, w - 28, 8, W); emblem(230, h / 2, 190); emblem(w - 230, h / 2, 190); text('घी टाउन पोलीस ठाणे', w / 2, h * .745, 1130, 190, W); text('GHEE TOWN POLICE STATION', w / 2, h * .30, 1130, 130, W); text('MAAMU NAKA  ·  OPEN 24 HOURS  ·  DIAL 100', w / 2, h * .10, 1000, 46, GOLD); });
  [['police_cyber', 'सायबर कक्ष', 'CYBER CELL'], ['police_traffic', 'वाहतूक शाखा', 'TRAFFIC BRANCH'], ['police_help', 'मदत कक्ष', 'HELP DESK']].forEach(q => board(q[0], 1024, 256, (w, h) => { rect(0, 0, w, h, W); rect(8, h * .48, w - 16, h * .52 - 8, RED); rect(8, 8, w - 16, h * .48 - 8, NAVY); text(q[1], w / 2, h * .73, w - 80, 104, W); text(q[2], w / 2, h * .25, w - 80, 92, W); }));
  board('police_notice', 512, 512, (w, h) => { rect(0, 0, w, h, [.93, .92, .87]); rect(0, h - 90, w, 90, RED); text('सूचना फलक', w / 2, h - 45, w - 60, 56, W); for (let i = 0; i < 6; i++) { const x = 30 + (i % 3) * 160, y = 215 - Math.floor(i / 3) * 190; rect(x, y, 134, 168, [[.98, .96, .8], [.86, .92, .98], [1, .9, .86]][i % 3]); text(['WANTED', 'सूचना', 'MISSING', 'अपील', 'CHOR BAZAAR', 'NOTICE'][i], x + 67, y + 146, 118, 24, RED); rect(x + 38, y + 60, 58, 66, [.45, .40, .36]); for (let j = 0; j < 3; j++) rect(x + 14, y + 14 + j * 14, 106, 5, [.45, .45, .47]); } });
  board('police_gate', 1024, 256, (w, h) => { rect(0, 0, w, h, YEL); rect(0, 0, w, 40, RED); rect(0, h - 40, w, 40, NAVY); text('GHEE TOWN POLICE', w / 2, h / 2, w - 90, 120, NAVY); });
  // railway: yellow boards with black letters
  board('rail_name', 2048, 640, (w, h) => { rect(0, 0, w, h, BLK); rect(16, 16, w - 32, h - 32, YEL); text('डब्बा जंक्शन', w / 2, h * .74, w - 260, 230, BLK); text('DABBA JUNCTION', w / 2, h * .37, w - 260, 190, BLK); text('GHEE TOWN SUBURBAN RAILWAY  ·  समुद्रसपाटीपासून ४ मी', w / 2, h * .115, w - 300, 54, BLK); });
  board('rail_front', 2048, 384, (w, h) => { rect(0, 0, w, h, [.10, .24, .42]); rect(12, 12, w - 24, h - 24, [.93, .92, .86]); rect(22, 22, w - 44, h - 44, [.10, .24, .42]); text('डब्बा जंक्शन रेल्वे स्थानक', w / 2, h * .69, w - 200, 140, W); text('DABBA JUNCTION RAILWAY STATION', w / 2, h * .29, w - 200, 116, W); });
  board('rail_ticket', 1024, 256, (w, h) => { rect(0, 0, w, h, NAVY); text('तिकीट घर', w / 2, h * .70, w - 80, 104, W); text('TICKET COUNTER', w / 2, h * .28, w - 80, 86, YEL); });
  [1, 2].forEach(n => board('rail_pf' + n, 512, 256, (w, h) => { rect(0, 0, w, h, NAVY); text('फलाट क्र. ' + n, w / 2, h * .70, w - 50, 84, W); text('PLATFORM ' + n, w / 2, h * .28, w - 50, 66, YEL); }));
  board('rail_phatak', 1024, 384, (w, h) => { rect(0, 0, w, h, BLK); rect(12, 12, w - 24, h - 24, W); text('थांबा · पहा · मग जा', w / 2, h * .77, w - 90, 104, RED); text('PHATAK CROSSING', w / 2, h * .47, w - 90, 100, BLK); text('TRAIN AATI HAI, HERO MAT BAN', w / 2, h * .19, w - 90, 60, BLK); });
  board('toll', 2048, 384, (w, h) => { rect(0, 0, w, h, [.04, .33, .20]); rect(14, 14, w - 28, 8, W); rect(14, h - 22, w - 28, 8, W); text('कागज दिखा!  KAGAZ DIKHA!', w / 2, h * .69, w - 160, 150, W); text('TOLL NAKA  ·  R C  ·  LICENCE  ·  PUC  ·  INSURANCE  ·  CHAI-PAANI', w / 2, h * .28, w - 160, 74, YEL); });
  board('detour', 1024, 384, (w, h) => { rect(0, 0, w, h, [.93, .42, .06]); rect(14, 14, w - 28, h - 28, BLK); rect(24, 24, w - 48, h - 48, [.93, .42, .06]); text('काम चालू रस्ता बंद', w / 2, h * .72, w - 110, 120, BLK); text('FLYOVER NEXT YEAR (SINCE 2009)', w / 2, h * .40, w - 110, 66, BLK); text('⟵  TAKE DIVERSION  ⟵', w / 2, h * .17, w - 110, 62, BLK); });
  // name boards of all forty districts on one sheet, four across and ten down: blue municipal plates, green on the docks and hills, brown for landmarks
  const D = JSON.parse(ObjC.unwrap($.NSString.stringWithContentsOfFileEncodingError(here + '/districts.json', $.NSUTF8StringEncoding, null)));
  board('districts', 2048, 2048, (w, h) => { D.forEach((d, i) => { const cw = 512, ch = 204.8, x = (i % 4) * cw, y = h - (Math.floor(i / 4) + 1) * ch, c = { 'Inner City': [.05, .17, .45], 'Docks & Hills': [.03, .31, .20], 'Landmark': [.36, .16, .07] }[d.zone]; rect(x, y, cw, ch, W); rect(x + 7, y + 7, cw - 14, ch - 14, c); text(d.hi, x + cw / 2, y + ch * .70, cw - 56, 78, W); text(d.name.toUpperCase(), x + cw / 2, y + ch * .33, cw - 56, 52, W); text('GHEE TOWN MUNICIPAL CORPORATION', x + cw / 2, y + ch * .12, cw - 80, 15, [.85, .86, .82]); }); });
  return 'boards ok ' + D.length;
}
