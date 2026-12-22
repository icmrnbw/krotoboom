"""Contact sheets for checking the drawings by eye: python3 sheet.py moles|rigs|gear out.png"""
import sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
import fx, gear, mole, props
from eng import *

def one(a):
    what, t, k, p, w, bg = a
    cv = Cv(100, 100, 7)
    with cv.push(move(46, 8) @ scale(.75)):
        if what == 'body':
            mole.body(cv, t, k, p)
            if w:
                sx, sy = mole.shoulder(k)
                q = mole.POSES[p]
                with cv.push(scale(mole.SIZE[k]) @ move(-50, 0) @ move(0, q.get('bob', 0)) @ rot(q.get('lean', 0), 50, 16) @ move(sx, sy) @ rot(8)):
                    mole.rig(cv, t, w)
        elif what == 'grave':
            mole.grave(cv, t)
        elif what == 'prop':
            with cv.push(move(4, 88 if p == 'lamp' else 50 if p[:6] == 'poster' else 6)):
                props.ALL[p](cv)
        elif what == 'flag':
            with cv.push(move(-16, 70)):
                props.flag(cv, t, p)
        elif what == 'fx':
            with cv.push(move(4, 50 if w < 1.2 or p in ('ember', 'drop', 'rock', 'splinter', 'shard', 'spark') else 14) @ scale(w)):
                getattr(fx, p)(cv, *k)
        else:
            with cv.push(move(4, 50) @ scale(1.6)):
                getattr(gear, p)(cv)
    o = cv.out(3).astype(np.float32) / 255
    b = np.broadcast_to(H(bg), o.shape[:2] + (3,))
    return ((b * (1 - o[..., 3:]) + o[..., :3] * o[..., 3:]) * 255).astype(np.uint8)

def grid(jobs, cols, out):
    with ProcessPoolExecutor(4) as ex:
        im = list(ex.map(one, jobs))
    while len(im) % cols:
        im.append(np.full_like(im[0], 128))
    Image.fromarray(np.vstack([np.hstack(im[i:i + cols]) for i in range(0, len(im), cols)])).save(out)

if __name__ == '__main__':
    m, out = sys.argv[1], sys.argv[2]
    pw = dict(heavy='mg', lean='launcher', small='rifle')
    if m == 'moles':
        jobs = [('body', t, k, p, 'flail' if p in ('scared', 'jump') else pw[k], '#c9563a' if t else '#e6dcc4') for t in (0, 1) for k in mole.KINDS for p in (mole.POSE_ORDER if t == 0 or k == 'lean' else ('idle', 'hurt', 'happy'))]
        grid(jobs, 9, out)
    elif m == 'rigs':
        grid([('body', t, 'lean', 'aim', w, '#c9563a') for t in (0, 1) for w in mole.RIGS] + [('grave', t, 0, 0, 0, '#c9563a') for t in (0, 1)], 7, out)
    elif m == 'props':
        grid([('prop', 0, 0, p, 0, '#c9563a') for p in props.ALL] + [('flag', t, 0, f, 0, '#c9563a') for t in (0, 1) for f in (0, 1, 2)], 8, out)
    elif m == 'fx':
        grid([('fx', 0, a, p, k, '#c9563a') for p, a, k in [('boom', (i,), .55) for i in range(4)] + [('rays', (), .32), ('lines', (), .6)] + [('puff', (i, i % 2 == 0), 1.1) for i in range(1, 5)] + [('flame', (i,), 1.3) for i in range(4)] + [('rock', (i,), 3) for i in range(3)] + [('splinter', (i,), 2.4) for i in range(2)] + [('shard', (1,), 3), ('spark', (), 2.6), ('ember', (), 4), ('drop', (), 3), ('crown', (0,), .6), ('crown', (1,), .6)]], 8, out)
    else:
        grid([('gear', 0, 0, p, 0, '#c9563a') for p in ('rocket', 'shell', 'grenade', 'cluster', 'bomblet', 'molotov', 'dynamite', 'megabomb', 'drill', 'launcher', 'machinegun', 'rifle', 'blaster', 'radio', 'shovel')], 5, out)
