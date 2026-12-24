"""Shaolin 36: the enemies' lines as brush strokes (Chan, 2026-12-24: cleaner lines and faces, as the hero's). enemy_sheets.py
draws with these.

redrawn() takes the lines traced from Chan's drawings (or carved in the sculpt), follows each along its middle, joins its dashes, and
lays it down again as one smooth stroke that tapers at its ends; what is too short to be a stroke goes. The faces, and the monk's
muscles, are laid by hand over Chan's drawings (art-source/enemy_<which>/..._noline_front.png, _back.png; in their own pixels), each
stroke points a curve runs through and its width at its fullest. The eyes (enemy_sheets_marks.py EYES) stay as they are.
"""
import numpy as np

import hero_sheets as hs
from hero_strokes import HEAD_SIDE, curve

ZOOM = 6                                         # the hand-laid strokes are laid on a grid this many times the drawing's

# ---------------------------------------------------------------- the faces

FACE = {
    "easy": [
        # his frown; under his eyes
        ([(652, 145), (657, 151), (660, 158), (659, 164)], 1.2), ([(687, 144), (682, 152), (679, 159)], 1.2),
        ([(662, 150), (666, 157), (664, 165)], 1.1), ([(673, 150), (670, 158), (673, 166)], 1.1),
        ([(641, 136), (650, 139), (660, 143), (672, 143.6), (682, 140), (694, 136)], 1.1),
        ([(653, 172), (646, 180), (635, 186)], 1.2), ([(685, 172), (692, 180), (703, 188)], 1.2),
        # nose, the folds beside it
        ([(658, 189), (653.5, 191), (652, 197), (654, 202), (659, 201.5), (664, 206), (671, 208.6), (677, 205), (682, 201), (687, 199), (688.6, 194),
          (686, 189), (682, 188.4)], 1.9),
        ([(650, 194), (645, 205), (639, 220)], 1.4), ([(690, 192), (696, 205), (702, 222)], 1.4),
        # mouth, lower lip, chin
        ([(645, 227), (655, 221.4), (666, 219.4), (677, 217.4), (686, 214.6), (695, 221)], 2.3), ([(658, 228.6), (670, 230), (683, 227.6)], 1.7),
        ([(647, 240), (656, 241.4), (662, 236), (670, 234), (679, 236), (685, 240.6), (693, 240.6)], 1.2),
        # cheeks
        ([(609, 188), (620, 198), (627, 206), (629, 217)], 1.6), ([(729, 188), (718, 199), (711, 207), (711, 218)], 1.6)],
    "thin": [
        # forehead, frown
        ([(631, 263), (640, 267), (649, 267.6), (658, 264.6), (666, 261.6)], 1.2), ([(613, 268), (630, 272), (647, 277), (664, 273), (680, 268.6)], 1.3),
        ([(624, 274.6), (629, 279), (633, 287), (638, 294)], 1.2), ([(664, 279.6), (660, 287), (655.6, 293)], 1.2), ([(646.4, 279), (647, 294)], 1.2),
        ([(641, 287), (643, 294), (640, 301)], 1.4), ([(653, 288), (652, 295), (656, 302)], 1.4),
        # the bags under his eyes
        ([(596, 310), (603, 317), (613, 319.6), (624, 316), (634, 310.6)], 1.3), ([(662, 310.6), (670, 317), (684, 319.6), (692, 317), (698, 310)], 1.3),
        ([(633, 312), (626, 323), (616, 329)], 1.3), ([(664, 312), (671, 320), (680, 325)], 1.3),
        # nose, the folds beside it
        ([(642, 311), (644, 322), (642.6, 333), (641, 342)], 1.2),
        ([(638.6, 334.4), (633, 337), (631.4, 342), (637, 347), (643, 352), (648, 354.4), (653, 351), (659, 346), (665, 342), (664, 336), (659, 334.6)], 2.0),
        ([(630, 341), (624, 350), (618, 365)], 1.4), ([(666, 338), (671, 346), (679, 358)], 1.4), ([(680, 360), (683, 368), (677, 376)], 1.2),
        # mouth, lower lip, chin
        ([(620, 374.6), (630, 369), (645, 366.4), (660, 364), (669, 362), (675, 365), (678, 370.6)], 2.4), ([(636, 376.4), (648, 375.6), (661, 374.4)], 1.8),
        ([(628, 387.6), (636, 383.6), (645, 379.6)], 1.1), ([(657, 380), (669, 385.6)], 1.1),
        # hollow cheeks, temples
        ([(589, 329), (600, 341), (607, 353), (611, 368)], 2.4), ([(705, 333), (694, 345), (690, 353), (687, 364)], 2.4),
        ([(599, 266), (596, 275), (590.6, 285)], 1.2), ([(696.6, 265), (700, 276), (705.6, 285)], 1.2)],
    "skillful": [
        # forehead; nose, mouth, lip; the top of his beard; then each side: temple, lid, the bag under his eye, the fold, moustache, beard, cheek
        ([(597.3, 171.7), (609.2, 170.2), (620.2, 172.0), (631.5, 173.8), (643.9, 172.0), (654.9, 170.2), (665.9, 170.9)], 1.2),
        ([(612.8, 163.6), (622.0, 165.8), (631.5, 166.5), (641.2, 165.8), (650.3, 163.2)], 1.2),
        ([(623.8, 158.5), (631.5, 159.4), (639.4, 158.5)], 1.1),
        ([(618.0, 233.1), (615.8, 238.0), (617.4, 242.6), (623.8, 243.7), (628.4, 246.3), (631.9, 249.2), (635.2, 246.3), (639.4, 243.7), (645.8, 242.6), (648.1, 238.6), (645.4, 232.6)], 2.0),
        ([(610.6, 266.8), (615.6, 264.6), (623.8, 263.5), (631.5, 265.5), (639.4, 263.5), (647.6, 264.6), (653.4, 266.8)], 2.3),
        ([(618.7, 273.3), (631.5, 274.6), (645.8, 273.2)], 1.8),
        ([(610.1, 295.7), (613.8, 291.1), (617.4, 293.8), (621.1, 296.6), (626.0, 290.2), (631.5, 282.9), (637.0, 290.2), (642.1, 296.6), (646.7, 293.8), (650.3, 291.1), (654.0, 295.7)], 1.6),
        ([(631.5, 306.6), (631.7, 334.1)], 1.1),
        ([(589.1, 195.1), (599.1, 191.8), (610.1, 193.2), (618.3, 198.7), (620.2, 203.3)], 1.1),
        ([(673.9, 195.1), (663.9, 191.8), (652.9, 193.2), (644.7, 198.7), (642.8, 203.3)], 1.1),
        ([(588.2, 211.9), (594.9, 214.8), (599.1, 220.7), (602.8, 222.5), (610.1, 219.8), (616.5, 213.4)], 1.2),
        ([(674.8, 211.9), (668.1, 214.8), (663.9, 220.7), (660.2, 222.5), (652.9, 219.8), (646.5, 213.4)], 1.2),
        ([(616.1, 236.8), (609.2, 247.2), (604.1, 257.3), (602.2, 263.7)], 1.3),
        ([(646.9, 236.8), (653.8, 247.2), (658.9, 257.3), (660.8, 263.7)], 1.3),
        ([(604.6, 270.1), (608.3, 261.8), (614.7, 256.9), (622.0, 255.1), (626.6, 254.3)], 1.5),
        ([(658.4, 270.1), (654.7, 261.8), (648.3, 256.9), (641.0, 255.1), (636.4, 254.3)], 1.5),
        ([(604.6, 275.5), (606.4, 280.1), (608.3, 283.8)], 1.6),
        ([(658.4, 275.5), (656.6, 280.1), (654.7, 283.8)], 1.6),
        ([(621.1, 303.0), (623.8, 314.0), (628.4, 328.6)], 1.1),
        ([(641.9, 303.0), (639.2, 314.0), (634.6, 328.6)], 1.1),
        ([(579.9, 232.6), (584.5, 239.0), (590.5, 246.6)], 2.0),
        ([(683.1, 232.6), (678.5, 239.0), (672.5, 246.6)], 2.0),
        ([(591.8, 279.2), (601.9, 288.3), (610.1, 299.3), (616.5, 312.1), (622.9, 324.9), (632.0, 341.4)], 1.8),
        ([(671.2, 279.2), (661.1, 288.3), (652.9, 299.3), (646.5, 312.1), (640.1, 324.9), (631.0, 341.4)], 1.8),
        # his ears
        ([(559.8, 215.2), (559.8, 204.2), (562.7, 199.8), (566.8, 204.6), (570.4, 213.4)], 1.4),
        ([(703.2, 215.2), (703.2, 204.2), (700.3, 199.8), (696.2, 204.6), (692.6, 213.4)], 1.4),
        ([(569.3, 213.4), (566.0, 220.7), (568.9, 229.5), (572.2, 238.0)], 1.3),
        ([(693.7, 213.4), (697.0, 220.7), (694.1, 229.5), (690.8, 238.0)], 1.3),
    ],
    "medium": [
        # forehead, frown
        ([(641, 127), (652, 130), (661, 134), (672, 135.6), (684, 132), (698, 126.6)], 1.3),
        ([(635, 134.6), (648, 138), (658, 145), (664, 153), (665, 161)], 1.4), ([(704, 131.6), (688, 138), (678, 147), (674.6, 156)], 1.4),
        ([(655, 147), (659, 159)], 1.2), ([(683, 145), (680, 158)], 1.2),
        # under his eyes, the bridge of his nose
        ([(655, 172), (646, 179), (635, 184), (622, 189)], 1.4), ([(684, 171), (695, 179), (707, 184.4)], 1.4),
        ([(660, 170), (662, 176), (660, 191)], 1.4), ([(678, 171), (677, 178), (679, 190)], 1.2),
        # nose, the folds beside it
        ([(658, 186), (653, 182), (649.4, 188), (649.4, 195), (654, 199), (660, 196.4), (665, 200), (670, 203.6), (676, 200), (682, 195), (689, 196),
          (693, 192), (692, 184), (688, 181), (682, 185)], 2.1),
        ([(648, 192), (641, 202), (632, 219)], 1.7), ([(694, 191), (702, 203), (709, 221)], 1.7),
        # between his teeth
        ([(650, 222.4), (664, 221.8), (678, 221), (688, 221.4), (700, 222)], 1.0),
        ([(682, 212), (682.6, 221)], 0.9), ([(688.4, 211), (688.6, 226)], 0.9), ([(694.6, 212), (694.4, 227)], 0.9), ([(674, 218), (674.4, 225)], 0.7),
        ([(666, 219), (666.4, 225)], 0.7),
        # under his lip, his chin, cheeks
        ([(654, 239.4), (664, 236), (674, 234.6), (682, 236), (687, 239.6)], 2.0), ([(624, 229), (630, 239), (640, 243), (649, 244)], 1.4),
        ([(692, 242), (700, 244), (710, 239), (716, 228)], 1.4),
        ([(609, 191), (620, 200), (625, 208), (626, 220)], 1.6), ([(733, 189), (724, 196), (718, 206)], 1.6)],
    "boss": [
        # his white brows, each an outline
        ([(629, 150), (636, 143), (643, 139.6), (655, 144), (665, 149.6), (675, 152)], 1.7), ([(740, 150), (730, 143), (721, 140), (710, 146), (700, 150), (690, 152)], 1.7),
        ([(631, 163), (636, 155.6), (645, 153), (655, 156), (667, 159), (677, 158)], 1.7), ([(738, 165), (732, 157), (724, 153.6), (712, 155), (700, 158), (689, 158)], 1.7),
        # forehead
        ([(654, 122.6), (668, 125), (682, 127), (696, 125.6), (710, 122), (721, 123.6)], 1.3), ([(667, 118), (681, 121.6), (696, 118)], 1.1),
        ([(640, 134), (650, 130.6), (662, 132), (673, 138), (679, 148)], 1.2), ([(724, 131), (712, 130), (700, 133), (690, 140), (687, 150)], 1.2),
        # round his eyes
        ([(673, 165), (667, 177), (658, 186), (647, 193)], 1.4), ([(692, 163), (700, 176), (708, 186), (717, 192)], 1.4),
        ([(637, 174), (649, 180), (660, 178), (669, 171)], 1.1), ([(698, 171), (706, 178.6), (716, 180), (727, 174)], 1.1),
        # nose, the folds beside it
        ([(677, 166), (679, 180), (677, 199)], 1.1), ([(688, 166), (687, 180), (690, 199)], 0.9),
        ([(672, 189), (668, 194), (668.4, 201), (673, 203), (678, 205), (683, 209), (688, 205), (694, 201.4), (699, 200), (700, 195), (695, 189)], 2.0),
        ([(666, 196), (660, 206), (651, 216)], 1.4), ([(701, 197), (707, 207), (715, 215)], 1.4),
        # hollow cheeks
        ([(629, 188), (634, 202), (639, 218), (643, 231)], 2.2), ([(738, 188), (731, 203), (726, 217), (722, 231)], 2.2),
        ([(633, 190), (640, 198), (645, 210), (647, 224)], 1.5), ([(733, 191), (726, 198), (721, 208), (720, 222)], 1.5),
        # moustache, mouth
        ([(668, 208), (656, 216), (650, 226), (646, 238), (643, 252)], 1.7), ([(699, 208), (710, 214), (718, 226), (723, 238), (726, 252)], 1.7),
        ([(683, 220), (672, 224.6), (663, 227), (658, 237), (656, 250)], 1.9), ([(684, 220), (694, 224), (704, 227), (708, 237), (710, 250)], 1.9),
        ([(670, 233), (684, 232.6), (698, 233)], 1.9)],
}
# The monk's open mouth, a flat black shape, and what is paper in it: his teeth. (A dark under the chins, as the hero's, was tried and
# left out: on their necks it sat apart from the chin, like a collar.)
MOUTH = [(635.6, 230.4), (640, 224), (644, 220), (658, 218.4), (674, 215), (684, 208.6), (692, 205), (699, 211), (704, 220), (708.6, 230), (697, 229.6), (684, 227),
         (670, 226), (655, 227.2), (646, 229.4)]
