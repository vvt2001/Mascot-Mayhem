"""Draws what the mascots shoot, throw and leave behind. No packages needed.
Run from the project root:  python art-src/fx/make_shots.py   (writes godot/art/fx/shots.png and shots.json)
The ink blobs and the star are grey: the game gives them their colour. Every picture points to the right; the game turns it to where it flies. Each letter is a colour of that picture's
palette, dots are empty, and a dark outline is added by itself. One picture = one or more frames of at most 14 x 14."""
import json, struct, zlib
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent.parent / 'godot/art/fx'
CELL, COLUMNS, INK = 16, 4, '1a1230'

# name: (palette, outline?, frames)
SHOTS = {
'fire_blue': (dict(d='1f4fd0', b='3f8bff', c='7fd0ff', w='f2fdff'), False, ["""
......bbbb....
..d.bbbccccb..
.d.bbcccwwwcb.
d.dbbccwwwwwcb
.ddbbccwwwwwcb
d..bbcccwwwccb
..d.bbbccccbb.
.....dbbbbb...""", """
...d.bbbbb....
.d..bbccccbb..
d..bbccwwwccb.
.d.bbccwwwwwcb
d.dbbccwwwwwcb
.d.bbbccwwwccb
...dbbbccccbb.
..d...bbbbb...""", """
..d...bbbbb...
d..dbbbccccbb.
.d.bbcccwwwccb
..dbbccwwwwwcb
.d.bbccwwwwwcb
d..bbbccwwwcb.
.d..bbbcccbb..
....d.bbbb...."""]),
'fire': (dict(r='d8371c', o='ff8a24', y='ffd451', w='fff7c8'), False, ["""
...rrr...
..roooor.
r.roywyor
.rroywwyo
r.rooyyor
...roor..""", """
..r..rrr.
r..rooor.
.rrooyyor
r.royywyo
..rooyyor
.r..rrr..""", """
.r..rr...
...rooorr
r.rooywyo
.rroyywyo
..rooyyor
r...rrr.."""]),
'feather': (dict(d='1f3a86', b='3f68c8', c='8fb8f5', w='f0f6ff'), True, ["""
.bb.ccc.c...
.bbbbccccccw
.dddddddddww
dd.bbbccccw.
...bb.cc.w..""", """
...bb.cc.w..
dd.bbbccccw.
.dddddddddww
.bbbbccccccw
.bb.ccc.c..."""]),
'feather_storm': (dict(d='4a1f86', b='7a3fd0', c='b98cf5', w='ffe66b'), True, ["""
.bb.ccc.c...
.bbbbccccccw
.dddddddddww
dd.bbbccccw.
...bb.cc.w.."""]),
'shard': (dict(d='7a2f9c', p='e85fc0', q='ffb8ea', w='ffffff'), True, ["""
..ppqqqq....
ddpppqqqqww.
dddpppppqqqw
.dddpppp....""", """
..vvuuuu....
eevvvuuuuww.
eeevvvvvuuuw
.eeevvvv....""", """
..bbcccc....
ffbbbccccww.
fffbbbbbcccw
.fffbbbb...."""]),
'ember': (dict(k='4a3730', m='6d5040', o='f08a1c', y='ffc83f', w='fff0a8'), True, ["""
..kmmmk..
.kmooomk.
kmoyyyomk
moyywyyom
moywwwyom
moyywyyom
kmoyyyomk
.kmooomk.
..kmmmk.."""]),
'dart': (dict(d='a81f28', r='f0463c', w='ffd2b0', y='ffd451'), True, ["""
yrr.....
.yrrrw..
yyrrrrrw
.ydddd..
ydd....."""]),
'gear': (dict(k='59617c', g='98a4c4', w='e4ecff', o='f0a030'), True, ["""
....gg....
.gg.ww.gg.
.gwwwwwwg.
..wwggww..
ggwgookwgg
wwwgokkwww
..wwkkww..
.gwwwwwwk.
.gg.ww.kk.
....gg...."""]),
'fish': (dict(d='c23a5e', r='ff6f8f', w='fff4ea', k='2a1c3c', o='ff9a24', y='ffe05a'), True, ["""
.....rrr....
oyd.rrrrrr..
yyddrrrrrwkw
oyddrwwwwwww
yyddrrwwwww.
oyd..rrrr...""", """
.....rrr....
yyd.rrrrrr..
ooddrrrrrwkw
yyddrwwwwwww
ooddrrwwwww.
yyd..rrrr..."""]),
'ball': (dict(k='2c3044', g='555d7c', w='aab4d4', c='c9d2ec'), True, ["""
........gggg..
.......gwwggk.
c.c.c.gwwgggkk
.c.c.cggggggkk
......gggggkkk
.......ggkkkk.
........kkkk.."""]),
'eye': (dict(g='cfe8f0', w='ffffff', t='34c6d0', k='14223c', r='e88aa8'), True, ["""
..rgwwg..
.gwwwwwg.
rgwwttwwg
gwwtkkttw
gwwtkkktw
rgwwtttwg
.gwwwwwg.
..rgwwg.."""]),
'scratch': (dict(b='5f8cf0', c='c4dcff', p='f07ab4', q='ffd2ea', w='ffffff'), False, ["""
.......c...w
.c...cb..cc.
cb..cb..cb..
b..cb..cb...
..cb..cb..c.
.cb..cb..cb.
.b...b..cb..
.......cb...""", """
.......q...w
.q...qp..qq.
qp..qp..qp..
p..qp..qp...
..qp..qp..q.
.qp..qp..qp.
.p...p..qp..
.......qp..."""]),
'slash': (dict(d='2f4fc0', b='5f9cff', c='b0dcff', w='ffffff'), False, ["""
...bcw........
.....ccw......
.......cw.....
........cw....""", """
.dbccw........
...bbccw......
.....bbccw....
.......bccw...
........bccw..
.........bcw..
.........bcw..
.........bcw..
.........cw...""", """
....d.b.......
.......bc.....
.........bc...
..........bw..
..........bcw.
..........bcw.
..........bcw.
.........bccw.
........bccw..
......bbccw...
....bbccw.....
..dbccw......."""]),
'ink': (dict(k='4c4c4c', p='909090', q='f4f4f4'), False, ["""
...kkk..k.
.kkpppk...
kkpqqppkk.
kppqpppppk
kkpppppkk.
.kkpppk..k
k..kkk....""", """
.k..kkk...
..kkppkk..
kkppqqppk.
.kpqqppppk
kkppppppk.
..kkppkk..
...kk...k."""]),
'page': (dict(w='fff8e6', g='c9b88f', k='4a3a5c'), True, ["""
.wwwwwww
wwkkkkww
wwwwwwwg
wkkkkwwg
wwwwwwg.
wwkkwwg.
wwwwgg..""", """
...wwwww
.wwkkkww
wwwwwwg.
wkkkkwg.
.wwwwwgg
..gggg.."""]),
'paw': (dict(p='ff9ac0', q='ffd6e6'), False, ["""
...qq.qq...
.q.qp.pq.q.
qp.pp.pp.pq
pp.......pp
...qppp....
..qpppppp..
..ppppppp..
..pp...pp.."""]),
# A key that winds up whoever stands below it, and the cogs that come out
'key': (dict(o='ffbd62', w='ffe2a8', d='d98a35', s='c9d3e8', t='8c97b5'), True, ["""
.ooo.....ooo.
owwoo...owwoo
owooooooowooo
ooooooooooooo
dooodddddoood
.ddd.sst.ddd.
.....sst.....
.....sst.....
.....sst.....
.....sstss...
.....sstst...
.....sst.....""", """
.oo...oo.
owoo.owoo
owooooooo
ooooooooo
doodddood
.dd.t.dd.
...sst...
...sst...
...sst...
...sst...
...ssts..
...sst...""", """
.oo.
owoo
owoo
oooo
dood
.dd.
.st.
.st.
.st.
.st.
.st.
.st.""", """
.oo...oo.
ooow.ooow
oooooooow
ooooooooo
doodddood
.dd.t.dd.
...sst...
...sst...
...sst...
...sst...
..tsst...
...sst..."""]),
'cog': (dict(g='5fe88a', w='c8ffd8'), True, ["""
...gg...
.gwwggg.
.gw..gg.
gw....gg
gw....gg
.gg..gg.
.gggggg.
...gg...""", """
.g....g.
gwwwwggg
.w....g.
.w....g.
.g....g.
.g....g.
gggggggg
.g....g."""]),
'padlock': (dict(g='aab6da', w='f2f7ff', k='6a7498', y='ffcf45', l='fff0a8', o='c98a1e', d='2a2338'), True, ["""
...wggk...
..wg..gk..
..w....k..
..w....k..
llllllllly
lyyyyyyyyo
lyyyddyyyo
lyyyddyyyo
lyyyydyyyo
lyyyydyyyo
yooooooooo"""]),
'star': (dict(w='ffffff'), False, ["""
...w...
...w...
..www..
wwwwwww
..www..
...w...
...w..."""]),
# ---- Promise ----
'seed': (dict(g='2f9a5c', l='7fe08a', w='e9ffd0', y='c8e86a'), True, ["""
..ggl....
.glllw...
..gyyyyw.
...yyyyyw
..gyyyyw.
.glllw...
..ggl....""", """
.........
gggll....
.glllyyw.
...yyyyyw
.glllyyw.
gggll....
........."""]),
'swing': (dict(d='b01f2c', b='f2453a', c='ffc24a', w='fff6d8'), False, ["""
...bcw........
.....ccw......
.......cw.....
........cw....""", """
.dbccw........
...bbccw......
.....bbccw....
.......bccw...
........bccw..
.........bcw..
.........bcw..
.........bcw..
.........cw...""", """
....d.b.......
.......bc.....
.........bc...
..........bw..
..........bcw.
..........bcw.
..........bcw.
.........bccw.
........bccw..
......bbccw...
....bbccw.....
..dbccw......."""]),
'orb': (dict(d='2f5fc8', b='5f9cf5', c='a8d4ff', w='ffffff', k='1c2850'), True, ["""
...bbbb...
..bcccwb..
.bccwwwcb.
bccwwkwwcb
bccwwkwwcb
dbcwwkkkcb
dbccwwwwcb
.dbccccbb.
..ddbbbd..
...dddd...""", """
...bbbb...
..bcccwb..
.bccwwwcb.
bccwwwwwcb
bccwwwwwcb
dbcwwkkkcb
dbccwkwwcb
.dbcckcbb.
..ddbbbd..
...dddd...""", """
...bbbb...
..bcccwb..
.bccwwwcb.
bccwwwwwcb
bccwwwwwcb
dbckkkwwcb
dbccwkwwcb
.dbcckcbb.
..ddbbbd..
...dddd...""", """
...bbbb...
..bcccwb..
.bccwkwcb.
bccwwkwwcb
bccwwkwwcb
dbckkkwwcb
dbccwwwwcb
.dbccccbb.
..ddbbbd..
...dddd..."""]),
'cut': (dict(d='b8741c', o='f0b83c', y='ffe58a', w='ffffff'), False, ["""
.yw...........
..yww.........
...oyww.......
.....oyw......""", """
.dow..........
..doyw........
...doyww......
....doywww....
......doywww..
........doyww.
..........doyw""", """
..............
....d.........
.....do.......
......doo.....
........doy...
..........doy.
............dy"""]),
'note': (dict(b='3f9fe8', c='a8e4ff', w='ffffff', p='f069b4', q='ffc4e2'), True, ["""
....bbb.
....bccb
....b..b
....b...
....b...
.bbbb...
bccbb...
bcbbb...
.bbb....""", """
...ppppp
...pqqqp
...p...p
...p...p
...p...p
.ppp.ppp
pqpppqpp
pppppppp
.pp..pp."""]),
'crumb': (dict(b='8a4a1c', o='d08a3c', y='ffd27a', w='fff4d0'), True, ["""
..oo..
.oyyo.
oywyyo
oyyyob
.oobb.""", """
.oyo.
oywyo
.byob
..bb.""", """
.oo.
oyyo
byob
.bb."""]),
'cheese': (dict(o='d8871c', y='ffc83c', l='ffe98a', h='c26f12'), True, ["""
.......ll.
....llllyy
..lllyyyyy
llyyyhhyyy
yyhyyhhyyo
yyyyyyyyoo
oohhooooo.
ooooooo..."""]),
'dice': (dict(w='ffffff', s='c9cfe6', r='e5344a', g='98a2c4'), True, ["""
wwwwwwwg
wrrwwwwg
wrrwwwwg
wwwwwwwg
wwwwrrwg
wwwwrrwg
wwwwwwwg
sssssssg""", """
...ww...
..wwww..
.wwrrww.
wwwrrwww
gwwwwwws
.gwwwws.
..gwws..
...gs...""", """
wwwwwwwg
wrwwwrwg
wwwwwwwg
wwwrwwwg
wwwwwwwg
wrwwwrwg
wwwwwwwg
sssssssg""", """
...ww...
..wrrw..
.wwwwww.
wrwwwwrw
gwwwwwws
.gwrrws.
..gwws..
...gs..."""]),
'sun': (dict(o='f08a1c', y='ffc83c', l='ffe98a', w='ffffff'), False, ["""
.....o.....
.o...y...o.
..y.lll.y..
...lwwwl...
..lwwwwwl..
oylwwwwwlyo
..lwwwwwl..
...lwwwl...
..y.lll.y..
.o...y...o.
.....o.....""", """
...o...o...
...yo.oy...
.oy.lll.yo.
oy.lwwwl.yo
..lwwwwwl..
..lwwwwwl..
..lwwwwwl..
oy.lwwwl.yo
.oy.lll.yo.
...yo.oy...
...o...o..."""]),
'comet': (dict(p='f069b4', v='8a5cf5', b='5fc0ff', y='ffe66b', w='ffffff'), False, ["""
pp........w...
.pppp....wyw..
vvvvvvppwyyyww
.vvvvvvwyyyyyw
bbbbbbvvwyyyww
.bbbb....wyw..
bb........w..."""]),
# The clock of the Timekeeper: it runs backwards, or stands still
'clock': (dict(o='f6c651', d='c8892f', w='ffffff', s='d5e2fa', k='1c2850'), True, ["""
....oooo....
..oowwwwoo..
.owwwkwwwwo.
.owwwkwwwwo.
owwwwkwwwwso
owwwwkwwwwso
owwwwkkkkwso
owwwwwwwwwso
.dwwwwwwwsd.
.dwwwwwwssd.
..ddssssdd..
....dddd....""", """
....oooo....
..oowwwwoo..
.owwwkwwwwo.
.owwwkwwwwo.
owwwwkwwwwso
owwwwkwwwwso
owkkkkwwwwso
owwwwwwwwwso
.dwwwwwwwsd.
.dwwwwwwssd.
..ddssssdd..
....dddd....""", """
....oooo....
..oowwwwoo..
.owwwwwwwwo.
.owwwwwwwwo.
owwwwwwwwwso
owwwwwwwwwso
owkkkkwwwwso
owwwwkwwwwso
.dwwwkwwwsd.
.dwwwkwwssd.
..ddssssdd..
....dddd....""", """
....oooo....
..oowwwwoo..
.owwwwwwwwo.
.owwwwwwwwo.
owwwwwwwwwso
owwwwwwwwwso
owwwwkkkkwso
owwwwkwwwwso
.dwwwkwwwsd.
.dwwwkwwssd.
..ddssssdd..
....dddd...."""]),
'sleep': (dict(v='7a4fd0', l='d8c0ff'), True, ["""
llllll
vvvlll
..lll.
.lll..
lllvvv
llllll""", """
llll
.vll
llv.
llll"""]),
# Over a building without power: a crystal that has gone out
'dark': (dict(g='8c92ac', d='5a6080', w='c8cde0', r='ff4a4a'), True, ["""
rr...w...rr
rrr.wgd.rrr
.rrrwgdrrr.
..rrrgrrr..
...rrrrr...
..wrrrrrd..
...rrrrr...
..rrrdrrr..
.rrrwgdrrr.
rrr.wgd.rrr
rr...g...rr"""]),
'clod': (dict(a='5a4590', b='8a6fd0', c='c8b0f5'), True, ["""
.bcc.
bbbcc
abbbb
.aab.""", """
.cb.
cbbb
abba
.a..""", """
..bcc..
.bbbbc.
abbbbba
.aabaa."""]),
# On buildings that burn: flames that stand up, and smoke that rises and spreads
'blaze': (dict(r='c8301c', o='ff8a24', y='ffd451', w='fff7c8'), False, ["""
....r.....
....rr....
.r..ror...
.r.roor...
...roorr..
..rooyor.r
.rroyyoor.
.royyyyor.
rooywwyoor
royywwyyor
royywwyyor
.royyyyor.
..rroorr..""", """
.....r....
...r.r....
...rr...r.
..rorr..r.
..roor....
.rroyorr..
.royyoor..
rooyyyyor.
royywyyoor
royywwyyor
rooywwyoor
.rooyyoor.
..rroorr..""", """
...r......
.r........
.r..rr....
...rorr...
..rroor.r.
..royoorr.
.rroyyyor.
.royyyyoor
rooywyyyor
royywwyyor
royywwyoor
.rooyyoor.
..rroorr..""", """
......r...
...r..r...
...rr.....
r.rrorr...
..roor.r..
.rroyorr..
.rooyyyor.
.royyyyor.
rooyywyoor
royywwyyor
rooywwyyor
.royyyoor.
..rroorr.."""]),
'smoke': (dict(a='2a2635', b='45404f', c='625d6c', d='858090'), False, ["""
.bcc.
bccdc
bbccc
.abb.""", """
..bcc...
.bccddc.
bbccddcb
abbccccb
.abbcbb.
...aab..""", """
...bbcc....
.bbccddcc..
bbbccdddcb.
bbbbccddccb
abbbbccccbb
.aabbbccbb.
...aabbaa..""", """
....bbc.bb..
..bbccdcccb.
.bbcccdd.ccb
bb.bccccdccb
bbbbbccccc.b
.abbb.bccbb.
..aabbbbaa..
.....aa....."""]),
'wave': (dict(d='2f7fd6', b='5fb4ff', c='a8e0ff', w='ffffff'), True, ["""
.wcw......
..wwcw....
b..cwwc...
..b.bcww..
.b.dbbcww.
b.d.dbbcww
.b.dbbbcww
b.d.dbbcww
..b.dbbcww
.b.dbbcww.
b...bbcw..
...bcwwc..
..wwcw....
.wcw......""", """
wcw.......
.cwwcw....
..bcwwc...
.b.dbcww..
b.d.bbcww.
.b.dbbbcww
b.d.dbbcww
.b.dbbbcww
b.d.bbbcww
..b.dbcww.
.b..bbcw..
..bccwwc..
.wwcw.....
..w......."""]),
'drop': (dict(b='4fa6f6', c='a8e0ff', w='ffffff'), True, ["""
..b..
..b..
.bcb.
.bcb.
bccwb
bcccb
.bbb.""", """
.b..
.cb.
bcwb
.bb.""", """
.bb.
bwcb
.bb."""]),
'bite': (dict(w='ffffff', s='d4cfe6', r='f0566a'), True, ["""
.www..www.
wwwwwwwwww
wwsw.wwsww
.ww...ww..
..........
..........
..........
..........
.ww...ww..
wwsw.wwsww
wwwwwwwwww
.www..www.""", """
..........
..........
.www..www.
wwwwwwwwww
wwsw.wwsww
.ww...ww..
..........
.ww...ww..
wwsw.wwsww
wwwwwwwwww
.www..www.
..........""", """
....rr....
..r....r..
..........
.www..www.
wwwwwwwwww
wwswwwwsww
wswwswwwsw
wwwwwwwwww
.www..www.
..........
..r....r..
....rr...."""]),
'fangs': (dict(w='fffdf2', s='d8d0c0', y='ffe27a'), True, ["""
.wwwwwwwww.
wwwwwwwwwww
.www...www.
.sww...wws.
..w.....w..
...........
...........
...........
...w...w...
..www.www..
.wwwwwwwww.""", """
...........
...........
.wwwwwwwww.
wwwwwwwwwww
.www...www.
.sww...wws.
..w.w.w.w..
...wwwww...
.wwwwwwwww.
...........
...........""", """
.....y.....
.y...y...y.
..y.....y..
...........
yy.......yy
...........
..y.....y..
.y...y...y.
.....y....."""]),
# For the skills of the giants
'bone': (dict(w='fffdf0', s='ddd0b4', d='b8a684'), True, ["""
.ww.......ww.
wwww.....wwww
wwwwwwwwwwwww
.wwwwwwwwwww.
.sssssssssss.
sssssssssssss
ssdd.....ssdd
.dd.......dd."""]),
'alert': (dict(y='ffe24a', o='ff9a2e', w='fff8d0'), True, ["""
.www.
wyyyw
wyyyo
wyyyo
.yyo.
.yyo.
..o..
.....
.yyo.
.yyo.""", """
wwwww
wyyyw
wyyyo
wyyyo
wyyyo
.yyo.
.yyo.
.....
.yyo.
.yyo."""]),
'plume': (dict(r='c8321c', o='ff7a24', y='ffc23e', w='fff3b8'), True, ["""
.rr.ooo.o...
.rrrroooooyw
.rrrrrrrryyw
rr.rrroooyw.
...rr.oo.y..""", """
...rr.oo.y..
rr.rrroooyw.
.rrrrrrrryyw
.rrrroooooyw
.rr.ooo.o..."""]),
'bubble': (dict(b='6fb8f0', c='bfe6ff', w='ffffff'), False, ["""
...bccb...
.bc....cb.
.c.ww...c.
b.ww.....b
c.w......c
c........c
b........b
.c.....w.c
.bc...w.b.
...bccb...""", """
..bcb..
.b.w.b.
b.w...b
c.....c
b.....b
.b...b.
..bcb..""", """
b...c...b
.........
..c...b..
.........
c.......c
.........
..b...c..
.........
b...c...b"""]),
'paper': (dict(w='fffef4', s='d9d3c0', l='9aa6d8', r='e0263c'), True, ["""
wwwwwwww..
wllllllws.
wwwwwwwwww
wlllwrrrrw
wwwwwrwwww
wlllwrrrww
wwwwwrwwww
wlllwrwwww
wwwwwwwwww
wllllllllw
ssssssssss""", """
..wwwwwwww
.swrrrrlww
wwwrwwwwww
wllrrrwllw
wwwrwwwwww
wllrwwwllw
wwwwwwwwww
wllllllllw
wwwwwwwwww
wllllllllw
ssssssssss"""]),
# ---- Straps across an impounded machine: 12 wide, so that one follows the other ----
'chain': (dict(g='aab6da', w='f2f7ff', k='6a7498', d='1a1230'), False, ["""
.dddddddd...
dwwwwwwggddd
dwddddddgggk
wwwgkddwwwgk
dgddddddkkkk
dggggkkkkddd
.dddddddd..."""]),
'tape': (dict(y='ffd23a', l='ffe98a', d='241c34'), False, ["""
dddddddddddd
lllddddlllll
yyddddyyyyyy
yddddyyyyyyd
ddddyyyyyydd
dddyyyyyyddd
dddddddddddd"""]),
}
SHOTS['shard'][0].update(v='a05cf5', u='dcc0ff', e='4f2fa8', b='4f9bf5', c='c0e8ff', f='234f9c')


