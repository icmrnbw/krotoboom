"""Renders every picture of the game into Assets/Resources/Comic: python3 build.py [group ...]

Sprites are packed into atlases described by atlas.json (rect, pivot, pixels per unit, 9-slice border).
Material sheets hold plain colour (RGB) and how light or dark the spot leans (A): the shaders add light, dots and ink.
"""
import json
import os
import sys
import time
from concurrent.futures import ProcessPoolExecutor
import cv2
import numpy as np
from PIL import Image
import bg
import cast
import fx
import gear
import hats
import hook
import iron
import nuke
import talk
import props
import tiles
import ui
from eng import *

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Resources', 'Comic')
TEAM = ('red', 'blue')
WORLD = .85                 # world units per sample unit (a mole is 75 sample units tall)
MU = .75 * WORLD            # world units per mole unit (a mole is 100 mole units tall)


def drawn(fn, box, k, density, seed=1, ppu=None, args=()):
    """Draws fn on a canvas covering box = (x0, y0, x1, y1) in fn's own units.
    k: sample units per fn unit; density: texture pixels per fn unit. Returns (rgba, pivot px, ppu)."""
    x0, y0, x1, y1 = box
    S = max(2.0, 2 * density / k)
    cv = Cv((x1 - x0) * k, (y1 - y0) * k, S, seed)
    with cv.push(scale(k) @ move(-x0, -y0)):
        fn(cv, *args)
    a = cv.out(density / k)
    return a, (-x0 * density, -y0 * density), ppu if ppu else density


def crop(a, piv, m=2):
    ys, xs = np.nonzero(a[..., 3] > 2)
    if len(ys) == 0:
        return a, piv
    y0, y1, x0, x1 = max(0, ys.min() - m), min(a.shape[0], ys.max() + 1 + m), max(0, xs.min() - m), min(a.shape[1], xs.max() + 1 + m)
    return a[y0:y1, x0:x1], (piv[0] - x0, piv[1] - (a.shape[0] - y1))


# ---------------- the list of sprites: (atlas, name, function name, arguments) ----------------

