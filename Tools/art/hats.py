"""Hats of the gang's shop. Drawn as they sit on Копуша's head (the joint of the hat is at (-3, 80));
Core/Gang.cs says how much each of the others has to shift them.
"""
from eng import *
from cast import GOLD, RED, BONEC


def pot(cv):
    """A saucepan, bottom up."""
    cv.part(P((-23, 79), (-21, 101), (15, 103), (19, 82)), '#7d8488', 8, tex=1.1, bias=.05)
    cv.part(LN(4, (-25, 79), (21, 82.6)), '#99a1a5', 2, ow=1.2)
    cv.part(SM((19, 92), (29, 94), (40, 98), (41, 102), (29, 98.4), (18, 97)), '#5a4636', 2, ow=1.3)
    cv.flat(LN(1.6, (-15, 97), (-16, 86)), '#dfe4e4', .9)
    cv.flat(EL(2, 92, 4, 3), INK, .8)
    cv.flat(LN(1.1, (2, 92), (9, 97)), INK)
    cv.flat(LN(1.1, (2, 92), (-4, 86)), INK)


def paper(cv):
    """A cocked hat folded out of yesterday's news."""
    cv.part(P((-30, 79), (-3, 108), (27, 84), (22, 81), (-6, 79)), '#e4d8b8', 6, tex=.7, bias=.1)
    cv.part(P((-31, 77), (-29, 87), (0, 90), (28, 91), (29, 82), (0, 80)), '#d3c5a0', 3, tex=.7, ow=1.4)
    cv.flat(LN(1, (-3, 107), (-1, 90)), INK, .8)
    for i in range(4):
        cv.flat(LN(.8, (-11 + i * 1.5, 93 + i * 3), (-4, 94 + i * 3)), INK, .65)
        cv.flat(LN(.8, (1, 94 + i * 2.6), (14 - i * 3, 94 + i * 2.4)), INK, .65)
    cv.flat(LN(2.4, (-23, 83), (-12, 85)), INK, .85)
    cv.flat(LN(2.4, (-9, 85.4), (3, 85.8)), INK, .85)
    for y in (83.6, 87):
        cv.flat(LN(.8, (8, y), (24, y + .8)), INK, .6)


def bucket(cv):
    """A dented bucket with its handle hanging under the chin."""
    cv.part(P((-25, 78), (-18, 106), (12, 108), (21, 82)), '#8a9a5b', 8, tex=1.3, bias=.03)
    cv.part(LN(4, (-26, 78.4), (22, 82.4)), '#a9b678', 2, ow=1.2)
    cv.flat(LN(1.6, (-21, 94), (16, 96.4)), INK, .7)
    cv.flat(SM((-8, 84), (-2, 91), (6, 90), (4, 84)), '#8e4a2a', .75)
    cv.flat(LN(1.6, (-17, 102), (-20, 86)), '#dbe3b4', .9)
    cv.part(EL(-21, 82, 2.6, 2.6), '#99a1a5', 1, ow=1)


def lamp(cv):
    """A miner's helmet."""
    cv.part(SM((-23, 79), (-22, 92), (-10, 103), (6, 102), (17, 93), (19, 84), (0, 82)), '#d9a22a', 8, tex=1.1, bias=.08)
    cv.part(SM((-26, 77), (-25, 81), (0, 85), (20, 87.6), (29, 83), (20, 82), (0, 80)), '#b27f1c', 2.4, ow=1.3)
    cv.part(EL(15.5, 93, 6.6, 7, -10), '#8b9296', 2.4, ow=1.4)
    cv.part(EL(17.5, 93.4, 4.3, 5, -10), '#fff0a6', 1.4, ow=.8, tex=.2, bias=.3)
    cv.flat(LN(1.4, (-14, 97), (-6, 100)), '#fff0b8', .9)


def cone(cv):
    """A traffic cone."""
    cv.part(P((-26, 78), (-25, 83.6), (22, 88), (24, 82)), '#c9521f', 3, ow=1.4)
    cv.part(P((-16, 84), (-4, 118), (3, 118.4), (14, 87)), '#ea6a25', 6, tex=.8, bias=.08)
    cv.part(P((-12, 95), (-9, 104), (6, 105.4), (9.6, 97)), BONEC, 3, ow=1, tex=.6)


