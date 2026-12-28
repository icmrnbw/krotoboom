"""Composes and renders the music of the game: a grim, slightly crooked war comic.
Run: python3 Tools/audio/gen_music.py [menu|battle|carnival|night|stings ...] -> Assets/Resources/Audio/Music/*.ogg
Needs: fluidsynth, fluid-soundfont-gm (FluidR3 GM, Frank Wen, MIT licence), ffmpeg, numpy, scipy."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from synth import SR, write_ogg
from score import Song, room, band, shelf, squeeze, level, ride

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/Audio/Music')
os.makedirs(OUT, exist_ok=True)

BASSOON, CLARINET, PICCOLO, OBOE, TUBA, TROMBONE, TRUMPET, MUTED, HORN, BRASS = 70, 71, 72, 68, 58, 57, 56, 59, 60, 61
STRINGS, TREMOLO, PIZZ, CELLO, CONTRABASS, UPRIGHT, TIMPANI = 48, 44, 45, 42, 43, 32, 47
CHOIR, BELLS, GLOCK, VIBES, ACCORDION, CALLIOPE, TAIKO, WOOD, XYLO = 52, 14, 9, 11, 21, 82, 116, 115, 13
BD, SNARE, SNARE2, CRASH, TAMB, RIM, HAT, RIDE = 36, 38, 40, 49, 54, 37, 42, 51

def loop(song, x):
    """The second pass of two: its beginning already carries the echo of the end."""
    n = int(round(song.seconds * SR))
    return x[n:2 * n]

def finish(name, song, x, target, air=5, amount=.5):
    """Brighter (phone speakers live above 400 Hz), looped, evened out."""
    save(name, level(ride(loop(song, shelf(shelf(band(x, lo=42), 2600, air), 7000, air * .6)), amount=amount), target))

def save(name, x, q=4):
    path = os.path.join(OUT, name + '.ogg'); write_ogg(path, x, q)
    print(f'{name}: {len(x) / SR:.1f} s, {os.path.getsize(path) // 1024} KB')

# ------------------------------------------------------------------ the march of the moles

def menu():
    s = Song(92, 40, seed=3)
    A = ["d3/1 a3/.5 g#3/.5 a3/1 f3/1", "d3/1 a3/.5 g#3/.5 a3/2", "g3/1 bb3/.5 a3/.5 g3/1 d3/1", "e3/.5 f3/.5 e3/.5 c#3/.5 a2/2",
         "d3/1 a3/.5 g#3/.5 a3/1 d4/1", "bb3/1 d4/.5 c4/.5 bb3/1 f3/1", "g3/1 bb3/1 a3/.5 g3/.5 e3/.5 c#3/.5", "d3/1 r/.5 d3/.5 d3/1! r/1"]
    B = ["a3/1.5 c4/.5 f4/2", "e4/1.5 d4/.5 c4/1 g3/1", "f3/1 a3/1 d4/1.5 e4/.5", "c#4/3 a3/1", "d4/1.5 c4/.5 bb3/1 d4/1", "c4/1.5 bb3/.5 a3/1 f3/1", "g3/1 a3/1 bb3/1 d4/1", "c#4/2 e4/1 a3/1"]
    chA = ["dm", "dm", "gm", "a", "dm", "bb", "gma", "dm"]; chB = ["f", "c", "dm", "a", "bb", "fa", "gm", "a"]
    C = {'dm': ("d2", "a1", "[f3 a3 d4]"), 'gm': ("g1", "d2", "[g3 bb3 d4]"), 'a': ("a1", "e2", "[e3 g3 c#4]"), 'bb': ("bb1", "f2", "[f3 bb3 d4]"), 'f': ("f1", "c2", "[f3 a3 c4]"),
         'c': ("e2", "c2", "[e3 g3 c4]"), 'fa': ("a1", "f1", "[f3 a3 c4]"), 'gma': ("g1", "a1", "[g3 bb3 c#4]")}

    tuba = s.track('low', TUBA, .05); basses = s.track('low', CONTRABASS, .1); timp = s.track('low', TIMPANI, -.15)
    pizz = s.track('mid', PIZZ, -.3); trem = s.track('mid', TREMOLO, -.2); strings = s.track('mid', STRINGS, .25); choir = s.track('mid', CHOIR, 0)
    bassoon = s.track('lead', BASSOON, -.12); clar = s.track('lead', CLARINET, .25); horn = s.track('lead', HORN, -.25); bone = s.track('lead', TROMBONE, .2); tpt = s.track('lead', TRUMPET, .1); pic = s.track('lead', PICCOLO, .35)
    kit = s.track('drums', 48, drums=True); taiko = s.track('low', TAIKO, 0); bell = s.track('mid', BELLS, .1)

    def oompah(bar, chords, vel, brass=False):
        for i, c in enumerate(chords):
            r, f, tri = C[c]
            line = f"{r}/1 r/1 {f}/1 r/1"
            s.play(tuba, bar + i, line, vel, .55); s.play(basses, bar + i, line, vel - 8, .7)
            s.play(pizz, bar + i, f"r/1 {tri}/.5 r/.5 r/1 {tri}/.5 r/.5", vel - 4, .5)
            if brass: s.play(horn, bar + i, f"r/1 {tri}/.5 r/.5 r/1 {tri}/.25 {tri}/.25 r/.5", vel - 22, .5)

    march = "X..x x.x. X.xx x.x."; fill = "X..x x.xx xxxx xRxx"
    def snare(bar, n, vel):
        for i in range(n): s.drum(kit, bar + i, fill if i % 4 == 3 else march, SNARE, vel, soft=vel * .5)

    # 0-3: the drum comes closer out of the fog
    snare(0, 4, 58); s.drum(kit, 0, "X... .... X... ....", BD, 80, times=4)
    s.play(trem, 0, "[d2 d3 a3]/16", 46, 1); s.swell(trem, 0, 0, 16, 40, 100)
    s.play(tuba, 0, "d2/1 r/3 | d2/1 r/3 | d2/1 r/3 | d2/1 r/1 a1/1 r/1", 80, .6)
    s.play(bell, 0, "d4/4 r/12", 74); s.roll(timp, 3, 2, 2, 45, 30, 84)
    # 4-11: bassoon alone, on tiptoe
    oompah(4, chA, 74); snare(4, 8, 50); s.drum(kit, 4, "X... .... x... ....", BD, 72, times=8, soft=54)
    for i, l in enumerate(A): s.play(bassoon, 4 + i, l, 100, .72)
    # 12-19: clarinet joins an octave above, the piccolo sneers at the ends of the lines
    oompah(12, chA, 78); snare(12, 8, 58); s.drum(kit, 12, "X... .... X... ....", BD, 80, times=8)
    for i, l in enumerate(A): s.play(bassoon, 12 + i, l, 98, .7); s.play(clar, 12 + i, l, 84, .74, shift=12)
    s.play(pic, 15, "r/2 a5/.25 bb5/.25 a5/.25 g5/.25 f5/.25 e5/.25 d5/.25 c#5/.25", 74, .8); s.play(pic, 19, "r/2 d6/.25! c#6/.25 d6/.5! r/1", 78, .6)
    # 20-27: the wide part: horns, strings and a choir of the fallen
    for i, c in enumerate(chB):
        r, f, tri = C[c]
        s.play(tuba, 20 + i, f"{r}/2 {f}/2", 78, .9); s.play(basses, 20 + i, f"{r}/4", 74, .98); s.play(strings, 20 + i, f"{tri}/4", 66, 1); s.play(choir, 20 + i, f"{tri}/4", 74, 1)
        s.play(horn, 20 + i, B[i], 98, .95); s.play(clar, 20 + i, B[i], 62, .95, shift=12)
    s.drum(kit, 20, "X... ..x. X... ..xx", SNARE, 54, times=8, soft=38); s.drum(kit, 20, "X... .... .... ....", CRASH, 58, times=1); s.drum(kit, 24, "X... .... .... ....", CRASH, 62)
    for i in range(8): s.play(timp, 20 + i, f"{C[chB[i]][0]}/1 r/3", 78, .9, shift=0 if chB[i] not in ('f',) else 12)
    s.roll(timp, 27, 2, 2, 45, 40, 104); s.roll(kit, 27, 2, 2, SNARE, 24, 92, .0625)
    # 28-35: everybody
    oompah(28, chA, 92, True); snare(28, 8, 80); s.drum(kit, 28, "X... ..x. X... ....", BD, 104, times=8, soft=70); s.drum(taiko, 28, "X... ..x. X.x. ....", 45, 92, times=8, soft=62)
    s.drum(kit, 28, "X... .... .... ....", CRASH, 84); s.drum(kit, 32, "X... .... .... ....", CRASH, 80)
    for i, l in enumerate(A):
        s.play(bone, 28 + i, l, 104, .7); s.play(bassoon, 28 + i, l, 92, .7); s.play(tpt, 28 + i, l, 84, .68, shift=12); s.play(clar, 28 + i, l, 78, .7, shift=24 if i in (0, 1, 4) else 12)
    s.play(pic, 31, "r/2 a5/.25 bb5/.25 a5/.25 g5/.25 f5/.25 e5/.25 d5/.25 c#5/.25", 88, .8); s.play(pic, 35, "r/2 d6/.25! c#6/.25 d6/.5! r/1", 90, .6)
    # 36-39: they march off
    snare(36, 4, 62); s.drum(kit, 36, "X... .... X... ....", BD, 78, times=4)
    s.play(tuba, 36, "d2/1 r/1 a1/1 r/1 | d2/1 r/1 a1/1 r/1 | bb1/1 r/1 a1/1 r/1 | d2/1 r/3", 80, .6)
    s.play(bassoon, 36, "r/2 a3/.5 g#3/.5 a3/1 | r/2 f3/.5 e3/.5 d3/1 | r/2 c#3/.5 e3/.5 a2/1 | d3/1 r/3", 84, .7)
    s.play(trem, 36, "[d3 f3]/8 [d3 e3]/4 [d3 f3]/4", 48, 1); s.swell(trem, 36, 0, 16, 96, 36); s.play(bell, 38, "a3/4 d4/4", 58)

    low, mid, lead, dr = s.stem('low'), s.stem('mid'), s.stem('lead'), s.stem('drums')
    x = shelf(low, 700, 2.5) * 1.0 + band(mid, lo=140) * .85 + shelf(lead, 2500, 2) * .95 + room(dr, 1.4, .25) * .95
    x = room(squeeze(x * .8, 1.5), 2.4, .26)
    finish('menu', s, x, -16, 7)

# ------------------------------------------------------------------ cannonade

def battle():
    s = Song(108, 40, seed=11)
    prog = ["c", "c", "ab", "ab", "f", "f", "g", "g"]
    OST = {'c': "c2/.5! c2/.5 g2/.5 c2/.5 ab2/.5! g2/.5 eb2/.5 d2/.5", 'ab': "ab1/.5! ab1/.5 eb2/.5 ab1/.5 c2/.5! eb2/.5 c2/.5 bb1/.5", 'f': "f1/.5! f1/.5 c2/.5 f1/.5 ab1/.5! c2/.5 ab1/.5 g1/.5", 'g': "g1/.5! g1/.5 d2/.5 g1/.5 f2/.5! d2/.5 b1/.5 g1/.5"}
    TRI = {'c': "[c4 eb4 g4]", 'ab': "[c4 eb4 ab4]", 'f': "[c4 f4 ab4]", 'g': "[b3 d4 g4]", 'bb': "[bb3 d4 f4]"}
    RIFF = ["c3/1.5! c3/.5 eb3/1 d3/1", "c3/1 g2/2.5 r/.5", "ab2/1.5! ab2/.5 c3/1 bb2/1", "ab2/1 eb2/2.5 r/.5", "f3/1.5! f3/.5 ab3/1 g3/1", "f3/1 c3/2.5 r/.5", "g3/1! f3/1 eb3/1 d3/1", "b2/2 g2/1.5 r/.5"]
    TUNE = ["c4/1 eb4/1 ab4/2", "g4/1 f4/1 d4/2", "eb4/1 g4/1 c5/2", "bb4/.5 ab4/.5 g4/3", "ab4/1 c5/1 eb5/2", "d5/1 c5/1 bb4/1 ab4/1", "g4/2 b4/2", "d5/1 b4/1 g4/2"]
    tprog = ["ab", "bb", "c", "c", "ab", "bb", "g", "g"]; ROOT = {'ab': "ab1", 'bb': "bb1", 'c': "c2", 'g': "g1", 'f': "f1"}

    spic = s.track('low', CELLO, -.2); spic2 = s.track('low', CONTRABASS, .15); tuba = s.track('low', TUBA, 0); timp = s.track('low', TIMPANI, -.1); taiko = s.track('low', TAIKO, .1)
    viol = s.track('mid', STRINGS, -.3); trem = s.track('mid', TREMOLO, .3); choir = s.track('mid', CHOIR, 0); pizz = s.track('mid', PIZZ, .3)
    bone = s.track('lead', TROMBONE, .2); horn = s.track('lead', HORN, -.25); tpt = s.track('lead', TRUMPET, .12); bras = s.track('lead', BRASS, 0); xyl = s.track('lead', XYLO, .35)
    kit = s.track('drums', 48, drums=True); std = s.track('drums2', 16, drums=True); wood = s.track('drums', WOOD, -.3)

    def ost(bar, n, vel, chords=prog):
        for i in range(n):
            l = OST[chords[i % 8]]
            s.play(spic, bar + i, l, vel, .42, shift=12); s.play(spic2, bar + i, l, vel - 6, .5)
    def drums(bar, n, v):
        for i in range(n):
            s.drum(taiko, bar + i, "X..x ..x. X..x ..x." if i % 4 < 3 else "X..x ..x. X.xx xxxx", 45, v, soft=v * .62)
            s.drum(kit, bar + i, "X... ..x. .xX. ....", BD, v, soft=v * .6)
    # 0-3 distant guns
    ost(0, 4, 66, ["c"] * 8); s.drum(kit, 0, "X... .... .... ....", BD, 104, times=4); s.drum(kit, 0, ".... ..xx X... x.x.", SNARE, 44, times=4, soft=30); s.play(trem, 0, "[c4 eb4]/8 [b3 d4]/8", 52, 1); s.swell(trem, 0, 0, 16, 40, 104)
    # 4-11 low brass
    ost(4, 8, 78); drums(4, 8, 88); s.drum(kit, 4, "x.x. X.x. x.x. X.xx", SNARE, 66, times=8, soft=34)
    for i in range(8): s.play(bone, 4 + i, RIFF[i], 98, .8); s.play(tuba, 4 + i, RIFF[i], 84, .8, shift=-12 if i not in (3, 7, 1) else 0); s.play(pizz, 4 + i, f"r/.5 {TRI[prog[i]]}/.5 r/1 r/.5 {TRI[prog[i]]}/.5 r/1", 64, .5)
    # 12-19 trumpets answer half a bar later
    ost(12, 8, 86); drums(12, 8, 96); s.drum(kit, 12, "x.x. X.xx x.x. R.x.", SNARE, 76, times=8, soft=40); s.drum(std, 12, "X... .... .... ....", CRASH, 70); s.drum(std, 16, "X... .... .... ....", CRASH, 66)
    for i in range(8):
        s.play(bone, 12 + i, RIFF[i], 102, .8); s.play(horn, 12 + i, RIFF[i], 94, .8, shift=12); s.play(tuba, 12 + i, f"{ROOT[prog[i]]}/1! r/1 {ROOT[prog[i]]}/1 r/1", 92, .6)
        s.play(viol, 12 + i, f"{TRI[prog[i]]}/.5! r/.5 {TRI[prog[i]]}/.25 {TRI[prog[i]]}/.25 r/.5 {TRI[prog[i]]}/.5! r/1.5", 80, .6, shift=12)
        if i % 2: s.play(tpt, 12 + i, {1: "r/1 g4/.5! g4/.25 g4/.25 c5/1 eb5/1", 3: "r/1 eb4/.5! eb4/.25 eb4/.25 ab4/1 c5/1", 5: "r/1 c5/.5! c5/.25 c5/.25 f5/1 ab5/1", 7: "r/1 g4/.5! b4/.5 d5/1 g5/1!"}[i], 86, .7)
    # 20-27 half time: smoke clears, choir and a lonely trumpet
    for i in range(8):
        c = tprog[i]
        s.play(choir, 20 + i, f"{TRI[c]}/4", 88, 1); s.play(trem, 20 + i, f"{TRI[c]}/4", 60, 1); s.play(tuba, 20 + i, f"{ROOT[c]}/2 {ROOT[c]}/2", 82, .9); s.play(spic2, 20 + i, f"{ROOT[c]}/4", 88, .98)
        s.play(tpt, 20 + i, TUNE[i], 90, .95); s.play(horn, 20 + i, TUNE[i], 78, .95, shift=-12)
        s.play(timp, 20 + i, f"{ROOT[c]}/.5! r/2.5 {ROOT[c]}/.5 {ROOT[c]}/.5", 88, .9, shift=12)
    s.drum(kit, 20, "X... .... .... ..x.", BD, 100, times=8); s.drum(kit, 20, ".... .... X... ..xx", SNARE, 70, times=8, soft=36); s.drum(std, 20, "X... .... .... ....", CRASH, 76); s.drum(std, 24, "X... .... .... ....", CRASH, 72)
    s.roll(kit, 27, 0, 4, SNARE, 20, 100, .0625); s.roll(timp, 27, 2, 2, 43, 50, 112)
    # 28-35 all guns
    ost(28, 8, 98); drums(28, 8, 112); s.drum(kit, 28, "x.x. X.xx x.xx R.xx", SNARE, 90, times=8, soft=48); s.drum(std, 28, "X... .... .... ....", CRASH, 90, times=1)
    for b in (30, 32, 34): s.drum(std, b, "X... .... .... ....", CRASH, 78)
    for i in range(8):
        s.play(bone, 28 + i, RIFF[i], 110, .8); s.play(bras, 28 + i, RIFF[i], 92, .75, shift=12); s.play(tuba, 28 + i, f"{ROOT[prog[i]]}/1! r/.5 {ROOT[prog[i]]}/.5 {ROOT[prog[i]]}/1! r/1", 100, .6)
        s.play(viol, 28 + i, f"{TRI[prog[i]]}/.25! {TRI[prog[i]]}/.25 {TRI[prog[i]]}/.5 {TRI[prog[i]]}/.25! {TRI[prog[i]]}/.25 {TRI[prog[i]]}/.5 {TRI[prog[i]]}/.25! {TRI[prog[i]]}/.25 {TRI[prog[i]]}/.5 {TRI[prog[i]]}/.5! {TRI[prog[i]]}/.5", 78, .6, shift=12)
        s.play(xyl, 28 + i, OST[prog[i]], 74, .5, shift=36)
        if i % 2: s.play(tpt, 28 + i, {1: "r/1 g4/.5! g4/.25 g4/.25 c5/1 eb5/1", 3: "r/1 eb4/.5! eb4/.25 eb4/.25 ab4/1 c5/1", 5: "r/1 c5/.5! c5/.25 c5/.25 f5/1 ab5/1", 7: "r/1 g4/.5! b4/.5 d5/1 g5/1!"}[i], 98, .7)
    # 36-39 only the clock of a fuse and feet
    ost(36, 4, 64, ["c"] * 8); s.drum(wood, 36, "X.x. X.x. X.x. X.x.", 76, 62, times=4, soft=40); s.drum(kit, 36, "X... .... X... ....", BD, 84, times=4); s.play(pizz, 36, "r/2 eb4/.5 d4/.5 c4/1 | r/2 d4/.5 c4/.5 b3/1 | r/2 eb4/.5 d4/.5 c4/1 | r/2 g3/.5 b3/.5 d4/1", 82, .5)
    s.drum(kit, 38, ".... ..xx X... x.x.", SNARE, 48, times=2, soft=30)

    low, mid, lead, dr, d2 = s.stem('low'), s.stem('mid'), s.stem('lead'), s.stem('drums'), s.stem('drums2')
    x = shelf(low, 700, 3) * 1.0 + band(mid, lo=160) * .8 + shelf(lead, 2200, 2) * .9 + room(dr, 1.3, .25) * 1.0 + d2 * .45
    x = room(squeeze(x * .85, 1.8), 2.0, .22)
    finish('battle', s, x, -15.5, 5.5)

# ------------------------------------------------------------------ the carnival has gone mad

def carnival():
    s = Song(136, 44, seed=21)
    A = ["e5/.5! b4/.5 g4/.5 b4/.5 e5/.5 g5/.5 f#5/.5 e5/.5", "d#5/.5! f#5/.5 b4/1 d#5/.5 f#5/.5 a5/1", "a5/.5! g5/.5 f#5/.5 e5/.5 d#5/.5 e5/.5 f#5/.5 d#5/.5", "e5/.5! g5/.5 b5/1 b4/1 r/1",
         "c5/.5! e5/.5 a5/.5 c6/.5 b5/.5 a5/.5 g5/.5 a5/.5", "b5/.5! g5/.5 e5/1 e5/.5 f#5/.5 g5/.5 e5/.5", "f#5/.5! e5/.5 d#5/.5 c5/.5 b4/.5 c5/.5 d#5/.5 f#5/.5", "e5/1! b4/.5 b4/.5 e4/1! r/1"]
    B = ["d3/1.5 g3/.5 b3/1 g3/1", "a3/1.5 f#3/.5 d3/2", "c4/1.5 a3/.5 f#3/1 a3/1", "g3/1 b3/1 d4/2", "e4/1.5 d4/.5 c4/1 e4/1", "d4/1.5 b3/.5 g3/2", "f#3/1 a3/1 b3/1 d#4/1", "e4/2 r/2"]
    chA = ["em", "b7", "b7", "em", "am", "em", "b7", "em"]; chB = ["g", "d7", "d7", "g", "c", "g", "b7", "em"]
    C = {'em': ("e2", "b1", "[g3 b3 e4]"), 'b7': ("b1", "f#2", "[a3 b3 d#4]"), 'am': ("a1", "e2", "[a3 c4 e4]"), 'g': ("g1", "d2", "[g3 b3 d4]"), 'd7': ("d2", "a1", "[f#3 c4 d4]"), 'c': ("c2", "g1", "[g3 c4 e4]")}
    tuba = s.track('low', TUBA, 0); ub = s.track('low', UPRIGHT, .1); timp = s.track('low', TIMPANI, -.1)
    acc = s.track('mid', ACCORDION, -.3); acc2 = s.track('mid', ACCORDION, .3); pizz = s.track('mid', PIZZ, .2)
    clar = s.track('lead', CLARINET, .2); call = s.track('lead', CALLIOPE, -.15); bone = s.track('lead', TROMBONE, .15); tpt = s.track('lead', TRUMPET, -.2); glock = s.track('lead', GLOCK, .4); pic = s.track('lead', PICCOLO, .3); bas = s.track('lead', BASSOON, -.1)
    kit = s.track('drums', 48, drums=True); wood = s.track('drums', WOOD, .3)

    def pah(bar, chords, vel):
        for i, c in enumerate(chords):
            r, f, tri = C[c]
            s.play(tuba, bar + i, f"{r}/.5! r/.5 r/1 {f}/.5 r/.5 r/1", vel + 4, .8); s.play(ub, bar + i, f"{r}/1 r/1 {f}/1 r/1", vel, .6)
            s.play(acc, bar + i, f"r/1 {tri}/.5! r/.5 r/1 {tri}/.5! r/.5", vel - 14, .5); s.play(pizz, bar + i, f"r/1 {tri}/.5 r/.5 r/1 {tri}/.5 r/.5", vel - 10, .5)
    def polka(bar, n, v):
        for i in range(n):
            s.drum(kit, bar + i, "X... .... X... ....", BD, v, soft=v * .6); s.drum(kit, bar + i, "..x. X.x. ..x. X.xx" if i % 4 < 3 else "..x. X.xx xxxx R.R.", SNARE, v - 14, soft=(v - 14) * .5)
    # 0-3 the hurdy-gurdy starts up, out of breath
    s.play(acc, 0, "[e3 b3]/3 r/1 | [e3 b3 e4]/3 r/1 | [d#3 b3]/3 r/1 | [d#3 a3 b3]/2 r/2", 74, 1); s.play(call, 1, "r/2 b4/.5 c5/.5 b4/.5 a#4/.5 | r/2 b4/.5 c5/.5 b4/.5 a#4/.5 | b4/.25 c5/.25 b4/.25 c5/.25 b4/.25 c5/.25 d#5/.25 f#5/.25 r/2", 66, .8); s.drum(wood, 0, "X... x... X... x...", 72, 58, times=4, soft=40); s.roll(kit, 3, 2, 2, SNARE, 24, 88, .0625)
    # 4-11 / 12-19
    pah(4, chA, 80); polka(4, 8, 84)
    for i, l in enumerate(A): s.play(clar, 4 + i, l, 92, .62); s.play(acc2, 4 + i, l, 64, .62)
    pah(12, chA, 86); polka(12, 8, 92); s.drum(kit, 12, "X... .... .... ....", CRASH, 62)
    for i, l in enumerate(A): s.play(call, 12 + i, l, 66, .6); s.play(clar, 12 + i, l, 88, .62); s.play(glock, 12 + i, l, 62, .5, shift=12); s.play(acc2, 12 + i, l, 66, .62, shift=-12)
    s.play(bone, 15, "r/2 b2/.5 c3/.5 b2/1", 94, .8); s.play(bone, 19, "r/2 e3/.5! e2/.5 r/1", 98, .7)
    # 20-27 the trombone has a drink
    pah(20, chB, 82); polka(20, 8, 80)
    for i, l in enumerate(B): s.play(bone, 20 + i, l, 104, .93); s.play(bas, 20 + i, l, 80, .9)
    for b, l in ((21, "r/2 f#5/.5 a5/.5 d6/1"), (23, "r/2 d5/.5 g5/.5 b5/1"), (25, "r/2 b5/.25 a5/.25 g5/.25 f#5/.25 e5/.25 d5/.25 b4/.5"), (27, "r/1 e5/.33 g5/.33 b5/.34 e6/1! r/1")): s.play(pic, b, l, 76, .7)
    # 28-31 everybody falls down the stairs
    bras = s.track('lead', BRASS, 0); xy = s.track('lead', XYLO, -.35)
    s.play(bras, 28, "[e3 b3 e4]/.5! r/1.5 [d#3 a3 b3]/.5! r/1.5 | [d3 g#3 b3]/.5! r/1.5 [c3 g3 a3]/.5! r/1.5 | b2/.5 c3/.5 b2/.5 a#2/.5 b2/.5 c3/.5 d#3/.5 f#3/.5 | b3/.5! r/.5 b2/.5! r/.5 b1/1! r/1", 92, .8)
    s.play(xy, 28, "r/.5 e6/.25 d#6/.25 d6/.25 c#6/.25 c6/.25 b5/.25 r/.5 d#6/.25 d6/.25 c#6/.25 c6/.25 b5/.25 a#5/.25 | r/.5 d6/.25 c#6/.25 c6/.25 b5/.25 a#5/.25 a5/.25 r/.5 c6/.25 b5/.25 a#5/.25 a5/.25 g#5/.25 g5/.25", 84, .6)
    s.drum(kit, 28, "X... ..xx X... ..xx", BD, 104, times=3, soft=60); s.drum(kit, 28, "X... x.x. X... x.x.", SNARE, 84, times=3, soft=44); s.drum(kit, 31, "R... R... X... ....", SNARE, 100); s.drum(kit, 31, "X... X... X... ....", CRASH, 78); s.play(timp, 31, "b2/.5! r/.5 b2/.5! r/.5 b1/1! r/1", 104)
    # 32-39 the whole fair at once
    pah(32, chA, 94); polka(32, 8, 104); s.drum(kit, 32, "X... .... .... ....", CRASH, 84); s.drum(kit, 36, "X... .... .... ....", CRASH, 80); s.drum(kit, 32, "x.x. x.x. x.x. x.x.", TAMB, 60, times=8, soft=46)
    for i, l in enumerate(A): s.play(clar, 32 + i, l, 98, .62); s.play(call, 32 + i, l, 72, .6); s.play(tpt, 32 + i, l, 82, .55, shift=-12); s.play(glock, 32 + i, l, 66, .5, shift=12); s.play(acc2, 32 + i, l, 72, .62); s.play(pic, 32 + i, l, 58, .55, shift=12)
    for b in (33, 35, 37): s.play(bone, b, "r/2 b2/.5 c3/.5 b2/1", 100, .8)
    # 40-43 out of breath again
    s.play(tuba, 40, "e2/.5! r/1.5 b1/.5 r/1.5 | e2/.5! r/1.5 b1/.5 r/1.5 | e2/.5! r/1.5 d#2/.5 r/1.5 | b1/.5! r/3.5", 84, .8); s.play(acc, 40, "r/1 [g3 b3 e4]/.5 r/2.5 | r/1 [g3 b3 e4]/.5 r/2.5 | r/1 [g3 b3 e4]/.5 r/2.5 | [a3 b3 d#4]/2 r/2", 66, .6)
    s.play(clar, 40, "r/2 e5/.5 d#5/.5 e5/.5 b4/.5 | r/2 g5/.5 f#5/.5 e5/.5 b4/.5 | r/2 e5/.5 d#5/.5 e5/.5 b4/.5 | r/4", 78, .6); s.drum(wood, 40, "X... x... X... x...", 72, 60, times=4, soft=40); s.drum(kit, 40, "X... .... .... ....", BD, 76, times=4)

    low, mid, lead, dr = s.stem('low'), s.stem('mid'), s.stem('lead'), s.stem('drums')
    x = shelf(low, 700, 3) * 1.0 + band(mid, lo=170) * .8 + shelf(lead, 2400, 1.5) * .85 + room(dr, 1.0, .2) * .85
    x = room(squeeze(x * .8, 1.7), 1.5, .2)
    finish('carnival', s, x, -15.5, 5.5)

# ------------------------------------------------------------------ a night with a bad cigar

def night():
    s = Song(84, 32, seed=31, swing=.3)
    W = ["a1/1 c2/1 e2/1 g2/1", "a2/1 g2/1 e2/1 c2/1", "d2/1 f2/1 a2/1 c3/1", "b2/1 a2/1 g2/1 e2/1", "f2/1 a2/1 c3/1 eb3/1", "e2/1 g#2/1 b2/1 d3/1", "a2/1 e2/1 c2/1 a1/1", "b1/1 d2/1 e2/1 g#2/1"]
    V = ["[c4 e4 g4 b4]", "[c4 e4 g4 b4]", "[f4 a4 c5 e5]", "[c4 e4 g4 b4]", "[a3 c4 eb4 g4]", "[g#3 d4 g4 b4]", "[c4 e4 g4 b4]", "[g#3 d4 g4 c5]"]
    T1 = ["r/1 e5/1.5 d5/.5 c5/1", "b4/.5 c5/.5 a4/3", "r/1 f5/1.5 e5/.5 d5/1", "c5/1 b4/.5 a4/2.5", "r/1 c5/1 eb5/1 c5/1", "b4/1.5 g#4/.5 e4/2", "a4/1 c5/1 e5/1 g5/1", "g#5/1.5 e5/.5 b4/2"]
    T2 = ["a5/1.5 g5/.5 e5/2", "r/.5 e5/.5 g5/.5 e5/.5 d5/.5 c5/.5 a4/1", "a4/.5 c5/.5 d5/.5 f5/.5 a5/2", "g5/1 e5/.5 d5/.5 e5/2", "eb5/.5 c5/.5 a4/1 eb5/.5 c5/.5 f5/1", "e5/2 d5/1 b4/1", "c5/1.5 b4/.5 a4/1 e4/1", "g#4/2 r/2"]
    bass = s.track('low', UPRIGHT, .05); cb = s.track('low', CONTRABASS, -.1)
    vib = s.track('mid', VIBES, -.35); st = s.track('mid', STRINGS, .25); oohs = s.track('mid', 53, 0)
    tpt = s.track('lead', MUTED, .1); clar = s.track('lead', CLARINET, -.2); bas = s.track('lead', BASSOON, .2)
    kit = s.track('drums', 40, drums=True); bell = s.track('mid', BELLS, .3)
    for r in range(4): 
        for i in range(8): s.play(bass, r * 8 + i, W[i], 96 if r else 90, .86, loose=.016)
    for b in range(32):
        s.drum(kit, b, "X... x.x. X... x.x.", RIDE, 54 if b >= 8 else 40, soft=36); s.drum(kit, b, ".... X... .... X.x.", SNARE, 50, soft=26); s.drum(kit, b, ".... x... .... x...", 44, 50, soft=44)
        if b % 2 == 0: s.drum(kit, b, "X... .... ..x. ....", BD, 46, soft=36)
    for r in range(4):
        for i in range(8):
            v = V[i]
            if r != 1: s.play(vib, r * 8 + i, f"r/1.5 {v}/.5 r/1 {v}/1" if i % 2 == 0 else f"r/.5 {v}/1.5 r/2", 62, 1)
            if r >= 1: s.play(st, r * 8 + i, f"{v}/4", 40 if r != 2 else 50, 1, shift=-12 if i not in (4, 5, 7) else 0)
    for i in range(8):
        s.play(tpt, 8 + i, T1[i], 92, .94, loose=.02); s.play(tpt, 24 + i, T2[i], 96, .94, loose=.02)
        s.play(bas, 16 + i, T1[i], 86, .9, shift=-24, loose=.02); s.play(clar, 16 + i, T2[i], 72, .92, loose=.02)
        s.play(oohs, 16 + i, f"{V[i]}/4", 52, 1)
    s.play(bell, 0, "a3/8 r/24", 62); s.play(bell, 16, "a3/8", 58); s.play(cb, 24, "a1/8 d2/4 a1/4 f1/4 e1/4 a1/4 e1/4", 66, 1)
    low, mid, lead, dr = s.stem('low', gain=.9), s.stem('mid'), s.stem('lead'), s.stem('drums', gain=.9)
    x = shelf(low, 600, 3.5) * 1.15 + band(mid, lo=150) * .85 + shelf(lead, 2200, 1) * .95 + dr * 1.0
    x = room(squeeze(x * .8, 1.4), 2.6, .27)
    finish('night', s, x, -16.5, 1.5, .35)

# ------------------------------------------------------------------ short ones

def stings():
    def ring(s, parts, sec, target, name):
        x = sum(parts); x = room(squeeze(x * .85, 1.6), 2.0, .24)[:int(sec * SR)]
        f = int(.5 * SR); x[-f:] *= np.linspace(1, 0, f)[:, None]
        save(name, level(shelf(band(x, lo=42), 2600, 5), target), 5)
    s = Song(120, 4, seed=5)
    tpt, bone, horn, tuba, timp, kit, bell = s.track('a', TRUMPET, .15), s.track('a', TROMBONE, -.2), s.track('a', HORN, .3), s.track('a', TUBA), s.track('b', TIMPANI), s.track('b', 48, drums=True), s.track('a', BELLS, -.1)
    s.play(tpt, 0, "a4/.33 a4/.33 a4/.34 d5/1! a4/.5 d5/.5 f#5/1! | e5/.5 f#5/.25 g5/.25 a5/3!", 104, .85); s.play(horn, 0, "f#4/.33 f#4/.33 f#4/.34 a4/1! f#4/.5 a4/.5 d5/1! | c#5/.5 d5/.5 e5/3!", 94, .85)
    s.play(bone, 0, "d3/1! [d3 a3]/1! f#3/1 [d3 a3]/1 | [a2 e3 a3]/1! [d3 f#3 a3]/3!", 100, .9); s.play(tuba, 0, "d2/1! d2/1 b1/1 g1/1 | a1/1! d2/3!", 100, .9)
    s.drum(kit, 0, "R.x. X.x. X.xx X.xx X... X... .... ....", SNARE, 92, soft=50); s.roll(kit, 1, 1, 2, SNARE, 50, 104, .0625); s.drum(kit, 1, ".... X... .... X...", CRASH, 90); s.drum(kit, 0, "X... X... X... X... X... X... .... X...", BD, 104); s.roll(timp, 1, 1, 2, 38, 60, 110); s.play(timp, 1, "r/3 d2/1!", 112); s.play(bell, 1, "r/1 d5/3", 80)
    s.play(tpt, 1, "r/3 a5/.25! r/.75", 1, .5)
    ring(s, [s.stem('a', 1), s.stem('b', 1) * 1.1], 5.6, -14, 'victory')
    s = Song(76, 3, seed=6)
    bone, tuba, bas, st, timp, kit = s.track('a', TROMBONE, .1), s.track('a', TUBA), s.track('a', BASSOON, -.2), s.track('a', TREMOLO, .2), s.track('b', TIMPANI), s.track('b', 48, drums=True)
    s.play(bone, 0, "d4/.75! c#4/.25 c4/.75! b3/.25 bb3/.75! a3/.25 g#3/1 | a3/.5 f3/.5 d3/3", 104, .95); s.play(bas, 0, "f3/1 e3/1 d3/1 d3/1 | c#3/1 d3/3", 90, .95); s.play(tuba, 0, "d2/1 a1/1 g1/1 bb1/1 | a1/1 d1/3!", 100, .9); s.play(st, 0, "[d3 f3 a3]/4 [c#3 e3 a3]/1 [d3 f3 a3]/3", 56, 1)
    s.drum(kit, 0, "R... x.x. R... x.x. R... X... .... ....", SNARE, 74, soft=40); s.drum(kit, 0, "X... .... X... .... X... X... .... ....", BD, 100); s.play(timp, 1, "a2/1 d2/1! r/2", 108)
    ring(s, [s.stem('a', 1), s.stem('b', 1) * 1.1], 6.2, -15, 'defeat')

    def dry(s, parts, sec, target, name, wet=.16):
        x = sum(parts); x = room(squeeze(x * .9, 1.8), 1.2, wet)[:int(sec * SR)]; f = int(.25 * SR); x[-f:] *= np.linspace(1, 0, f)[:, None]
        save(name, level(shelf(band(x, lo=42), 2600, 5), target), 5)
    s = Song(120, 2, seed=7)                      # your turn: a drag on the drum, a thump and a growl
    kit, timp, tuba, bone, bas = s.track('b', 48, drums=True), s.track('b', TIMPANI), s.track('a', TUBA), s.track('a', TROMBONE, .2), s.track('a', BASSOON, -.2)
    s.roll(kit, 0, 0, .5, SNARE, 40, 96, .0625); s.drum(kit, 0, "..X. X.X.", SNARE, 100); s.drum(kit, 0, "..X. ..X.", BD, 110); s.play(timp, 0, "r/.5 d3/.5! r/.5 d2/1!", 108)
    s.play(tuba, 0, "r/.5 d2/.4! r/.6 d2/1.2!", 104, .9); s.play(bone, 0, "r/.5 a2/.4! r/.6 [d3 a3]/1.2!", 92, .9); s.play(bas, 0, "r/.5 d3/.4! r/.6 d3/1.2!", 92, .9)
    dry(s, [s.stem('a', 1), s.stem('b', 1) * 1.1], 1.9, -15, 'turn')
    s = Song(120, 2, seed=8)                      # a star is nailed up: bell, hammer, brass
    bell, glock, tpt, bone, kit = s.track('a', BELLS), s.track('a', GLOCK, .2), s.track('a', TRUMPET, -.15), s.track('a', TROMBONE, .15), s.track('b', 48, drums=True)
    s.play(bell, 0, "d5/3!", 100); s.play(glock, 0, "[d6 a6]/.5! [d7 f#6]/2!", 108); s.play(tpt, 0, "[a4 d5]/.5! [a4 d5]/.25 [a4 d5 f#5]/.8!", 92, .8); s.play(bone, 0, "[d3 a3]/.5! r/.25 [d3 a3]/.8!", 94, .8); s.drum(kit, 0, "X..X", BD, 116); s.drum(kit, 0, "X..R", SNARE, 98); s.drum(kit, 0, "...X", CRASH, 72)
    dry(s, [s.stem('a', 1), s.stem('b', 1)], 1.8, -15, 'star', .2)
    s = Song(120, 1, seed=9)                      # no
    tuba, bas, bone = s.track('a', TUBA), s.track('a', BASSOON), s.track('a', MUTED)
    s.play(tuba, 0, "eb2/.22! r/.08 a1/.45!", 112, .95); s.play(bas, 0, "eb3/.22! r/.08 a2/.45!", 100, .95); s.play(bone, 0, "eb4/.22! r/.08 a3/.45!", 80, .95)
    dry(s, [s.stem('a', 1)], .75, -17, 'deny', .08)

ALL = {'menu': menu, 'battle': battle, 'carnival': carnival, 'night': night, 'stings': stings}
if __name__ == '__main__':
    for n in sys.argv[1:] or ALL: ALL[n]()