def jobs():
    j = []
    for who in cast.WHO:
        for p in cast.parts(who):
            j.append(('cast', f'{who}_{p}', 'part', (who, p)))
        j.append(('ui', f'face_{who}', 'face', (who,)))
    for t in (0, 1):
        for p in iron.parts(t):
            if p in iron.OWN:
                j.append(('cast', f'iron{t}_{p}', 'iron', (t, p)))
            elif t == 0:
                j.append(('cast', f'iron_{p}', 'iron', (t, p)))
        j.append(('ui', f'face_iron{t}', 'ironface', (t,)))
    j.append(('cast', 'scrap', 'scrap', ()))
    for n in gear.HELD:
        j.append(('cast', 'arm_' + n, 'held', (n,)))
    j.append(('cast', 'arm_rat0', 'heldrat', (0,)))
    for n in sorted({h[4][0] for h in gear.HELD.values() if h[4]}):
        j.append(('cast', 'load_' + n, 'load', (n,)))
    for n in gear.PROPS:
        j.append(('cast', 'idle_' + n, 'idle', (n,)))
    j.append(('cast', 'grave', 'grave', ()))
    j += [('cast', 'hat_' + n, 'hat', (n,)) for n in hats.ALL] + [('cast', f'face_{w}_bare', 'face', (w, True)) for w in hats.WEARERS]
    for t in (0, 1):
        for f in range(3):
            j.append(('world', f'{TEAM[t]}_flag{f}', 'flag', (t, f)))
    for n in props.ALL:
        j.append(('world', 'prop_' + n, 'prop', (n,)))
    for f in range(3):
        j += [('world', f'stairs{f}_{"r" if d > 0 else "l"}', 'stairs', (f, d)) for d in (1, -1)]
        j.append(('world', f'foam{f}', 'foam', (f,)))
    j += [('world', n, 'place', (n,)) for n in props.PLACES]
    j += [('world', n, 'piece', (n,)) for n in props.PIECES] + [('world', f'grass{i}', 'grass', (i,)) for i in range(4)]
    j += [('world', 'foam_ink', 'foam', (None,)), ('world', 'bubble', 'foam', ('bubble',)), ('world', 'shade', 'shade', ())]
    j += [('world', 'shot_acid', 'gear', ('acid',)), ('world', 'shot_acidbarrel', 'gear', ('acidbarrel',))]
    for n, fn in (('rocket', 'rocket'), ('shell', 'shell'), ('grenade', 'grenade'), ('cluster', 'cluster'), ('bomblet', 'bomblet'), ('molotov', 'molotov'),
                  ('dynamite', 'dynamite'), ('megabomb', 'megabomb'), ('nuke', 'nuke'), ('drill', 'drill'), ('mshell', 'mshell'), ('minirocket', 'minirocket'), ('seeker', 'seeker'),
                  ('harpoon', 'harpoon'), ('grapnel', 'grapnel'), ('bitten', 'bitten'), ('cracks', 'cracks'), ('winch', 'winch'), ('peg', 'peg'), ('ball', 'ball'), ('sticky', 'sticky'), ('gascan', 'gascan'), ('vacuum', 'vacuum'), ('mine', 'mine'), ('napalm', 'napalm')):
        j.append(('world', 'shot_' + n, 'gear', (fn,)))
    for f in range(3):
        j.append(('world', f'shot_rat{f}', 'rat', (f,)))
        j.append(('world', f'wire{f}', 'wire', (f,)))
    j += [('fx', f'boom{f}', 'boom', (f,)) for f in range(4)] + [('fx', 'rays', 'rays', ()), ('fx', 'lines', 'lines', ()), ('fx', 'halo', 'halo', ()), ('fx', 'slash', 'slash', ())]
    j += [('fx', f'smoke{i}', 'puff', (i + 1, True)) for i in range(3)] + [('fx', f'dust{i}', 'puff', (i + 4, False)) for i in range(3)]
    j += [('fx', f'flame{i}', 'flame', (i,)) for i in range(4)] + [('fx', f'rock{i}', 'bit', ('rock', i, 14)) for i in range(3)] + [('fx', f'splinter{i}', 'bit', ('splinter', i, 24)) for i in range(2)]
    j += [('fx', f'shard{i}', 'bit', ('shard', i, 14)) for i in range(2)] + [('fx', 'spark', 'bit', ('spark', None, 26)), ('fx', 'ember', 'bit', ('ember', None, 8)), ('fx', 'drop', 'bit', ('drop', None, 16))]
    j += [('fx', f'crown{i}', 'crown', (i,)) for i in range(2)] + [('fx', f'muzzle{i}', 'muzzle', (i,)) for i in range(2)]
    j += [('fx', n, 'basic', (n,)) for n in ('disc', 'white', 'marker', 'aimdot', 'ring', 'flake')]
    j += [('words', 'word_' + n, 'word', (n,)) for n in fx.WORDS]
    j += [('ui', 'plate', 'plate', ('#17100f', .87, ui.CREAM)), ('ui', 'plate_red', 'plate', ('#a3271f', .97, ui.CREAM)), ('ui', 'plate_dim', 'plate', ('#17100f', .8, '#7a6a55')),
          ('ui', 'plate_bone', 'plate', ('#e9d8ae', 1.0, '#0d0b0c')), ('ui', 'plate_blue', 'plate', ('#235c9c', .97, ui.CREAM)), ('ui', 'tag', 'tag', ()), ('ui', 'bar', 'bar', ())]
    j += [('ui', 'frame', 'frame', (ui.CREAM,)), ('ui', 'frame_red', 'frame', ('#e2392c',)), ('ui', 'frame_dim', 'frame', ('#6d5f4d',))]
    j += [('ui', 'ic_' + n, 'icon', (n,)) for n in ui.ICONS] + [('ui', 'wp_' + n, 'weapon', (n,)) for n in gear.ICONS]
    j += [('title', 'logo', 'logo', ())] + [('nuke', n, 'nuke', (n,)) for n in nuke.ALL]
    j += [('talk', 'talk_' + n, 'talk', (n,)) for n in talk.ICONS] + [('talk', n, 'cloud', (n,)) for n in talk.CLOUDS]
    return j