TEETH = [(647, 228), (650, 223), (660, 220.4), (675, 217.4), (682, 212.6), (690, 210.6), (697, 212.6), (699, 219), (700.6, 225), (699, 228.2), (685, 225.6),
         (670, 224.4), (655, 225.4)]
# The skillful enemy's beard and moustache, in the hero's darker grey (Chan, 2026-12-24: "so it is not fully white on his face"), in the
# front drawing's pixels as his face.
BEARD = {"skillful": [
    [(610.1, 296.0), (613.8, 291.5), (617.4, 294.2), (621.1, 296.9), (626.0, 290.5), (631.5, 283.2), (637.0, 290.5), (642.1, 296.9), (646.7, 294.2), (650.3, 291.5), (653.6, 296.0), (652.9, 299.7), (646.5, 312.5), (640.1, 325.3), (631.7, 341.8), (622.9, 325.3), (616.5, 312.5), (610.1, 299.7)],
    [(628.2, 254.0), (621.1, 254.5), (614.3, 256.3), (608.3, 261.3), (604.4, 269.7), (603.5, 277.4), (605.5, 285.1), (608.6, 294.6), (611.4, 293.5), (608.8, 284.0), (606.6, 276.6), (609.6, 269.7), (613.2, 264.9), (619.8, 262.2), (628.2, 260.7)],
    [(634.8, 254.0), (641.9, 254.5), (648.7, 256.3), (654.7, 261.3), (658.6, 269.7), (659.5, 277.4), (657.5, 285.1), (654.4, 294.6), (651.6, 293.5), (654.2, 284.0), (656.4, 276.6), (653.4, 269.7), (649.8, 264.9), (643.2, 262.2), (634.8, 260.7)]]}

