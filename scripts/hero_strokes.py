"""Shaolin 36: the lines of 智诛's body and face, laid down one by one (Chan, 2026-12-24: cleaner, fewer, longer tapered lines, and
the face as in his drawings). hero_sheets.py draws them on his ink sheets.

Every line is a brush stroke: points a smooth curve runs through, and its width at its fullest, in millimetres; it swells and
tapers to a point at both ends. They follow Chan's drawings laid over the model (the muscles: concept/20261207_concept_zhizhu_base_
front.png and _back.png; the face: D:\\Shaolin 36 pose reference\\插画reference\\front.jpg, left.jpg and the 45 degree ones).
His scars, nipples and tattoo are not here: they are still taken from the drawings themselves (KEPT says where).
"""
import numpy as np

BOLD = 1.35      # every body line this much wider than written below (Chan's scars are drawn bold: finer lines were lost beside them)
# The body, front and back: x from the picture's left (950 is his middle), y down from 1.80 m. Drawn on both sides of him.
FRONT = [
    ([(706, 355), (744, 377), (767, 405), (786, 435), (809, 465), (838, 478), (872, 478), (906, 471), (930, 461)], 3.4),    # under the chest
    ([(618, 397), (660, 399), (700, 402), (738, 406), (768, 415)], 2.4),                                                     # under the arm, into the armpit
    ([(812, 293), (858, 303), (905, 311), (931, 320), (946, 336)], 2.4),                                                     # collar bone
    ([(916, 270), (932, 296), (943, 320), (951, 338)], 2.0),                                                                 # the neck's cord
    ([(779, 478), (798, 498), (828, 512)], 2.0),                                                                             # ribs
    ([(787, 514), (806, 532), (834, 546)], 2.0),
    ([(796, 549), (814, 566), (840, 580)], 1.8),
    ([(919, 512), (888, 526), (869, 548), (872, 572), (892, 584)], 2.2),                                                     # the belly's upper plate
    ([(874, 598), (873, 622), (879, 645), (889, 664)], 2.0),                                                                 # and its lower edge
    ([(918, 630), (904, 633), (890, 631)], 1.4),
    ([(462, 357), (424, 363), (380, 358), (332, 350)], 1.7),                                                                 # forearm
    ([(465, 355), (478, 341), (500, 334)], 2.2),                                                                             # the elbow's bend
    ([(764, 1174), (749, 1190), (743, 1212), (746, 1240)], 2.2),                                                             # knee
    ([(789, 1182), (801, 1206), (795, 1236), (777, 1255)], 2.4),
    ([(739, 1246), (738, 1272), (742, 1298)], 1.7),                                                                          # shin
    ([(716, 1306), (709, 1342), (713, 1396), (718, 1434)], 1.8),
    ([(812, 1256), (793, 1290), (782, 1334), (772, 1386), (763, 1438)], 2.4),
]
FRONT_MIDDLE = [([(950, 366), (948, 402), (949, 442)], 2.0), ([(951, 516), (948, 562), (947, 628)], 2.6), ([(948, 634), (948, 658)], 3.2)]
BACK = [
    ([(686, 348), (722, 370), (745, 393), (760, 420), (778, 447), (801, 467), (828, 476)], 3.4),                             # shoulder into the shoulder blade
    ([(630, 395), (690, 399), (734, 404), (757, 416)], 2.4),
    ([(800, 289), (830, 304), (858, 320)], 2.0),                                                                             # trapezius
    ([(761, 481), (798, 510), (836, 544), (864, 584)], 2.4),                                                                 # lat, in one sweep to the waist
    ([(789, 527), (803, 548), (820, 566)], 1.7),
    ([(889, 543), (868, 588), (879, 630), (893, 664)], 2.2),                                                                 # beside the spine
    ([(541, 348), (575, 361), (608, 379)], 1.8),                                                                             # triceps
    ([(468, 372), (484, 380), (500, 377)], 2.0),                                                                             # elbow
    ([(330, 352), (385, 361), (442, 359)], 1.6),
    ([(757, 1180), (748, 1204), (738, 1230)], 2.0),                                                                          # behind the knee
    ([(802, 1188), (805, 1214), (803, 1240)], 2.2),
    ([(704, 1304), (705, 1346), (714, 1392), (718, 1432)], 2.0),                                                             # calf
    ([(794, 1350), (775, 1390), (767, 1420), (764, 1450)], 2.2),
]
BACK_MIDDLE = [([(949, 262), (950, 290), (950, 316)], 1.8), ([(950, 540), (949, 600), (948, 662)], 2.8)]
# His left side, seen straight on: x from the picture's left (300 is his middle, his front to the left), y as above.
SIDE = [
    ([(347, 410), (314, 450), (276, 479), (238, 482)], 3.0),                                                                 # the chest
    ([(374, 452), (353, 500), (356, 536), (367, 574), (363, 608)], 2.6),                                                     # the lat's front edge
    ([(333, 500), (310, 515), (286, 527)], 2.0),                                                                             # ribs
    ([(334, 532), (307, 547), (277, 566)], 2.2),
    ([(326, 562), (301, 582), (270, 608)], 2.0),
    ([(322, 590), (320, 614), (311, 636)], 1.6),
]
# What is still taken from the drawings: along each line, this far to either side (his scars, his nipples).
KEPT = {
    "front": [([(797, 298), (882, 376)], 13), ([(833, 366), (892, 322)], 9), ([(800, 336), (822, 306)], 9),
              ([(1076, 362), (1018, 420), (960, 468), (905, 500), (860, 545), (828, 590), (818, 614)], 11), ([(1010, 440), (1034, 404)], 22),
              ([(1080, 566), (1024, 628)], 7), ([(1040, 584), (1072, 628)], 7), ([(677, 330)] * 2, 27),
              ([(328, 330), (382, 392)], 15), ([(506, 342), (544, 362)], 24), ([(552, 352), (596, 404)], 13), ([(1354, 363)] * 2, 40),
              ([(1611, 355)] * 2, 46), ([(835, 453)] * 2, 22), ([(1066, 458)] * 2, 22)],
    "back": [([(320, 328), (366, 388)], 15), ([(1529, 355)] * 2, 38)],
}