def render(job):
    atlas, name, what, a = job
    border = None
    if what == 'part':
        # one Unity unit = one mole unit; the pivot is the joint
        fn, box, piv = cast.parts(a[0])[a[1]]
        im, p, _ = drawn(fn, box, .75, 5, seed=3 + list(cast.WHO).index(a[0]))
        r = (im, (p[0] + piv[0] * 5, p[1] + piv[1] * 5), 5)
    elif what == 'iron':
        fn, box, piv = iron.parts(a[0])[a[1]]
        im, p, _ = drawn(fn, box, .75, 5, seed=9)
        r = (im, (p[0] + piv[0] * 5, p[1] + piv[1] * 5), 5)
    elif what == 'ironface':
        im, p = iron.face(a[0], 2.6)
        r = (im, p, 260)
    elif what == 'held':
        r = drawn(gear.HELD[a[0]][0], (-60, -60, 90, 80), .75, 4)
    elif what == 'heldrat':
        r = drawn(lambda cv: gear.rat(cv, a[0]), (-50, -6, 40, 44), .75, 4)
    elif what == 'load':
        r = drawn(getattr(gear, a[0]), (-50, -40, 50, 50), .75, 4)
    elif what == 'idle':
        r = drawn(gear.PROPS[a[0]], (-50, -60, 60, 60), .75, 5)
    elif what == 'grave':
        r = drawn(cast.grave, (-50, -8, 50, 80), .75, 5)
    elif what == 'hat':
        im, p, _ = drawn(hats.ALL[a[0]], hats.BOX, .75, 5, seed=40 + list(hats.ALL).index(a[0]))
        r = (im, (p[0] + hats.JOINT[0] * 5, p[1] + hats.JOINT[1] * 5), 5)
    elif what == 'scrap':
        r = drawn(iron.scrap, (-50, -8, 50, 60), .75, 5)
    elif what == 'prop':
        r = drawn(props.ALL[a[0]], (-90, -70, 90, 140), 1, 4 * WORLD, ppu=4)
    elif what == 'stairs':
        # world pixels; the pivot is the centroid of the wedge the physics uses
        q = [(0, 14), (200, 110), (200, 150), (0, 26)]
        A = cx = cy = 0
        for (x0, y0), (x1, y1) in zip(q, q[1:] + q[:1]):
            c = x0 * y1 - x1 * y0
            A += c / 2; cx += (x0 + x1) * c; cy += (y0 + y1) * c
        cx, cy = cx / 6 / A * a[1], cy / 6 / A
        x0, x1 = (-14, 214) if a[1] > 0 else (-214, 14)
        im, p, _ = drawn(lambda cv: props.stairs(cv, *a), (x0, -20, x1, 166), 1 / WORLD, 3)
        r = (im, (p[0] + cx * 3, p[1] + cy * 3), 3)
    elif what == 'foam':
        fn = props.foam_ink if a[0] is None else props.bubble if a[0] == 'bubble' else lambda cv: props.foam(cv, *a)
        r = drawn(fn, (-64, -64, 64, 64), 1, 1.3, ppu=65 if a[0] != 'bubble' else 65)
    elif what == 'piece':
        r = drawn(props.PIECES[a[0]], (-26, -8, 26, 50), 1 / WORLD, 4)
    elif what == 'place':
        # world pixels; the origin is the middle of the block it covers (or of the thing itself)
        fn, q = props.PLACES[a[0]]
        r = drawn(fn, (-q, -q, q, q), 1 / WORLD, {'lava': 1.3, 'meteor': 1.3, 'wheel': 1.3, 'earth': 4, 'boulder': 3, 'sail0': 3, 'sail1': 3, 'chute': 3, 'mast': 3, 'arm': 3, 'net0': 3, 'net1': 3, 'wisp0': 2, 'wisp1': 2}.get(a[0], 4))
    elif what == 'grass':
        r = drawn(lambda cv: props.grass(cv, *a), (-20, -4, 20, 18), 1 / WORLD, 4)
    elif what == 'shade':
        r = drawn(lambda cv: props.shade(cv, 188, 128), (-6, -4, 216, 132), 1, 1.5)
    elif what == 'flag':
        r = drawn(lambda cv: props.flag(cv, *a), (-10, -60, 90, 50), 1, 4 * WORLD, ppu=4)
    elif what == 'gear':
        r = drawn(getattr(gear, a[0]), (-60, -50, 84, 50) if a[0] in ('grapnel', 'bitten', 'cracks', 'winch', 'peg') else (-44, -20, 44, 50), .75, 5 * MU, ppu=5)
    elif what == 'wire':
        # world pixels; one loop of the cable and 2 more at either end, the pivot is its middle
        im, p, _ = drawn(lambda cv: hook.strand(cv, *a), (-18, -hook.SPARE, 18, hook.LOOP + hook.SPARE), 1 / WORLD, 4)
        im = hook.seamless(im, 4)
        r = (im, (p[0], im.shape[0] / 2), 4)
    elif what == 'rat':
        r = drawn(lambda cv: gear.rat(cv, a[0]), (-50, -6, 40, 44), .75, 5 * MU, ppu=5)
    elif what == 'boom':
        r = drawn(lambda cv: fx.boom(cv, *a), (-135, -130, 135, 130), 1, 2.6, ppu=260)
    elif what == 'rays':
        r = drawn(fx.rays, (-200, -200, 200, 200), 1, 1.8, ppu=180)
    elif what in ('lines', 'halo'):
        r = drawn(getattr(fx, what), (-104, -104, 104, 104), 1, 2.4, ppu=240)
    elif what == 'slash':
        r = drawn(fx.slash, (-10, -64, 70, 70), 1, 4, ppu=4)
    elif what == 'puff':
        r = drawn(lambda cv: fx.puff(cv, *a), (-50, -48, 50, 48), 1, 3.2, ppu=320)
    elif what == 'flame':
        r = drawn(lambda cv: fx.flame(cv, *a), (-34, -6, 34, 72), 1, 3, ppu=180)
    elif what == 'bit':
        n, sd, half = a
        r = drawn(getattr(fx, n), (-half - 4, -half - 4, half + 4, half + 4), 1, 80 / half / 2, ppu=80, args=() if sd is None else (sd,))
    elif what == 'crown':
        r = drawn(lambda cv: fx.crown(cv, *a), (-100, -12, 100, 130), 1, 2, ppu=200)
    elif what == 'muzzle':
        r = drawn(lambda cv: fx.muzzle(cv, *a), (-10, -28, 54, 28), 1, 4 * WORLD, ppu=4)
    elif what == 'basic':
        fn = dict(disc=lambda c: c.flat(EL(0, 0, 50, 50), '#ffffff'), white=lambda c: c.flat(P((-60, -60), (60, -60), (60, 60), (-60, 60)), '#ffffff'),
                  marker=lambda c: c.part(P((-46, 30), (46, 30), (0, -40)), '#ffd16e', 9, tex=.7, ow=9, bias=.12),
                  aimdot=lambda c: (c.flat(EL(0, 0, 50, 50), INK), c.flat(EL(0, 0, 33, 33), ui.CREAM)), flake=lambda c: (c.flat(EL(0, 0, 50, 50), INK), c.flat(EL(0, 0, 40, 40), '#fffbe8')),
                  ring=lambda c: [c.flat(LN(4.4, *[(48 * math.cos(t), 48 * math.sin(t)) for t in np.linspace(i * .5236, i * .5236 + .3, 6)]), '#ffffff') for i in range(12)])[a[0]]
        big = a[0] == 'disc'
        box = (-50, -50, 50, 50) if a[0] == 'white' else (-60, -60, 60, 60)
        d = 5 if big else .3 if a[0] == 'white' else 1.6
        r = drawn(fn, box, 1, d, ppu=100 * d)
    elif what == 'word':
        t, ang = fx.WORDS[a[0]]
        w = fx.word(t, ang, 130)
        r = (w, (w.shape[1] / 2, w.shape[0] / 2), 100)
    elif what == 'plate':
        w = ui.plate(*a)
        q = int(24 * ui.PPU)
        return atlas, name, w, (w.shape[1] / 2, w.shape[0] / 2), 100 * ui.PPU, (q, q, q, q)
    elif what == 'frame':
        w = ui.frame(*a)
        q = int(30 * ui.PPU)
        return atlas, name, w, (w.shape[1] / 2, w.shape[0] / 2), 100 * ui.PPU, (q, q, q, q)
    elif what == 'tag':
        w = ui.plate('#0d0b0c', .8, '#0d0b0c', size=40, cut=7, line=0, ink=0)
        q = int(12 * ui.PPU)
        return atlas, name, w, (w.shape[1] / 2, w.shape[0] / 2), 100 * ui.PPU, (q, q, q, q)
    elif what == 'bar':
        w = ui.bars()
        return atlas, name, w, (w.shape[1] / 2, w.shape[0] / 2), 100 * ui.PPU, (6, 0, 6, 0)
    elif what == 'icon':
        r = drawn(ui.ICONS[a[0]], (-50, -50, 50, 50), .5, 1.6, ppu=160)
    elif what == 'weapon':
        r = drawn(gear.ICONS[a[0]], (-60, -50, 84, 60), .75, 2.3, ppu=230)
    elif what == 'face':
        im, p = cast.face(a[0], 2.6, bare=len(a) > 1)
        r = (im, p, 260)
    elif what == 'nuke':
        # world pixels; the origin is the blast
        r = drawn(nuke.ALL[a[0]], (-330, -340, 330, 340), .5, 1.2)
    elif what == 'talk':
        r = drawn(talk.ICONS[a[0]], (-60, -60, 60, 60), .5, 1.44, ppu=4)
    elif what == 'cloud':
        # world pixels; the origin is the tip of the tail, at somebody's mouth
        r = drawn(lambda cv: talk.cloud(cv, *talk.CLOUDS[a[0]]), (-40, -10, 200, 135), 1 / WORLD, 3.25)
    elif what == 'logo':
        w = ui.logo()
        r = (w, (w.shape[1] / 2, w.shape[0] / 2), 360)
    im, piv = crop(r[0], r[1])
    return atlas, name, im, piv, r[2], border


