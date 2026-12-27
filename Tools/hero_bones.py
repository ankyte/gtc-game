"""The 52 bones of the player, as Mixamo names them, parents first. HeroBody.cs has the same list."""
FULL = ['Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head']; PARENT = [-1, 0, 1, 2, 3, 4]
def _add(n, p): FULL.append(n); PARENT.append(FULL.index(p))
for s in ('Left', 'Right'):
    for n, p in ((s + 'Shoulder', 'Spine2'), (s + 'Arm', s + 'Shoulder'), (s + 'ForeArm', s + 'Arm'), (s + 'Hand', s + 'ForeArm')): _add(n, p)
for s in ('Left', 'Right'):
    for n, p in ((s + 'UpLeg', 'Hips'), (s + 'Leg', s + 'UpLeg'), (s + 'Foot', s + 'Leg'), (s + 'ToeBase', s + 'Foot')): _add(n, p)
for s in ('Left', 'Right'):
    for f in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky'):
        for i in (1, 2, 3): _add(f'{s}Hand{f}{i}', f'{s}Hand{f}{i - 1}' if i > 1 else s + 'Hand')