# Where the hand-laid face takes the place of the traced one (its middle, half width, top and bottom, in the drawing's pixels).
FACE_BOX = {"easy": (670, 64, 124, 275), "thin": (647.5, 65, 205, 425), "medium": (670, 66, 112, 280), "boss": (683.5, 58, 112, 252), "skillful": (631.5, 56, 154, 342)}

# ---------------------------------------------------------------- the monk's muscles

# On his drawings from (480, 240), enlarged 2.386 times (as they were read off): the strokes, where they take the traced lines' place,
# and along each scar how far to either side the traced lines stay.
MONK_AT, MONK_SCALE = (480, 240), 2.386
MONK = {
    "front": [
        # chest
        ([(60, 335), (110, 395), (165, 445), (230, 484), (310, 495), (390, 480), (440, 452)], 3.0),
        ([(870, 310), (820, 380), (760, 440), (700, 482), (620, 495), (530, 482), (478, 452)], 3.0),
        ([(210, 118), (290, 135), (360, 150), (402, 166)], 2.0), ([(700, 118), (620, 135), (560, 150), (510, 166)], 2.0),
        ([(405, 158), (426, 174), (441, 194)], 2.0), ([(500, 158), (484, 174), (470, 194)], 2.0),
        ([(345, 108), (362, 138), (390, 160)], 1.8), ([(562, 95), (548, 134), (522, 156)], 1.8),
        # ribs
        ([(133, 492), (165, 525), (208, 541)], 2.2), ([(122, 545), (150, 575), (184, 586)], 2.0),
        ([(196, 545), (191, 582), (217, 621), (278, 641)], 2.3), ([(182, 610), (196, 660), (226, 700), (272, 722)], 2.0),
        ([(777, 488), (740, 525), (694, 541)], 2.2), ([(782, 540), (755, 575), (724, 590)], 2.0),
        ([(714, 545), (722, 582), (690, 616), (628, 641)], 2.3), ([(728, 618), (712, 670), (680, 705), (638, 723)], 2.0),
        # belly
        ([(248, 535), (308, 570), (368, 577), (418, 568)], 2.0), ([(522, 545), (562, 576), (612, 581), (662, 545)], 2.0),
        ([(290, 638), (284, 678), (310, 705), (356, 707)], 2.1), ([(578, 600), (614, 638), (620, 675), (590, 706), (530, 711)], 2.1),
        ([(284, 742), (290, 790), (322, 820), (404, 826)], 2.1), ([(622, 742), (613, 790), (588, 818), (508, 824)], 2.1),
        ([(446, 606), (448, 650), (440, 698)], 2.3), ([(447, 748), (441, 808)], 2.1), ([(434, 846), (450, 841), (468, 848)], 2.6),
        ([(158, 640), (184, 710), (232, 782)], 2.0), ([(748, 648), (715, 710), (670, 778), (628, 812)], 2.0)],
    "back": [
        # shoulder blades
        ([(190, 128), (298, 188), (336, 224), (361, 287)], 2.7), ([(352, 318), (349, 382), (376, 434), (412, 492), (446, 546), (482, 627)], 2.6),
        ([(808, 124), (720, 185), (666, 238), (660, 292)], 2.7), ([(672, 294), (681, 370), (660, 432), (622, 500), (590, 562), (534, 622)], 2.6),
        # under the arms
        ([(163, 306), (208, 354), (278, 402)], 2.3), ([(148, 408), (190, 445), (250, 466), (302, 460), (348, 424)], 2.5),
        ([(872, 296), (840, 350), (786, 398)], 2.3), ([(698, 418), (740, 468), (800, 480), (876, 452), (918, 424)], 2.5),
        # spine
        ([(438, 86), (476, 125), (502, 164)], 2.0), ([(562, 92), (535, 130), (524, 172)], 2.0),
        ([(512, 184), (506, 260), (495, 340), (474, 414)], 2.1), ([(512, 515), (510, 640), (508, 760), (508, 850)], 2.8),
        ([(456, 640), (444, 700), (412, 748), (382, 782)], 2.1), ([(544, 608), (580, 680), (620, 740), (658, 778)], 2.1),
        # waist
        ([(158, 578), (230, 624), (316, 636)], 2.1), ([(204, 688), (244, 740), (276, 788)], 2.1), ([(856, 588), (822, 690), (772, 758), (746, 804)], 2.3)]}