def rgb(h): return (int(h[:2], 16), int(h[2:4], 16), int(h[4:], 16), 255)


def cell(palette, outline, text):
    rows = text.strip('\n').split('\n'); h, w = len(rows), max(map(len, rows))
    assert h <= 14 and w <= 14, (w, h)
    px = [[(0, 0, 0, 0)] * CELL for _ in range(CELL)]
    ox, oy = (CELL - w) // 2, (CELL - h) // 2
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != '.': px[oy + y][ox + x] = rgb(palette[ch])
    if outline:
        full = [[p[3] for p in row] for row in px]
        for y in range(CELL):
            for x in range(CELL):
                if not full[y][x] and any(0 <= x + a < CELL and 0 <= y + b < CELL and full[y + b][x + a] for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))): px[y][x] = rgb(INK)
    return px


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    sheet, info = [], {}
    for n, (name, (palette, outline, frames)) in enumerate(SHOTS.items()):
        cells = [cell(palette, outline, f) for f in frames] + [[[(0, 0, 0, 0)] * CELL for _ in range(CELL)]] * (COLUMNS - len(frames))
        for y in range(CELL): sheet.append([p for c in cells for p in c[y]])
        info[name] = [n, len(frames)]
    raw = b''.join(b'\0' + b''.join(bytes(p) for p in row) for row in sheet)
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    (OUT / 'shots.png').write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', CELL * COLUMNS, len(sheet), 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
    (OUT / 'shots.json').write_text('{\n' + ',\n'.join(f'  "{k}": {json.dumps(v)}' for k, v in info.items()) + '\n}\n', newline='\n')
    print(len(info), 'pictures')


if __name__ == '__main__': main()