def two(n):
    """The next power of two. Only pictures with such sides may have both smaller copies (mipmaps) and ASTC packing on a phone."""
    return 1 << (n - 1).bit_length()


def save(a, name):
    """A picture on its own, in the bottom left corner of the next power of two."""
    h, w = a.shape[:2]
    b = np.zeros((two(h), two(w), 4), np.uint8)
    b[-h:, :w] = a
    Image.fromarray(b, 'RGBA').save(os.path.join(OUT, name + '.png'))


def pack(items, W):
    """Shelf packing, tallest first. Returns the atlas and each sprite's (x, y from the bottom)."""
    items = sorted(items, key=lambda q: -q[2].shape[0])
    x = y = sh = 0
    pos = []
    for it in items:
        h, w = it[2].shape[:2]
        if x + w + 2 > W:
            x, y, sh = 0, y + sh, 0
        pos.append((x + 1, y + 1))
        x += w + 2
        sh = max(sh, h + 2)
    Hh = two(y + sh)
    A = np.zeros((Hh, W, 4), np.uint8)
    A[..., :3] = (13, 11, 12)
    out = []
    for it, (px, py) in zip(items, pos):
        h, w = it[2].shape[:2]
        A[py:py + h, px:px + w] = it[2]
        d = dict(n=it[1], x=px, y=Hh - py - h, w=w, h=h, px=round(float(it[3][0]), 2), py=round(float(it[3][1]), 2), ppu=round(float(it[4]), 3))
        if it[5]:
            d['b'] = list(it[5])
        out.append(d)
    return A, out