def nest(cv):
    """A nest with three eggs, one of them looks back."""
    for x, y, c in ((-10, 95, '#cfe0d8'), (1, 98, '#ecdcb6'), (11, 95, '#cfe0d8')):
        cv.part(EL(x, y, 6, 8, -6), c, 3, ow=1.4, tex=.5, bias=.12)
    cv.flat(EL(1, 100, 2.6, 2.8), INK)
    cv.flat(EL(1.4, 100.6, 1.1, 1.2), GOLD)
    cv.part(SM((-26, 86), (-22, 93), (-8, 91), (6, 92), (19, 94), (25, 89), (18, 82), (0, 79), (-19, 78)), '#8d6a3c', 6, tex=1.3, bias=.02)
    for i in range(13):
        x = -24 + i * 3.6
        cv.flat(LN(1.2, (x, 81 + i % 3), (x + 8, 90 - i % 4)), '#c79f5e' if i % 2 else INK, .85)
    for a, b in (((-24, 86), (-33, 91)), ((-22, 82), (-31, 80)), ((22, 88), (32, 93)), ((20, 85), (30, 84))):
        cv.part(LN(1.8, a, b), '#8d6a3c', .8, ow=.9)


def cactus(cv):
    """A cactus in its pot."""
    cv.part(SM((-6, 95), (-8, 110), (-4, 121), (3, 121), (6, 110), (4, 95)), '#5f8f46', 5, tex=.8, bias=.06)
    cv.part(SM((-6, 101), (-14, 102), (-18, 108), (-16, 114), (-12, 113), (-12, 108), (-6, 107)), '#5f8f46', 3, tex=.8, ow=1.4, bias=.04)
    cv.part(SM((5, 106), (12, 106), (14, 112), (12, 117), (9, 116), (9, 112), (5, 111)), '#5f8f46', 3, tex=.8, ow=1.4)
    for x, y in ((-3, 101), (1, 106), (-3, 111), (1, 116), (-14, 107), (11, 111)):
        cv.flat(LN(.8, (x - 1.4, y), (x + 1.4, y + 1)), BONEC)
        cv.flat(LN(.8, (x, y - 1.2), (x, y + 1.8)), BONEC)
    cv.part(SM((-3, 120), (-6, 125), (0, 124), (4, 126), (3, 120)), RED[0], 2, ow=1.1, bias=.1)
    cv.part(P((-17, 79), (-21, 92), (17, 95), (13, 82)), '#b5623a', 6, tex=1, bias=.05)
    cv.part(P((-23, 91), (-23, 97), (19, 100), (19, 94)), '#c97a4c', 3, ow=1.4, tex=.8)


def tophat(cv):
    """A top hat a shell has gone through."""
    cv.part(P((-20, 82), (-23, 113), (-12, 117), (-7, 112), (0, 118), (9, 115), (17, 117), (14, 85)), '#3a343c', 8, tex=.8, bias=.1)
    cv.part(P((-20.6, 83), (-21.4, 91), (14.6, 94), (14.2, 86)), RED[0], 3, ow=1.1, bias=.12)
    cv.part(SM((-33, 80), (-31, 84.6), (0, 86.6), (27, 89), (31, 85), (20, 82.4), (0, 81), (-22, 78)), '#3a343c', 2.6, ow=1.4, bias=.12)
    cv.flat(SM((-3, 99), (0, 106), (7, 106), (9, 100), (3, 96)), '#c9563a')
    cv.flat(LN(1.4, (-17, 111), (-16, 95)), '#a79fa2', .9)


def viking(cv):
    """A horned helmet, one horn has seen a fight."""
    cv.part(SM((-20, 92), (-34, 94), (-42, 106), (-40, 118), (-35, 107), (-27, 102), (-17, 102)), '#ecdcb6', 5, tex=.8, bias=.06)
    cv.part(P((14, 100), (25, 102), (31, 109), (34, 105), (36, 110), (38, 104), (30, 94), (16, 92)), '#ecdcb6', 5, tex=.8, bias=.06)
    cv.part(SM((-23, 79), (-22, 93), (-9, 104), (6, 103), (17, 95), (19, 84), (0, 82)), '#8b9296', 8, tex=1.2, bias=.05)
    cv.part(P((-7, 81), (-8, 104), (2, 104.6), (3, 82)), '#b5822e', 3, ow=1.2, bias=.06)
    cv.part(LN(6, (-24, 80), (-6, 82.4), (9, 85), (20, 85.4)), '#b5822e', 2, ow=1.2, bias=.06)
    for x, y in ((-20, 80.6), (-12, 81.8), (8, 85), (16, 85.4), (-2.6, 90), (-2.8, 98)):
        cv.flat(EL(x, y, 1.2, 1.2), INK)