# The face, in millimetres on him: x to the picture's right from his middle plane, y up from the floor. Chan's eyes and brows
# (hero_sheets.py EYE) stay as they are.
FACE_MIDDLE = -1.1
FACE = [
    ([(-7.6, 1661.0), (-5.6, 1650.0), (-4.9, 1638.0), (-5.6, 1628.0)], 1.3),                                                 # down the nose
    ([(-14.4, 1618.2), (-10.6, 1617.6), (-7.0, 1615.4), (-4.4, 1612.6)], 1.3),                                               # nostrils
    ([(12.2, 1618.2), (8.4, 1617.6), (4.8, 1615.4), (2.2, 1612.6)], 1.3),
    ([(-22.0, 1592.4), (-13.0, 1594.0), (-5.5, 1595.0), (-1.1, 1594.3), (3.3, 1595.0), (10.8, 1594.0), (19.8, 1592.4)], 1.35),    # mouth
    ([(-7.0, 1586.2), (-1.1, 1585.5), (4.8, 1586.2)], 1.2),                                                                  # under the lower lip
]
MOUTH_ENDS = [((-22.0, 1592.4), 0.85), ((19.8, 1592.4), 0.85)]
# The dark under the chin, a flat shape: its upper edge is the jaw.
CHIN = [(-39, 1567), (-27, 1555.4), (-16.7, 1549.2), (-1.4, 1546.4), (14.5, 1549.2), (24.8, 1555.4), (36.8, 1567), (27, 1553), (13, 1541),
        (-1.4, 1533), (-16, 1541), (-29, 1553)]
# The head from his left: x toward his back from his middle, y up from the floor.
HEAD_SIDE = [
    ([(19.0, 1613.0), (16.8, 1596.0), (12.6, 1586.0), (0.0, 1577.2), (-20.0, 1568.4), (-40.0, 1559.0), (-58.0, 1550.5)], 1.8),    # jaw, from the ear
    ([(20.6, 1650.0), (21.5, 1660.0), (25.4, 1668.6), (33.6, 1675.2), (42.6, 1677.6), (49.4, 1674.4), (54.3, 1667.6), (56.8, 1656.4), (55.8, 1643.6),
      (51.2, 1634.4), (41.6, 1624.4), (35.0, 1616.4), (26.0, 1615.0), (20.4, 1619.4)], 1.5),                                 # the ear's rim
    ([(25.0, 1656.0), (29.6, 1664.4), (38.4, 1669.4), (45.4, 1666.0), (49.0, 1656.0), (48.0, 1645.0), (42.6, 1636.0)], 1.1),    # inside it
    ([(33.0, 1661.0), (38.6, 1654.0), (40.2, 1645.0), (36.6, 1636.4), (29.6, 1632.6)], 1.2),
    ([(21.2, 1649.0), (25.8, 1644.6), (27.4, 1639.0), (24.0, 1633.6)], 1.2),
    ([(23.0, 1598.0), (18.0, 1576.0), (13.0, 1554.0), (8.0, 1537.0)], 1.2),                                                  # the neck's cord
]
JAW_SHADE = [(-56, 1551.5), (-40, 1559.0), (-20, 1568.4), (-3, 1576.0), (-14, 1563.0), (-27, 1551.0), (-44, 1541.0)]
# The other way to show the shaved head (--shaved lines): no grey cap, only the drawing's fine marks at the temples.
TEMPLE = [([(-36, 1719), (-40, 1709), (-42, 1701)], 1.1), ([(-42, 1701), (-35, 1695), (-28, 1690)], 1.1), ([(-24, 1680), (-18.5, 1665), (-14.5, 1649)], 1.2)]