WIDTH = dict(cast=4096, world=4096, fx=2048, words=2048, ui=2048, title=2048, nuke=2048, talk=2048)


def skeletons():
    """cast.txt: the joints of every mole and the grips of every weapon, for MoleRig.cs."""
    f = lambda v: ' '.join(f'{x:g}' for x in (v if isinstance(v, (tuple, list)) else (v,)))
    L = []
    for who, s in cast.WHO.items():
        have = cast.parts(who)
        L += [f'{who} team {s.team}', f'{who} size {s.size:g}'] + [f'{who} {k} {f(v)}' for k, v in s.rig.items() if k not in ('hang', 'pack', 'patch', 'item') or k in have]
        if who == 'hvost':
            L.append(f'{who} tail 1')
    for t in (0, 1):
        L += [f'iron{t} team {t}', f'iron{t} size {iron.Iron.size:g}'] + [f'iron{t} {k} {f(v)}' for k, v in iron.Iron.rig.items()]
    for n, h in gear.HELD.items():
        L.append(f'gear {n} {f(h[1])} {f(h[2])} {f(h[3])}' + (f' load_{h[4][0]} {f(h[4][1:])}' if h[4] else ''))
    L.append('gear rat0 -10 3 12 3 0 20')
    os.makedirs(OUT, exist_ok=True)
    open(os.path.join(OUT, 'cast.txt'), 'w').write('\n'.join(L) + '\n')