MONK_BOX = {
    "front": [(30, 262), (62, 440), (150, 660), (160, 782), (290, 812), (420, 870), (480, 870), (620, 812), (752, 782), (762, 640), (868, 352), (896, 262), (770, 40),
              (600, 40), (310, 40), (150, 40)],
    "back": [(150, 96), (84, 300), (150, 480), (210, 660), (208, 862), (816, 862), (812, 690), (884, 480), (930, 330), (846, 96), (620, -10), (430, -10)]}
MONK_KEPT = [([(698, 290), (590, 420), (448, 606)], 26), ([(600, 590), (520, 670), (368, 798)], 26), ([(345, 515), (352, 580)], 14), ([(778, 214), (822, 130), (900, 92)], 34),
             ([(216, 443)] * 2, 30), ([(690, 443)] * 2, 30)]

MONK_TATTOO = [([(210, 225)] * 2, 62), ([(305, 285)] * 2, 62), ([(595, 285)] * 2, 58), ([(705, 220)] * 2, 62)]      # (his script: as traced)

# The monk's shaved hair, one flat grey shape as the hero's (Chan, 2026-12-24: "give him the same gray cap like main character"), its hairline
# from his front drawing: outlines on the head's tiles (mm on him: x to the picture's right, from his left side toward his back; y up).
_HAIR = [(0, 1733), (14, 1734), (28, 1739), (42, 1744), (52, 1743), (59, 1735), (63, 1722), (67, 1706), (73, 1684), (84, 1684), (84, 1710), (150, 1712), (150, 1810)]
_NAPE = [(0, 1584), (30, 1587), (50, 1598), (66, 1622), (78, 1655), (84, 1710), (150, 1712), (150, 1810)]
CAP = {"medium": {
    "front": [(-x, y) for x, y in _HAIR[::-1]] + _HAIR[1:], "back": [(-x, y) for x, y in _NAPE[::-1]] + _NAPE[1:],
    "left": [(-150, 1810), (-150, 1745), (-72, 1745), (-77, 1737), (-94, 1714), (-90, 1699), (-75, 1684), (-45, 1684), (-22, 1662), (-10, 1655), (-5, 1668),
             (-2, 1690), (10, 1709), (28, 1713), (45, 1709), (57, 1690), (58, 1665), (53, 1645), (62, 1632), (82, 1610), (110, 1584), (150, 1584), (150, 1810)]}}