def curve(points, step=0.6):
    """A smooth line through the points (Catmull-Rom), as points about step apart."""
    q = np.array([points[0]] + list(points) + [points[-1]], float)
    out = []
    for a, b, c, d in zip(q, q[1:], q[2:], q[3:]):
        n = max(2, int(np.hypot(*(c - b)) / step))
        t = (np.arange(n) / n)[:, None]
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.concatenate(out + [q[-1:]])


def brush(mask, points, width, px, x0, y0, up=False, even=False):
    """One stroke laid on a mask (px pixels a millimetre, its corner at x0, y0): full a third of the way along, a point at its
    ends (even: the same width all the way, for a zone)."""
    p = curve(points, 0.35 / px * 4)
    s = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    t = s / max(s[-1], 1e-6)
    r = np.full(len(p), width / 2) if even else width / 2 * (0.16 + 0.84 * np.sin(np.pi * t ** 0.8) ** 0.7)
    c = (p[:, 0] - x0) * px
    w = ((y0 - p[:, 1]) if up else (p[:, 1] - y0)) * px
    for x, y, q in zip(c, w, r * px):
        a0, a1, b0, b1 = int(max(y - q - 1, 0)), int(y + q + 2), int(max(x - q - 1, 0)), int(x + q + 2)
        part = mask[a0:a1, b0:b1]
        if part.size:
            yy, xx = np.ogrid[a0:a0 + part.shape[0], b0:b0 + part.shape[1]]
            part |= (xx + 0.5 - x) ** 2 + (yy + 0.5 - y) ** 2 <= q * q


def body(side, shape, mm):
    """The strokes of the front or the back sheet, and the zones still taken from the drawing."""
    ink, kept = np.zeros(shape, bool), np.zeros(shape, bool)
    both, middle = (FRONT, FRONT_MIDDLE) if side == "front" else (BACK, BACK_MIDDLE)
    for points, width in both:
        brush(ink, points, width * BOLD, mm, 0, 0)
        brush(ink, [(1900 - x, y) for x, y in points], width * BOLD, mm, 0, 0)
    for points, width in middle:
        brush(ink, points, width * BOLD, mm, 0, 0)
    for points, reach in KEPT[side]:
        brush(kept, points, 2 * reach, mm, 0, 0, even=True)
    return ink, kept


def flank(shape, mm, mirrored):
    """One side sheet's strokes (his left; his right the other way round)."""
    ink = np.zeros(shape, bool)
    for points, width in SIDE:
        brush(ink, [(600 - x, y) for x, y in points] if mirrored else points, width * BOLD, mm, 0, 0)
    return ink


def head(view, shape, mm, x0, y1, shaved="cap"):
    """The strokes and flat black shapes of one of the head's tiles (its left edge x0 and top y1, in mm)."""
    from hero_sheets import within
    ink = np.zeros(shape, bool)
    turn = (lambda q: [(-x, y) for x, y in q]) if view == "right" else (lambda q: q)
    if view == "back":
        return ink
    lines, shape_of = (FACE, CHIN) if view == "front" else (HEAD_SIDE + (TEMPLE if shaved == "lines" else []), JAW_SHADE)
    for points, width in lines:
        brush(ink, turn(points), width, mm, x0, y1, up=True)
    if view == "front":
        for at, r in MOUTH_ENDS:
            brush(ink, [at, at], 2 * r, mm, x0, y1, up=True, even=True)
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    return ink | within(np.array(turn(shape_of), float), x0 + (xx + 0.5) / mm, y1 - (yy + 0.5) / mm)


def other_nose(shape, mm, x0, y1):
    """The nose's line on its other side, on the front tile: the game shows it only when he is seen from his left."""
    ink = np.zeros(shape, bool)
    brush(ink, [(2 * FACE_MIDDLE - x, y) for x, y in FACE[0][0]], FACE[0][1], mm, x0, y1, up=True)
    return ink