def tile(n):
    Image.fromarray(tiles.ALL[n](), 'RGBA').save(os.path.join(OUT, f'sheet_{n}.png'), optimize=True)
    return n


def backdrop(n):
    k = 1.6
    G, L = '#a8a8a8', '#d8d8d8'
    if n == 'front_sky':
        a, w = bg.sky(2560, 420, k, 11)
        save(a, n)
        cnt, lab = cv2.connectedComponents((w > 90).astype(np.uint8))
        keep = np.random.default_rng(6).random(cnt) < .5
        keep[0] = False
        w = np.where(cv2.dilate(keep[lab].astype(np.uint8), np.ones((3, 3))) > 0, w, 0)
        save(np.dstack([np.full(w.shape + (3,), 255, np.uint8), w]), n + '_lit')
        return n
    if n == 'city0':
        f = bg.city(2560, 420, k, 3, 120, (60, 190), (60, 150), .35, (24, 30))
    elif n == 'city1':
        f = bg.city(2560, 420, k, 8, 110, (50, 150), (90, 190), .22, (26, 32))
    elif n == 'front':
        f = bg.front(2560, 420, k, 5, 70)
    elif n == 'front_moon':
        f = bg.moon(2560, 420, k, 5, 70)
    elif n == 'front_fair':
        f = bg.fair(2560, 420, k, 5, 70)
    else:
        f = bg.airship(4)
    a = f.out(G, L, 1.0 if n[:4] == 'city' or n == 'airship' else 0)
    save(a, n)
    if n == 'front_fair':       # every bulb burns
        w = cv2.resize(cv2.min(f.win, f.al), (a.shape[1], a.shape[0]), interpolation=cv2.INTER_AREA)
        save(np.dstack([np.full(w.shape + (3,), 255, np.uint8), w]), n + '_lit')
    if n[:4] == 'city':         # lit windows for the night: a third of the openings
        w = cv2.resize(cv2.min(f.win, f.al), (a.shape[1], a.shape[0]), interpolation=cv2.INTER_AREA)
        cnt, lab = cv2.connectedComponents((w > 90).astype(np.uint8))
        keep = np.random.default_rng(4).random(cnt) < .33
        keep[0] = False
        w = np.where(cv2.dilate(keep[lab].astype(np.uint8), np.ones((3, 3))) > 0, w, 0)
        save(np.dstack([np.full(w.shape + (3,), 255, np.uint8), w]), n + '_lit')
    return n