# The skillful enemy's, the same (Chan, 2026-12-24: "give him the same gray cap").
_HAIR = [(0, 1736), (20, 1737), (38, 1742), (50, 1741), (58, 1732), (63, 1714), (67, 1696), (73, 1676), (84, 1676), (84, 1688), (150, 1690), (150, 1810)]
_NAPE = [(0, 1572), (30, 1575), (48, 1585), (62, 1608), (74, 1640), (82, 1685), (150, 1690), (150, 1810)]
CAP["skillful"] = {
    "front": [(-x, y) for x, y in _HAIR[::-1]] + _HAIR[1:], "back": [(-x, y) for x, y in _NAPE[::-1]] + _NAPE[1:],
    "left": [(-150, 1810), (-150, 1745), (-80, 1745), (-76, 1732), (-80, 1712), (-72, 1695), (-58, 1678), (-38, 1674), (-26, 1650), (-18, 1640), (-15, 1655),
             (-12, 1668), (0, 1680), (14, 1681), (28, 1674), (36, 1655), (34, 1630), (30, 1610), (40, 1598), (58, 1587), (85, 1572), (150, 1572), (150, 1810)]}
for _foe in CAP.values():
    _foe["right"] = [(-x, y) for x, y in _foe["left"]]

# The skillful enemy from his left (mm: x toward his back, y up), after his side drawing, where the sculpt is smooth: the wrapping round
# his shin, the folds of his trousers and of his robe. His right side is the same turned over.
SIDE = {"skillful": [
    ([(-7, 366), (60, 359), (132, 361)], 2.4), ([(-9, 350), (60, 330), (137, 322)], 2.4), ([(-6, 322), (70, 334), (138, 350)], 2.2), ([(-5, 316), (60, 288), (136, 272)], 2.4),
    ([(-2, 278), (70, 290), (138, 312)], 2.2), ([(0, 270), (60, 244), (130, 230)], 2.4), ([(3, 236), (66, 246), (132, 264)], 2.2), ([(4, 226), (60, 204), (124, 194)], 2.4),
    ([(8, 194), (64, 202), (126, 218)], 2.2), ([(9, 184), (60, 166), (119, 160)], 2.4), ([(11, 156), (64, 160), (119, 174)], 2.2), ([(12, 146), (60, 134), (115, 132)], 2.4),
    ([(14, 122), (60, 114), (114, 118)], 2.4),
    ([(-88, 560), (-66, 500), (-34, 462)], 2.2), ([(128, 548), (108, 496), (70, 462)], 2.2), ([(-46, 440), (-6, 420), (44, 414)], 2.0), ([(118, 470), (100, 432), (62, 408)], 2.0),
    ([(-20, 520), (6, 478), (46, 452)], 1.8), ([(-52, 402), (-30, 420), (-14, 446)], 1.8)]}
SIDE_LEFT = [([(96, 1262), (72, 1196), (66, 1124)], 2.0), ([(-60, 1262), (-74, 1200), (-104, 1140)], 2.0), ([(-8, 1240), (-14, 1180), (-34, 1120)], 1.8)]


def forearms(x, y, behind):
    """The wrapping round the skillful enemy's forearms, seen from the front or from behind (mm): one band wound on and on, each turn
    leaving the front where it comes in behind, so it runs on whichever way the arm is turned. Gives its place and its lines."""
    place = (np.abs(x) > 528) & (np.abs(x) < 765) & (y > 1330) & (y < 1455)
    lines = []
    for s in (-1, 1):
        for a in np.arange(544, 750, 23.0):
            top, bottom = (a + 23, a + 11.5) if behind else (a, a + 11.5)
            lines.append(([(s * top, -1462), (s * (top + bottom + 9) / 2, -1392), (s * bottom, -1322)], 3.0))
    return place, Laid().seen(x, -y, lines=lines, even=True) & place


def beard(which, col, row):
    """The beard where a view's points fall on the front drawing: the beard itself, and the moustache."""
    return Laid().seen(col, row, shapes=BEARD[which][:1]), Laid().seen(col, row, shapes=BEARD[which][1:])


def by_side(which, x, y, right):
    """The strokes laid by hand on a side view (mm)."""
    laid = Laid()
    lines = [([(a, -b) for a, b in p], w) for p, w in SIDE[which] + ([] if right else SIDE_LEFT)]
    return laid.seen(-x if right else x, -y, lines=lines)


# The skillful enemy's shade (Chan, 2026-12-24: "abit too white and too clean, add some dark tones to his robes"): where his drawings are
# hatched, each a black brush stroke down the deepest of a fold, pressed near its start and drawn out thin (mm on him, x to the picture's
# right, y up; its width). The sides, which his drawings don't show hatched, have their grey shade as broad strokes too.
_KNEES = [([(-262, 432), (-212, 392), (-150, 384)], 9), ([(-112, 482), (-92, 436), (-66, 404)], 9), ([(262, 432), (212, 392), (150, 384)], 9),
          ([(112, 482), (92, 436), (66, 404)], 9)]
