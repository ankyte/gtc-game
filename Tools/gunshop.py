"""Prep for convert.py: the downloaded gun shop gets a board of its own and marks for the game."""
KEEP = True; exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_kit.py')).read())
for o in list(sc.objects):
    if o.type == 'MESH' and re.search('decal|^sign$|signBracket|gunStoresign', o.name): bpy.data.objects.remove(o)
board, letter, red, lamp = mat('gs board', (.055, .10, .075)), mat('gs letter', (.88, .80, .56)), mat('gs red', (.62, .07, .05)), mat('gs lamp', (1, .85, .6), sub='Light')
box((-2.55, -1.12, 2.28), (2.55, -1.02, 3.22), board, .015); box((-2.62, -1.14, 3.2), (2.62, -1.0, 3.28), red, .01); box((-2.62, -1.14, 2.2), (2.62, -1.0, 2.28), red, .01)
text('BHANGAAR & SONS', (0, -1.125, 2.86), .47, letter); text('ARMS  ·  AMMUNITION  ·  REPAIRS      LIC. No. 420 GHEE TOWN', (0, -1.125, 2.46), .165, letter)
for x in (-1.6, 0, 1.6): cyl((x, -1.12, 3.36), (x, -1.5, 3.42), .018, board, 8); box((x - .16, -1.62, 3.36), (x + .16, -1.44, 3.42), lamp, .01)
mark('Door', (0, -1.7, 0)); mark('Gate', (0, -2.6, 0)); mark('Desk', (0, -1.7, 0)); mark('Dealer', (1.9, -1.6, 0)); bpy.context.view_layer.update()