def tricorn(cv):
    """The hat of a pirate captain."""
    cv.part(SM((-18, 82), (-17, 99), (-3, 106), (11, 101), (15, 88), (0, 84)), '#3b2c2a', 6, tex=.8, bias=.08)
    cv.part(SM((-38, 90), (-28, 80), (-6, 79), (16, 82), (32, 91), (36, 100), (22, 96), (4, 98), (-16, 97), (-34, 100)), '#4a3632', 6, tex=.9, bias=.06)
    cv.flat(LN(1.8, (-35, 98.4), (-16, 95), (4, 96), (22, 94), (34, 98)), GOLD)
    cv.part(SM((-6, 87), (-6, 93), (0, 95.6), (6, 93), (5.6, 87), (3, 85), (-3, 85)), BONEC, 2, ow=1.1, bias=.12)
    cv.flat(EL(-2.4, 90, 1.5, 1.7), INK)
    cv.flat(EL(2.8, 90, 1.5, 1.7), INK)
    for x in (-1.4, .6, 2.4):
        cv.flat(LN(.7, (x, 87.6), (x, 85.4)), INK)
    cv.flat(LN(1.6, (-13, 91), (-8, 85)), BONEC)
    cv.flat(LN(1.6, (13, 91), (8, 85)), BONEC)
    cv.part(SM((-30, 97), (-43, 104), (-49, 114), (-38, 112), (-27, 101)), RED[0], 4, ow=1.3, bias=.1)


def jester(cv):
    """The cap and bells of the carnival."""
    cv.part(SM((-14, 82), (-26, 98), (-40, 98), (-44, 88), (-36, 91), (-27, 82), (-22, 78)), RED[0], 5, bias=.08)
    cv.part(SM((-14, 84), (-10, 106), (-2, 117), (10, 114), (4, 108), (5, 96), (10, 86)), GOLD, 6, bias=.1)
    cv.part(SM((2, 85), (12, 100), (26, 104), (36, 95), (27, 96), (20, 90), (19, 84)), '#6b3b7a', 5, bias=.08)
    for x, y in ((-44, 87), (11, 113), (37, 94)):
        cv.part(EL(x, y, 4, 4), '#f7e6a4', 1.6, ow=1.2)
    cv.part(LN(5, (-23, 79), (-6, 82.6), (9, 85.4), (20, 84)), BONEC, 1.8, ow=1.1)


def crown(cv):
    """A crown of cartridges."""
    for i in range(7):
        x, y, t = -20 + i * 6, 82 + i * .7, (i % 2) * 4
        cv.part(P((x - 2.7, y), (x - 2.7, y + 17 - t), (x + 2.7, y + 17 - t), (x + 2.7, y)), '#d99a2e', 2.2, ow=1.1, bias=.1)
        cv.part(SM((x - 2.6, y + 17 - t), (x, y + 25 - t), (x + 2.6, y + 17 - t)), '#b5623a', 1.4, ow=1)
    cv.part(LN(6, (-24, 80), (-6, 82.6), (9, 85.6), (20, 85.4)), '#6b4331', 2, ow=1.2)
    cv.part(EL(0, 83.8, 3.6, 3.6), RED[0], 1.4, ow=1)


def fish(cv):
    """What the sea gives back: not for sale."""
    cv.part(P((-22, 88), (-37, 99), (-33, 87), (-39, 77)), '#5c7c86', 4, ow=1.4)
    cv.part(SM((-26, 87), (-12, 99), (8, 100), (24, 92), (32, 85), (20, 80), (0, 79), (-16, 81)), '#7fa3a9', 7, tex=1, bias=.06)
    cv.flat(EL(19, 90, 4, 4), INK)
    cv.flat(EL(19, 90, 3, 3), '#fff3c4')
    cv.flat(LN(1, (17, 88), (21, 92)), INK)
    cv.flat(LN(1, (17, 92), (21, 88)), INK)
    cv.flat(LN(1.3, (11, 96), (8, 89), (11, 82)), INK)
    for i in range(3):
        cv.flat(LN(1, (-12 + i * 6, 92), (-14 + i * 6, 88), (-12 + i * 6, 84)), INK, .7)


JOINT = (-3, 80)
BOX = (-60, 60, 60, 134)
# the moles of the player's gang: their faces are also drawn without a hat
WEARERS = ('nyuh', 'kopusha', 'bur')
ALL = dict(pot=pot, paper=paper, bucket=bucket, lamp=lamp, cone=cone, nest=nest, cactus=cactus, tophat=tophat, viking=viking, tricorn=tricorn, jester=jester, crown=crown, fish=fish)