_SIDES = [([(-150, 1118), (-70, 1132), (-14, 1116)], 9), ([(34, 1115), (92, 1140), (126, 1172)], 10), ([(-90, 1022), (20, 1018), (136, 1024)], 8),
          ([(72, 1012), (98, 900), (116, 740)], 9), ([(-62, 442), (-8, 408), (56, 402)], 9), ([(118, 508), (96, 452), (58, 420)], 9)]
SHADE = {
    "front": _KNEES + [
        # his left side and the pit of his sleeve; over the sash and under it
        ([(190, 1262), (203, 1200), (188, 1128)], 12), ([(196, 1272), (246, 1304), (316, 1352)], 13), ([(196, 1270), (217, 1340), (224, 1412)], 10),
        ([(200, 1266), (270, 1284), (350, 1288)], 11), ([(-160, 1126), (-96, 1126), (-30, 1110)], 9), ([(14, 1112), (60, 1132), (112, 1166)], 11),
        ([(124, 1113), (162, 1136), (186, 1160)], 11), ([(-140, 1024), (-20, 1016), (62, 1020)], 9), ([(-150, 1232), (-96, 1206), (-40, 1240)], 7),
        # the skirt's folds, beside the tails, the cloth at his right hip, under the hem
        ([(-96, 1014), (-72, 920), (-24, 800)], 9), ([(-20, 1010), (0, 930), (34, 850)], 7), ([(48, 1000), (40, 890), (42, 742)], 10), ([(204, 970), (214, 860), (226, 720)], 11),
        ([(-226, 742), (-182, 786), (-128, 842)], 13), ([(-134, 826), (-126, 720), (-104, 574)], 13), ([(-98, 560), (-62, 556), (-30, 560)], 13),
        ([(46, 556), (124, 580), (222, 622)], 15)],
    "back": _KNEES + [
        ([(-190, 1272), (-246, 1306), (-320, 1350)], 13), ([(-190, 1270), (-207, 1340), (-216, 1410)], 9), ([(-188, 1258), (-182, 1190), (-168, 1126)], 11),
        ([(-70, 1426), (24, 1312), (146, 1190)], 8), ([(-136, 1114), (-70, 1138), (-8, 1110)], 10), ([(4, 1110), (62, 1138), (120, 1116)], 11),
        ([(-136, 1026), (0, 1018), (136, 1026)], 9), ([(-122, 1014), (-140, 900), (-160, 740)], 9), ([(98, 1010), (84, 890), (34, 730)], 9), ([(34, 1010), (14, 930), (-26, 860)], 8),
        ([(150, 834), (190, 794), (228, 748)], 13), ([(144, 800), (138, 680), (130, 574)], 12), ([(-244, 628), (-150, 592), (-50, 554)], 15), ([(42, 558), (85, 554), (126, 552)], 13)],
    "left": _SIDES + [
        ([(-56, 1292), (10, 1262), (86, 1270)], 11), ([(114, 1246), (88, 1184), (60, 1122)], 10), ([(-92, 1246), (-102, 1184), (-134, 1130)], 9),
        ([(-12, 976), (-14, 870), (-20, 720)], 16), ([(-134, 588), (-92, 610), (-52, 634)], 13), ([(26, 632), (82, 626), (156, 606)], 13)],
    "right": [([(-x, y) for x, y in p], w) for p, w in _SIDES] + [
        ([(-94, 818), (-52, 766), (-4, 730)], 13), ([(-2, 730), (52, 776), (98, 818)], 13), ([(118, 800), (124, 700), (118, 584)], 11), ([(-108, 800), (-122, 700), (-124, 600)], 11),
        ([(-60, 1010), (-24, 920), (4, 850)], 8)]}


_PALE = [([(134, 1256), (126, 1190), (138, 1116)], 46), ([(-120, 1206), (-116, 1160), (-140, 1114)], 34), ([(120, 1016), (150, 880), (196, 690)], 52),
         ([(-70, 1016), (-60, 860), (-62, 660)], 30), ([(126, 600), (132, 510), (104, 400)], 48), ([(-58, 600), (-62, 500), (-20, 396)], 36)]
_DARK = [([(150, 1190), (138, 1150), (110, 1112)], 20), ([(-140, 1156), (-110, 1128), (-50, 1112)], 16), ([(150, 1000), (168, 880), (190, 740)], 18),
         ([(120, 470), (100, 412), (20, 384)], 20), ([(-70, 470), (-52, 424), (-10, 392)], 14)]
GREYS = {"left": (_PALE + [([(-40, 990), (-26, 860), (-24, 640)], 44)], _DARK + [([(-4, 960), (-2, 820), (6, 650)], 20)]),
         "right": ([([(-x, y) for x, y in p], w) for p, w in _PALE] + [([(-70, 800), (0, 700), (80, 800)], 44)],
                   [([(-x, y) for x, y in p], w) for p, w in _DARK] + [([(-96, 806), (-40, 742), (0, 716)], 20), ([(0, 716), (44, 746), (100, 806)], 20)])}


def pressed(p, width):
    """The radius along a shade stroke: a quick point, its fullest a third of the way, a long thin tail."""
    s = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    return width / 2 * (0.08 + 0.92 * np.sin(np.pi * (s / max(s[-1], 1e-6)) ** 0.62) ** 1.25)


def shade(x, y, strokes):
    """Shade strokes on a view (mm)."""
    return Laid(pressed).seen(x, -y, lines=[([(a, -b) for a, b in p], w) for p, w in strokes])