def water():
    """Surface strip 256 x 64 units: scalloped crest, bone foam line, strokes."""
    cv = Cv(256, 64, 6, 9)
    x = np.linspace(-8, 264, 200)
    top = 50 + 3.4 * np.sin(x / 256 * 6.2832 * 3) + 1.6 * np.sin(x / 256 * 6.2832 * 8 + 1)
    pts = list(zip(x, top))
    cv.flat(P(*pts, (270, -4), (-10, -4)), '#1d1718')
    cv.flat(LN(4.4, *[(a, b + .6) for a, b in pts]), INK)
    r = np.random.default_rng(2)
    for i in range(9):
        a = i * 28.4 + r.uniform(0, 8)
        L = r.uniform(9, 20)
        cv.flat(LN(1.8, *[(q, np.interp(q, x, top) - .4) for q in np.linspace(a, a + L, 6)]), BONE)
    for i in range(16):
        a, b, L = r.uniform(4, 226), r.uniform(6, 40), r.uniform(8, 24)
        cv.flat(LN(1.2, (a, b), (a + L, b)), '#5a4a42' if i % 3 else BONE)
    save(cv.out(4), 'water')


def lava():
    """The same strip for a sea of lava: plates of black crust drifting on fire. Tiles sideways."""
    cv = Cv(256, 64, 6, 9)
    x = np.linspace(-8, 264, 200)
    top = 50 + 2.6 * np.sin(x / 256 * 6.2832 * 2) + 1.7 * np.sin(x / 256 * 6.2832 * 5 + 1)
    pts = list(zip(x, top))
    cv.flat(P(*pts, (270, -4), (-10, -4)), '#c8361c')
    r = np.random.default_rng(5)
    def wrap(draw):
        for d in (-256, 0, 256):
            draw(d)
    for i in range(26):         # hotter veins
        a, b, L = r.uniform(0, 256), r.uniform(3, 45), r.uniform(12, 34)
        q = r.uniform(-3, 3, 4)
        wrap(lambda d: cv.flat(LN(r.uniform(1.8, 1.9), *[(a + d + L * t / 3, b + q[t]) for t in range(4)]), '#f0972e' if i % 3 else '#ffd16e'))
    for i in range(17):         # crust
        a, b, w, h = r.uniform(0, 256), r.uniform(1, 38), r.uniform(8, 21), r.uniform(2.6, 5.6)
        s = r.uniform(.72, 1.18, 9)
        p = [(w * s[t] * math.cos(t * .698), h * s[(t * 4) % 9] * math.sin(t * .698)) for t in range(9)]
        wrap(lambda d: (cv.flat(P(*[(a + d + u * 1.1, b + v * 1.18) for u, v in p]), '#6d140f'), cv.flat(P(*[(a + d + u, b + v) for u, v in p]), '#1d1112'),
                        cv.flat(LN(1.0, (a + d - w * .45, b + h * .34), (a + d + w * .3, b + h * .42)), '#5a2a22')))
    cv.flat(LN(4.6, *[(a, b + .6) for a, b in pts]), INK)
    for i in range(11):
        a = i * 23.3 + r.uniform(0, 7)
        L = r.uniform(8, 17)
        cv.flat(LN(2.0, *[(q, np.interp(q, x, top) - .6) for q in np.linspace(a, min(a + L, 262), 6)]), '#ffd16e' if i % 2 else '#f0972e')
    save(cv.out(4), 'water_lava')