# Their ears from the side: the hero's (hero_strokes.py HEAD_SIDE), set to each one's own ear: its back and front (mm toward his back
# from his middle), its bottom and top (mm up).
EAR = {"easy": (-5, 34, 1625, 1695), "medium": (0, 53, 1619, 1704), "skillful": (-11, 30, 1598, 1675)}
EAR_LINES, EAR_BOX = HEAD_SIDE[1:5], (19.0, 57.0, 1614.6, 1677.6)


def disc_line(mask, points, radius):
    """Lays discs along points (pixels: column, row), each its own radius."""
    for x, y, q in zip(points[:, 0], points[:, 1], radius):
        a0, a1, b0, b1 = int(max(y - q - 1, 0)), int(y + q + 2), int(max(x - q - 1, 0)), int(x + q + 2)
        part = mask[a0:max(a1, 0), b0:max(b1, 0)]
        if part.size:
            yy, xx = np.ogrid[a0:a0 + part.shape[0], b0:b0 + part.shape[1]]
            part |= (xx + 0.5 - x) ** 2 + (yy + 0.5 - y) ** 2 <= q * q


def swell(p, width):
    """The radius along a stroke: full from a third of the way, a point at both ends."""
    s = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    return width / 2 * (0.20 + 0.80 * np.sin(np.pi * (s / max(s[-1], 1e-6)) ** 0.85) ** 0.6)


class Laid:
    """Hand-laid masks on a drawing's own pixels, looked up where a view's points fall on it."""

    def __init__(self, tapered=None):
        self.tapered = tapered or swell

    def mask(self, lines=(), shapes=(), even=False):
        # (only where something is: the drawing is large)
        pts = np.concatenate([np.array(p, float) for p in [q for q, _ in lines] + list(shapes)])
        self.at = np.floor(pts.min(0) - 45)
        wide, high = (np.ceil(pts.max(0) + 45) - self.at).astype(int) * ZOOM
        out = np.zeros((high, wide), bool)
        for points, width in lines:
            p = curve(points, 0.5 / ZOOM)
            disc_line(out, (p - self.at) * ZOOM, np.full(len(p), width / 2) * ZOOM if even else self.tapered(p, width) * ZOOM)
        if shapes:
            y, x = np.mgrid[0:high, 0:wide]
            for q in shapes:
                out |= hs.within(np.array(q, float), self.at[0] + (x + 0.5) / ZOOM, self.at[1] + (y + 0.5) / ZOOM)
        return out

    def seen(self, col, row, **what):
        m = self.mask(**what)
        return hs.sample(m.astype(np.float32), (row - self.at[1]) * ZOOM - 0.5, (col - self.at[0]) * ZOOM - 0.5, 0.0) > 0.5


def face(which, col, row):
    """The hand-laid face where a view's points fall on the front drawing: the place it takes, its lines, its flat black."""
    middle, half, top, bottom = FACE_BOX[which]
    box = (np.abs(col - middle) < half) & (row > top) & (row < bottom)
    laid = Laid()
    ink = laid.seen(col, row, lines=[(p, w * 1.12) for p, w in FACE[which]])
    if which == "medium":
        mouth, teeth = laid.seen(col, row, shapes=[MOUTH]), laid.seen(col, row, shapes=[TEETH])
        ink |= mouth & ~teeth
    return box, ink


def monk(side, col, row):
    """The monk's hand-laid muscles: the place they take, their lines, where the redrawn lines stay (his scars and nipples), and
    where the traced ones do (his tattoo)."""
    c, r = (col - MONK_AT[0]) * MONK_SCALE, (row - MONK_AT[1]) * MONK_SCALE
    laid = Laid()
    kept, script = np.zeros(col.shape, bool), np.zeros(col.shape, bool)
    if side == "front":
        for line, reach in MONK_KEPT:
            kept |= laid.seen(c, r, lines=[(line, 2 * reach)], even=True)
        for line, reach in MONK_TATTOO:
            script |= laid.seen(c, r, lines=[(line, 2 * reach)], even=True)
    return hs.within(np.array(MONK_BOX[side], float), c, r), laid.seen(c, r, lines=[(p, w * MONK_SCALE) for p, w in MONK[side]]), kept & ~script, script


def ear(which, x, y, mirrored):
    """An ear on a side tile (mm: x toward the picture's right, y up): the place it takes, its lines."""
    if which not in EAR:
        return np.zeros(x.shape, bool), np.zeros(x.shape, bool)
    a, b, low, high = EAR[which]
    left, right, bottom, top = EAR_BOX
    x = -x if mirrored else x
    place = (x > a - 4) & (x < b + 4) & (y > low - 4) & (y < high + 4)
    laid = Laid()
    lines = [([(a + (u - left) * (b - a) / (right - left), low + (v - bottom) * (high - low) / (top - bottom)) for u, v in p], w * 1.15) for p, w in EAR_LINES]
    return place, laid.seen(x, y, lines=lines)


# ---------------------------------------------------------------- traced lines, redrawn

def skeleton(m):
    """A mask thinned to lines one pixel wide (Zhang and Suen)."""
    m = np.pad(m, 1).astype(np.uint8)
    r, c = np.nonzero(m)
    while True:
        gone = 0
        for step in (0, 1):
            p = [m[r + a, c + b] for a, b in ((-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1))]
            n = np.sum(p, 0)
            turns = sum((p[k] == 0) & (p[(k + 1) % 8] == 1) for k in range(8))
            ends = ((p[0] & p[2] & p[4]) | (p[2] & p[4] & p[6])) if step == 0 else ((p[0] & p[2] & p[6]) | (p[0] & p[4] & p[6]))
            out = (n >= 2) & (n <= 6) & (turns == 1) & (ends == 0)
            m[r[out], c[out]] = 0
            r, c = r[~out], c[~out]
            gone += out.sum()
        if not gone:
            return m[1:-1, 1:-1].astype(bool)