def clouds():
    """A strip of the sea of clouds seen from close by, 512 x 128 units: banks of bubbles one before the other. Tiles sideways."""
    a = tiles.Tile(512, 128, 23, cell=34)
    t = Cv(1536, 128, a.S)                          # three copies side by side: the middle one has no seams
    t.n, t.f, t.dot = (np.tile(q, (1, 3)) for q in (a.n, a.f, a.dot))
    r = np.random.default_rng(31)
    for base, amp, lo, hi, col, bias in ((74, 9, 15, 25, '#d9cdbf', -.10), (47, 7, 18, 29, '#eadfce', -.02), (17, 5, 20, 32, '#f6ecdc', .05)):
        ph = r.uniform(0, 6.28, 2)
        y = lambda x: base + amp * math.sin(x / 512 * 6.2832 * 2 + ph[0]) + amp * .6 * math.sin(x / 512 * 6.2832 * 5 + ph[1])
        x, bank = 0., []
        while x < 500:
            q = r.uniform(lo, hi)
            bank.append((x, y(x), q * 1.14, q))
            if r.random() < .4:
                bank.append((x + r.uniform(-.6, .6) * q, y(x) + q * .8, q * .62, q * .58))
            x += q * r.uniform(1.05, 1.5)
        body = [EL(a + d, b, u, v) for a, b, u, v in bank for d in (0, 512, 1024, 1536)] + [P((-30, -30), (1566, -30), (1566, base - 4), (-30, base - 4))]
        t.part(body, col, 11, tex=.55, ow=2.2, bias=bias, bump=1.15)
        for a, b, u, v in bank:                 # the pen goes round some of the bubbles inside
            if r.random() < .6:
                t0, n = r.uniform(-.1, .5), r.uniform(.5, 1.0)
                for d in (0, 512, 1024):
                    t.flat(LN(1.7, *[(a + d + u * .8 * math.cos(t0 + n * i / 7), b - 1 + v * .8 * math.sin(t0 + n * i / 7)) for i in range(8)]), INK, .85)
    a = t.out(2)[:, 1024:2048]
    a[-6:] = (246, 236, 220, 255)                    # plain below: the game fills the rest of the picture with it
    save(a, 'water_sky')


def sky():
    """Paper specks over the sky, 512 x 512 units, tileable; and the disc's craters."""
    r = np.random.default_rng(12)
    cv = Cv(512, 512, 4, 9)
    for i in range(150):
        x, y, q = r.uniform(4, 508), r.uniform(4, 508), r.uniform(.5, 1.9) ** 1.4
        cv.flat(EL(x, y, q * r.uniform(1, 1.7), q, r.uniform(0, 180)), INK if i % 2 else BONE)
    Image.fromarray(cv.out(2), 'RGBA').save(os.path.join(OUT, 'specks.png'))


def main():
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])
    t0 = time.time()
    J = [q for q in jobs() if not only or q[0] in only]
    man = os.path.join(OUT, 'atlas.json')
    old = {a['name']: a for a in json.load(open(man))['atlases']} if only and os.path.exists(man) else {}
    with ProcessPoolExecutor(os.cpu_count()) as ex:
        done = list(ex.map(render, J, chunksize=2))
        if not only or 'cast' in only:
            skeletons()
        if not only or 'tiles' in only:
            list(ex.map(tile, tiles.ALL))
        if not only or 'bg' in only:
            list(ex.map(backdrop, ('city0', 'city1', 'front', 'front_moon', 'front_fair', 'front_sky', 'airship')))
            water(); lava(); clouds(); sky(); tiles.marks(os.path.join(OUT, 'marks.png'))
    for at in sorted({q[0] for q in done}):
        A, sp = pack([q for q in done if q[0] == at], WIDTH[at])
        Image.fromarray(A, 'RGBA').save(os.path.join(OUT, at + '.png'), optimize=True)
        old[at] = dict(name=at, sprites=sp)
        print(f'{at}: {A.shape[1]}x{A.shape[0]}, {len(sp)} sprites')
    json.dump(dict(atlases=[old[k] for k in sorted(old)]), open(man, 'w'), separators=(',', ':'))
    print(f'{time.time() - t0:.0f} s')


if __name__ == '__main__':
    main()