def paths(bone):
    """A skeleton's lines: from end or crossing to end or crossing, each a list of (row, column)."""
    at = set(zip(*(a.tolist() for a in np.nonzero(bone))))
    # (a corner neighbour already reached round the corner doesn't count)
    def near(p):
        r, c = p
        side = [q for q in ((r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1)) if q in at]
        return side + [q for q in ((r - 1, c - 1), (r - 1, c + 1), (r + 1, c - 1), (r + 1, c + 1))
                       if q in at and (q[0], c) not in at and (r, q[1]) not in at]
    links = {p: near(p) for p in at}
    nodes = [p for p in at if len(links[p]) != 2]
    used, out = set(), []
    for start in nodes + sorted(at):                             # (then what is left: closed rings)
        for nxt in links[start]:
            if (start, nxt) in used:
                continue
            line, a, b = [start], start, nxt
            while True:
                used.add((a, b))
                used.add((b, a))
                line.append(b)
                if len(links[b]) != 2 or b == start:
                    break
                a, b = b, next(q for q in links[b] if q != a)
            out.append(line)
    return out


def heading(p, back):
    """Which way a line leaves at its last point."""
    d = p[-1] - p[max(len(p) - 1 - back, 0)]
    return d / max(np.hypot(*d), 1e-6)


def link(lines, gap, back, turn=0.80):
    """Joins lines end to end where one carries on another's way across at most a gap, the straightest first."""
    lines = [p for p in lines if len(p) > 1]
    while True:
        ends = [(k, e) for k in range(len(lines)) for e in (0, 1)]
        tip = np.array([lines[k][-1 if e else 0] for k, e in ends]) if ends else np.zeros((0, 2))
        way = np.array([heading(lines[k] if e else lines[k][::-1], back) for k, e in ends]) if ends else tip
        cells, pairs = {}, []
        for i, t in enumerate(tip):
            cells.setdefault((int(t[0] // gap), int(t[1] // gap)), []).append(i)
        for i, t in enumerate(tip):
            a, b = int(t[0] // gap), int(t[1] // gap)
            for q in ((a + u, b + v) for u in (-1, 0, 1) for v in (-1, 0, 1)):
                for j in cells.get(q, ()):
                    if j <= i or ends[i][0] == ends[j][0]:
                        continue
                    d = tip[j] - t
                    far = np.hypot(*d)
                    straight = -way[i] @ way[j]
                    if far > gap or straight < turn or (far > 0.3 * gap and (way[i] @ d < 0.75 * far or -way[j] @ d < 0.75 * far)):
                        continue
                    pairs.append((far / gap - 2 * straight, i, j))
        taken = set()
        for _, i, j in sorted(pairs):
            (a, ea), (b, eb) = ends[i], ends[j]
            if a in taken or b in taken:
                continue
            taken |= {a, b}
            lines[a] = np.concatenate([lines[a] if ea else lines[a][::-1], lines[b][::-1] if eb else lines[b]])
            lines[b] = None
        lines = [p for p in lines if p is not None]
        if not taken:
            return lines


def eased(p, reach):
    """A line made smooth: points a pixel apart, each the mean of those round it, its ends where they were."""
    s = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    n = max(int(s[-1]), 4)
    at = np.linspace(0, s[-1], n)
    keep = np.r_[True, np.diff(s) > 0]
    q = np.stack([np.interp(at, s[keep], p[keep, k]) for k in (0, 1)], 1)
    r = min(int(3 * reach), n - 1)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / reach) ** 2)
    ahead = np.concatenate([2 * q[0] - q[r:0:-1], q, 2 * q[-1] - q[-2:-r - 2:-1]])
    return np.stack([np.convolve(ahead[:, c], k / k.sum(), "valid") for c in (0, 1)], 1)


def redrawn(ink, mm, short=12, gap=7, least=1.5, most=3.0, bold=1.2, solid=6.0, ease=3.5):
    """Traced lines laid down again as strokes (see above; the numbers in millimetres, mm pixels to one). Patches wider than
    solid stay the shapes they are."""
    deep = hs.distance(ink, solid * mm)
    patch = hs.grow(hs.without_bits(deep > solid / 2 * mm, 1.6 * solid * mm), solid / 2 * mm) & ink      # (a thick spot on a line isn't one)
    lines = [np.array(p, float) for p in paths(skeleton(ink & ~patch))]
    # (whiskers on a line's side: off, so it runs on past them)
    length = lambda p: np.hypot(*np.diff(p, axis=0).T).sum()
    ends = {}
    for p in lines:
        for e in (0, -1):
            ends[tuple(p[e])] = ends.get(tuple(p[e]), 0) + 1
    lines = [p for p in lines if length(p) > 3 * mm or (ends[tuple(p[0])] > 1 and ends[tuple(p[-1])] > 1)]
    lines = link(lines, 1.5 * mm, int(5 * mm))
    lines = link([p for p in lines if length(p) > 2.5 * mm], gap * mm, int(6 * mm))
    out = patch.copy()
    for p in lines:
        if length(p) < short * mm:
            continue
        r, c = p.astype(int).T
        width = np.clip(2 * np.median(deep[r, c]) * bold, least * mm, most * mm)
        # (a short stroke is a thin one)
        width *= min(1, 0.65 + length(p) / (60 * mm))
        q = eased(p, ease * mm)
        disc_line(out, q[:, ::-1] + 0.5, swell(q, width))
    return out
