#!/usr/bin/env python3
"""Lettering of our own. Every letter is a skeleton of strokes (below); a tool runs along it: a broad nib, a chisel, a brush, a branding iron. Twenty tools make twenty typefaces.
   fontsmith.py <out folder> [number ...]"""
import sys, os, numpy as np
from shapely.geometry import Polygon, MultiPolygon, Point, LineString, box
from shapely.ops import unary_union
from shapely import affinity
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
# ---------------------------------------------------------------- skeletons. y 0 foot, 1 top of the small letters (or of the capitals), 1.5 top of b d h k l, -.46 foot of g j p q y
# each stroke: start, end (s: a foot or head that may carry a serif, t: a free end, j: runs into another stroke), then the path
LOW = dict(
 a=[('t', 's', 'M.15 .80C.22 .95 .33 1 .45 1C.64 1 .72 .88 .72 .70L.72 0'), ('j', 'j', 'M.72 .58C.50 .59 .10 .56 .10 .26C.10 .08 .22 0 .36 0C.52 0 .66 .10 .72 .25')],
 b=[('s', 'j', 'M.14 1.5L.14 .02'), ('j', 'j', 'M.14 .70C.22 .91 .36 1 .50 1C.75 1 .89 .78 .89 .5C.89 .22 .75 0 .50 0C.36 0 .22 .08 .14 .28')],
 c=[('t', 't', 'M.80 .80C.72 .93 .62 1 .48 1C.24 1 .08 .78 .08 .5C.08 .22 .24 0 .48 0C.63 0 .74 .07 .81 .19')],
 d=[('s', 's', 'M.83 1.5L.83 0'), ('j', 'j', 'M.83 .72C.75 .92 .62 1 .47 1C.22 1 .08 .78 .08 .5C.08 .22 .22 0 .46 0C.61 0 .75 .09 .83 .30')],
 e=[('j', 't', 'M.10 .53L.85 .53C.85 .84 .70 1 .48 1C.24 1 .08 .78 .08 .5C.08 .2 .26 0 .50 0C.66 0 .78 .08 .84 .20')],
 f=[('t', 's', 'M.66 1.40C.60 1.49 .52 1.5 .46 1.5C.30 1.5 .25 1.38 .25 1.2L.25 0'), ('t', 't', 'M.03 .97L.56 .97')],
 g=[('j', 'j', 'M.83 .72C.75 .92 .62 1 .47 1C.22 1 .08 .79 .08 .52C.08 .25 .22 .04 .46 .04C.61 .04 .75 .12 .83 .32'), ('s', 't', 'M.83 1L.83 -.10C.83 -.34 .69 -.46 .46 -.46C.31 -.46 .19 -.41 .11 -.31')],
 h=[('s', 's', 'M.14 1.5L.14 0'), ('j', 's', 'M.14 .68C.22 .89 .36 1 .51 1C.71 1 .79 .86 .79 .66L.79 0')],
 i=[('s', 's', 'M.15 1L.15 0'), ('dot', '', '.15 1.36')], j=[('s', 't', 'M.24 1L.24 -.16C.24 -.38 .14 -.46 -.01 -.46C-.06 -.46 -.10 -.45 -.13 -.43'), ('dot', '', '.24 1.36')],
 k=[('s', 's', 'M.14 1.5L.14 0'), ('s', 'j', 'M.74 1L.15 .43'), ('j', 's', 'M.33 .60L.80 0')], l=[('s', 's', 'M.15 1.5L.15 0')],
 m=[('s', 's', 'M.14 1L.14 0'), ('j', 's', 'M.14 .68C.22 .89 .34 1 .47 1C.65 1 .71 .86 .71 .66L.71 0'), ('j', 's', 'M.71 .68C.79 .89 .91 1 1.04 1C1.22 1 1.28 .86 1.28 .66L1.28 0')],
 n=[('s', 's', 'M.14 1L.14 0'), ('j', 's', 'M.14 .68C.22 .89 .36 1 .51 1C.71 1 .79 .86 .79 .66L.79 0')],
 o=[('c', '', 'M.48 1C.23 1 .08 .78 .08 .5C.08 .22 .23 0 .48 0C.73 0 .88 .22 .88 .5C.88 .78 .73 1 .48 1')],
 p=[('s', 's', 'M.14 1L.14 -.46'), ('j', 'j', 'M.14 .70C.22 .91 .36 1 .50 1C.75 1 .89 .78 .89 .5C.89 .22 .75 0 .50 0C.36 0 .22 .08 .14 .28')],
 q=[('s', 's', 'M.83 1L.83 -.46'), ('j', 'j', 'M.83 .72C.75 .92 .62 1 .47 1C.22 1 .08 .78 .08 .5C.08 .22 .22 0 .46 0C.61 0 .75 .09 .83 .30')],
 r=[('s', 's', 'M.14 1L.14 0'), ('j', 't', 'M.14 .64C.21 .88 .34 1 .48 1C.54 1 .59 .98 .63 .95')],
 s=[('t', 't', 'M.70 .83C.63 .94 .53 1 .42 1C.24 1 .13 .90 .13 .75C.13 .42 .74 .61 .74 .26C.74 .10 .60 0 .42 0C.27 0 .15 .06 .08 .19')],
 t=[('t', 't', 'M.26 1.32L.26 .24C.26 .07 .34 0 .46 0C.54 0 .61 .03 .65 .08'), ('t', 't', 'M.03 .97L.60 .97')],
 u=[('s', 'j', 'M.14 1L.14 .34C.14 .11 .24 0 .42 0C.58 0 .71 .10 .79 .30'), ('s', 's', 'M.79 1L.79 0')],
 v=[('s', 'j', 'M.03 1L.42 .01'), ('j', 's', 'M.42 .01L.81 1')], w=[('s', 'j', 'M.03 1L.34 .01'), ('j', 'j', 'M.34 .01L.64 .94'), ('j', 'j', 'M.64 .94L.94 .01'), ('j', 's', 'M.94 .01L1.24 1')],
 x=[('s', 's', 'M.05 1L.79 0'), ('s', 's', 'M.77 1L.04 0')], y=[('s', 'j', 'M.03 1L.44 .03'), ('s', 't', 'M.83 1L.38 -.24C.32 -.41 .23 -.46 .11 -.46C.07 -.46 .04 -.45 .01 -.44')],
 z=[('t', 'j', 'M.08 .98L.74 .98'), ('j', 'j', 'M.74 .98L.06 .02'), ('j', 't', 'M.06 .02L.78 .02')])
UP = dict(
 A=[('s', 'j', 'M.02 0L.44 1'), ('j', 's', 'M.44 1L.86 0'), ('j', 'j', 'M.17 .34L.71 .34')], B=[('s', 's', 'M.11 1L.11 0'), ('j', 'j', 'M.11 .985L.36 .985C.58 .985 .65 .88 .65 .76C.65 .61 .54 .525 .36 .525L.11 .525'), ('j', 'j', 'M.36 .525C.61 .525 .72 .42 .72 .27C.72 .10 .60 .015 .36 .015L.11 .015')],
 C=[('t', 't', 'M.86 .80C.77 .93 .66 1 .51 1C.23 1 .06 .78 .06 .5C.06 .22 .23 0 .51 0C.67 0 .79 .07 .87 .20')], D=[('s', 's', 'M.11 1L.11 0'), ('j', 'j', 'M.11 .985L.36 .985C.70 .985 .87 .78 .87 .5C.87 .22 .70 .015 .36 .015L.11 .015')],
 E=[('s', 's', 'M.11 1L.11 0'), ('j', 't', 'M.11 .985L.62 .985'), ('j', 't', 'M.11 .52L.53 .52'), ('j', 't', 'M.11 .015L.65 .015')], F=[('s', 's', 'M.11 1L.11 0'), ('j', 't', 'M.11 .985L.61 .985'), ('j', 't', 'M.11 .51L.52 .51')],
 G=[('t', 'j', 'M.86 .81C.77 .93 .66 1 .51 1C.23 1 .06 .78 .06 .5C.06 .22 .23 0 .52 0C.67 0 .79 .05 .87 .13L.87 .44'), ('t', 't', 'M.55 .44L.95 .44')], H=[('s', 's', 'M.11 1L.11 0'), ('s', 's', 'M.80 1L.80 0'), ('j', 'j', 'M.11 .51L.80 .51')],
 I=[('s', 's', 'M.11 1L.11 0')], J=[('s', 't', 'M.38 1L.38 .22C.38 .06 .29 0 .18 0C.10 0 .04 .03 .00 .08')], K=[('s', 's', 'M.11 1L.11 0'), ('s', 'j', 'M.74 1L.12 .42'), ('j', 's', 'M.33 .61L.80 0')], L=[('s', 's', 'M.11 1L.11 0'), ('j', 't', 'M.11 .015L.63 .015')],
 M=[('s', 's', 'M.11 1L.07 0'), ('j', 'j', 'M.11 1L.54 .12'), ('j', 'j', 'M.54 .12L.97 1'), ('s', 's', 'M.97 1L1.01 0')], N=[('s', 's', 'M.11 1L.11 0'), ('j', 'j', 'M.11 1L.81 0'), ('s', 's', 'M.81 1L.81 0')],
 O=[('c', '', 'M.51 1C.22 1 .06 .78 .06 .5C.06 .22 .22 0 .51 0C.80 0 .96 .22 .96 .5C.96 .78 .80 1 .51 1')], P=[('s', 's', 'M.11 1L.11 0'), ('j', 'j', 'M.11 .985L.38 .985C.62 .985 .70 .86 .70 .72C.70 .57 .60 .455 .38 .455L.11 .455')],
 Q=[('c', '', 'M.51 1C.22 1 .06 .78 .06 .5C.06 .22 .22 0 .51 0C.80 0 .96 .22 .96 .5C.96 .78 .80 1 .51 1'), ('j', 't', 'M.56 .20C.68 .04 .82 -.12 1.04 -.14')], R=[('s', 's', 'M.11 1L.11 0'), ('j', 'j', 'M.11 .985L.38 .985C.61 .985 .69 .87 .69 .735C.69 .59 .59 .485 .38 .485L.11 .485'), ('j', 's', 'M.40 .485L.80 0')],
 S=[('t', 't', 'M.68 .84C.60 .94 .50 1 .38 1C.20 1 .10 .89 .10 .75C.10 .42 .74 .60 .74 .26C.74 .10 .60 0 .40 0C.25 0 .12 .06 .05 .19')], T=[('t', 't', 'M.02 .985L.80 .985'), ('j', 's', 'M.41 .98L.41 0')], U=[('s', 's', 'M.11 1L.11 .36C.11 .12 .24 0 .45 0C.66 0 .79 .12 .79 .36L.79 1')],
 V=[('s', 'j', 'M.02 1L.42 .01'), ('j', 's', 'M.42 .01L.82 1')], W=[('s', 'j', 'M.02 1L.34 .01'), ('j', 'j', 'M.34 .01L.64 .92'), ('j', 'j', 'M.64 .92L.94 .01'), ('j', 's', 'M.94 .01L1.25 1')], X=[('s', 's', 'M.05 1L.80 0'), ('s', 's', 'M.77 1L.03 0')],
 Y=[('s', 'j', 'M.02 1L.41 .47'), ('s', 'j', 'M.80 1L.41 .47'), ('j', 's', 'M.41 .48L.41 0')], Z=[('t', 'j', 'M.07 .985L.74 .985'), ('j', 'j', 'M.74 .985L.05 .015'), ('j', 't', 'M.05 .015L.78 .015')],
 zero=[('c', '', 'M.40 .96C.18 .96 .07 .76 .07 .48C.07 .20 .18 0 .40 0C.62 0 .73 .20 .73 .48C.73 .76 .62 .96 .40 .96')], one=[('t', 'j', 'M.06 .76C.16 .80 .24 .86 .30 .95'), ('j', 's', 'M.30 .96L.30 0')],
 two=[('t', 'j', 'M.08 .75C.12 .89 .22 .96 .36 .96C.54 .96 .65 .86 .65 .70C.65 .50 .44 .32 .07 .02'), ('j', 't', 'M.07 .02L.70 .02')], three=[('t', 'j', 'M.10 .82C.17 .91 .26 .96 .36 .96C.52 .96 .61 .87 .61 .74C.61 .60 .50 .52 .30 .52'), ('j', 't', 'M.30 .52C.53 .52 .66 .43 .66 .27C.66 .10 .53 0 .34 0C.21 0 .11 .05 .05 .15')],
 four=[('j', 'j', 'M.50 .96L.05 .30'), ('j', 't', 'M.05 .30L.74 .30'), ('j', 's', 'M.50 .96L.50 0')], five=[('t', 'j', 'M.62 .94L.18 .94'), ('j', 'j', 'M.18 .94L.14 .53'), ('j', 't', 'M.14 .53C.21 .58 .28 .60 .36 .60C.54 .60 .67 .48 .67 .31C.67 .12 .53 0 .34 0C.21 0 .11 .05 .05 .15')],
 six=[('t', 'j', 'M.62 .88C.56 .94 .50 .96 .43 .96C.20 .96 .08 .72 .08 .40'), ('c', '', 'M.39 .58C.20 .58 .08 .46 .08 .29C.08 .12 .20 0 .39 0C.58 0 .69 .12 .69 .29C.69 .46 .58 .58 .39 .58')], seven=[('t', 'j', 'M.05 .94L.67 .94'), ('j', 's', 'M.67 .94C.48 .62 .36 .36 .30 0')],
 eight=[('c', '', 'M.39 .96C.24 .96 .13 .87 .13 .74C.13 .60 .24 .52 .39 .52C.54 .52 .65 .60 .65 .74C.65 .87 .54 .96 .39 .96'), ('c', '', 'M.39 .52C.20 .52 .08 .42 .08 .26C.08 .10 .20 0 .39 0C.58 0 .70 .10 .70 .26C.70 .42 .58 .52 .39 .52')],
 nine=[('c', '', 'M.38 .96C.19 .96 .08 .84 .08 .67C.08 .50 .19 .38 .38 .38C.57 .38 .69 .50 .69 .67C.69 .84 .57 .96 .38 .96'), ('j', 't', 'M.69 .56C.69 .24 .57 0 .34 0C.27 0 .21 .02 .15 .08')])
PUN = dict(period=[('dot', '', '.10 .05')], comma=[('dot', '', '.10 .05'), ('j', 't', 'M.13 .05C.14 -.06 .11 -.13 .03 -.19')], colon=[('dot', '', '.10 .05'), ('dot', '', '.10 .56')], semicolon=[('dot', '', '.10 .56'), ('dot', '', '.10 .05'), ('j', 't', 'M.13 .05C.14 -.06 .11 -.13 .03 -.19')],
 exclam=[('drop', 't', 'M.12 1L.12 .29'), ('dot', '', '.12 .05')], question=[('t', 't', 'M.06 .80C.10 .93 .20 1 .32 1C.47 1 .57 .91 .57 .77C.57 .55 .29 .54 .28 .27'), ('dot', '', '.28 .05')], quotesingle=[('drop', 't', 'M.08 1L.08 .74')], quotedbl=[('drop', 't', 'M.08 1L.08 .74'), ('drop', 't', 'M.27 1L.27 .74')],
 quoteright=[('dot', '', '.10 .93'), ('j', 't', 'M.13 .93C.14 .83 .11 .76 .04 .70')], quoteleft=[('dot', '', '.10 .78'), ('j', 't', 'M.07 .78C.06 .88 .09 .95 .16 1')], quotedblright=[('dot', '', '.10 .93'), ('j', 't', 'M.13 .93C.14 .83 .11 .76 .04 .70'), ('dot', '', '.34 .93'), ('j', 't', 'M.37 .93C.38 .83 .35 .76 .28 .70')],
 quotedblleft=[('dot', '', '.10 .78'), ('j', 't', 'M.07 .78C.06 .88 .09 .95 .16 1'), ('dot', '', '.34 .78'), ('j', 't', 'M.31 .78C.30 .88 .33 .95 .40 1')], hyphen=[('t', 't', 'M.05 .34L.38 .34')], endash=[('t', 't', 'M.04 .34L.58 .34')], emdash=[('t', 't', 'M.04 .34L.96 .34')],
 parenleft=[('t', 't', 'M.34 1.06C.06 .76 .06 .16 .34 -.16')], parenright=[('t', 't', 'M.05 1.06C.33 .76 .33 .16 .05 -.16')], slash=[('t', 't', 'M.48 1.04L.04 -.12')], plus=[('t', 't', 'M.06 .40L.62 .40'), ('t', 't', 'M.34 .68L.34 .12')], percent=[('c', '', 'M.20 .96C.09 .96 .04 .86 .04 .74C.04 .62 .09 .52 .20 .52C.31 .52 .36 .62 .36 .74C.36 .86 .31 .96 .20 .96'), ('t', 't', 'M.72 .96L.20 0'), ('c', '', 'M.72 .44C.61 .44 .56 .34 .56 .22C.56 .10 .61 0 .72 0C.83 0 .88 .10 .88 .22C.88 .34 .83 .44 .72 .44')],
 ampersand=[('s', 'j', 'M.84 0L.22 .66C.10 .80 .20 1 .37 1C.52 1 .60 .90 .58 .79C.55 .60 .06 .58 .06 .26C.06 .08 .20 0 .36 0C.58 0 .74 .20 .80 .46')], ellipsis=[('dot', '', '.10 .05'), ('dot', '', '.42 .05'), ('dot', '', '.74 .05')], asterisk=[('t', 't', 'M.22 1L.22 .62'), ('t', 't', 'M.05 .90L.39 .72'), ('t', 't', 'M.39 .90L.05 .72')], equal=[('t', 't', 'M.06 .52L.60 .52'), ('t', 't', 'M.06 .28L.60 .28')])
CODE = dict(zero='0', one='1', two='2', three='3', four='4', five='5', six='6', seven='7', eight='8', nine='9', period='.', comma=',', colon=':', semicolon=';', exclam='!', question='?', quotesingle="'", quotedbl='"', quoteright='\u2019', quoteleft='\u2018', quotedblright='\u201d', quotedblleft='\u201c', hyphen='-', endash='\u2013', emdash='\u2014', parenleft='(', parenright=')', slash='/', plus='+', percent='%', ampersand='&', ellipsis='\u2026', asterisk='*', equal='=')
# ---------------------------------------------------------------- the tools. nib: broad, thin, angle; ends: serif kind; flare; taper; slant; how wide; xh: small letters against capitals; poly: curves cut into facets; rough; round: swelling of the ink
D = dict(nib=(92, 46, 25), serif=None, ser=(60, .30), flare=0., taper=0., slant=0., wide=1., xh=480, cap=690, asc=735, desc=-205, poly=0, rough=0., rl=40., ink=6., sb=46, hole=0., bounce=0., strands=0, spur=0., alt=(), dot=1.12, wob=0., press=0., curs=0., worn=0., dry=0., pool=0., hair=0., splat=0., turns=1, caps=0, inline=0, stitch=0, over=0., gap=0, beak=0., ball=0.)
# serif (how far it stands out, how thick) - caps: the small letters are small capitals - inline: a groove down the middle - stitch: a seam - over: strokes run past one another - gap: the bridges of a branding iron - beak: hooks on E F L T - ball: drops of ink on free ends
F = [
 ('Saltwood', dict(caps=1, nib=(112, 84, 0), flare=.55, poly=3, ink=3, sb=42, rough=2., over=16, xh=520, alt=('A1', 'M1'))),
 ('Old Ink', dict(nib=(122, 30, 38), rough=2.6, ink=5, sb=36, xh=455, asc=770, alt=('e1', 'R1'))),
 ('Vellum Roman', dict(nib=(104, 34, 8), serif='wedge', ser=(62, .20), ink=6, sb=58, beak=1., ball=.5, xh=465, alt=('g2', 'R1'))),
 ('Stonecut', dict(caps=1, nib=(104, 34, 14), flare=.38, serif='thorn', ser=(44, .22), ink=2, sb=56, wide=1.06, xh=530, beak=.8, alt=('R1', 'M1'))),
 ('Quillwind', dict(nib=(112, 22, 44), slant=15, taper=.2, ink=3, sb=26, wide=.90, xh=430, asc=800, desc=-250, alt=('a1', 'R1', 'e1'))),
 ('Ember', dict(nib=(148, 116, 0), rough=7.5, rl=55, ink=18, sb=40, gap=26, xh=520, wide=1.08)),
 ('Driftwood', dict(caps=1, nib=(96, 86, 0), wob=13, rough=4.5, rl=26, poly=2, over=46, ink=2, sb=44, xh=540, bounce=9, alt=('A1',))),
 ('Tide', dict(nib=(76, 72, 0), ink=24, sb=56, xh=500, wide=1.14, ball=.62, alt=('a1', 'e1', 'R1'))),
 ('Leatherstamp', dict(nib=(150, 96, 0), serif='slab', ser=(46, .36), ink=10, stitch=1, sb=56, xh=520, wide=1.10, beak=.7)),
 ('Pathfinder', dict(nib=(74, 40, 30), slant=9, wide=.72, ink=8, sb=34, wob=5, taper=.3, xh=440, asc=810, desc=-240, alt=('a1', 'e1'), rough=1.5)),
 ('Helix', dict(caps=1, nib=(30, 26, 0), strands=1, ink=3, sb=58, wide=1.12, xh=540)),
 ('Old Press', dict(nib=(116, 42, 0), serif='slab', ser=(64, .28), ink=9, rough=4.6, rl=22, hole=.5, sb=60, xh=475, beak=1., ball=.72, alt=('g2',))),
 ('Shepherd', dict(nib=(120, 54, 55), taper=.72, wob=9, ink=10, sb=26, press=.34, alt=('a1', 'e1', 'R1'), bounce=16, xh=450, slant=4)),
 ('Thornwedge', dict(caps=1, nib=(118, 26, 0), serif='thorn', ser=(74, .36), ink=0, sb=64, xh=500, beak=1.3, wide=.94, alt=('A1',), spur=.5)),
 ('Warden', dict(nib=(138, 78, 10), flare=.24, poly=3, wide=.80, ink=2, sb=30, xh=520)),
 ('Lantern', dict(nib=(70, 24, 0), serif='hair', ser=(66, .16), xh=370, asc=830, cap=720, desc=-250, ink=2, sb=58, wide=.98, beak=.9, ball=.6, alt=('g2', 'R1'))),
 ('Rootbound', dict(nib=(96, 52, 20), spur=1.6, wob=8, rough=2.6, ink=5, flare=.30, sb=52, taper=.5, alt=('R1', 'A1', 'e1'))),
 ('Flint', dict(caps=1, nib=(92, 60, 0), poly=1, ink=0, flare=.35, sb=46, xh=560, wide=.92, over=10, alt=('A2',))),
 ('Journeyman', dict(caps=1, nib=(150, 104, 0), inline=20, flare=.16, ink=5, sb=46, xh=560, cap=740, wide=1.08, serif='foot', ser=(18, .2), alt=('M1',))),
 ('Skylark', dict(nib=(112, 50, 24), serif='ball', ser=(0., 1.), bounce=22, ink=12, sb=48, wide=1.04, xh=470, asc=780, ball=.66, alt=('a1', 'g2', 'R1', 'e1'))),
 # written with a feather: a goose quill cut broad, too much ink on it, on rough old skin
 ('Quill A', dict(nib=(164, 52, 30), poly=6, wide=.90, ink=2, sb=24, xh=520, asc=785, slant=10, curs=1., press=.16, rough=3.6, rl=26, worn=.8, alt=('a1', 'e1', 'R1', 'f1', 'v1'), dry=1., pool=.8, hair=.8, splat=1., turns=3)),
 ('Quill B', dict(nib=(184, 40, 33), poly=6, wide=.92, ink=2, sb=26, xh=520, asc=795, slant=11, curs=1.1, press=.24, rough=5., rl=30, worn=1.7, alt=('a1', 'e1', 'R1', 'f1', 'v1'), dry=2.6, pool=1.5, hair=1.7, splat=2.7, turns=3)),
 ('Quill C', dict(nib=(194, 52, 30), poly=5, wide=.94, ink=2, sb=24, xh=525, asc=795, slant=10, curs=1.1, press=.26, rough=6., rl=34, worn=2.4, alt=('a1', 'e1', 'R1', 'f1', 'v1'), dry=3.6, pool=1.9, hair=2.2, splat=2.4, turns=3)),
 ('Quill Text', dict(nib=(156, 54, 30), poly=6, wide=.90, ink=2, sb=29, xh=525, asc=785, slant=9, curs=1., press=.16, rough=4.6, rl=26, worn=1.2, alt=('a1', 'e1', 'R1', 'f1', 'v1'), dry=1.5, pool=1.2, hair=1.1, splat=.8, turns=3)),
 ('Quill Plate', dict(nib=(156, 54, 30), poly=6, wide=.90, ink=2, sb=29, xh=525, asc=785, slant=9, press=.16, alt=('R1',))), # cast in metal: the same hand, no ink
 # the chosen one, Warden, bolder, with a little of a running hand and the wear of years
 ('Warden A', dict(nib=(160, 86, 14), flare=.20, poly=4, wide=.86, ink=2, sb=26, xh=525, asc=765, slant=7, curs=.7, rough=3.4, rl=34, worn=.7, alt=('a1', 'e1', 'R1', 'f1'))),
 ('Warden B', dict(nib=(172, 92, 18), flare=.16, poly=5, wide=.90, ink=3, sb=22, xh=525, asc=775, slant=11, curs=1., rough=4., rl=30, worn=1., alt=('a1', 'e1', 'R1', 'f1', 'v1'))),
 ('Warden C', dict(nib=(166, 62, 28), flare=.10, poly=5, wide=.88, ink=2, sb=22, xh=515, asc=785, slant=9, curs=1.15, rough=3.4, rl=30, worn=.9, alt=('a1', 'e1', 'R1', 'f1', 'v1'))),
 ('Warden D', dict(nib=(178, 104, 10), flare=.26, poly=3, wide=.88, ink=2, sb=26, xh=530, asc=765, slant=6, curs=.5, rough=5.2, rl=40, worn=1.7, alt=('e1', 'R1')))]
ALT = dict(a1=dict(a=[('j', 'j', 'M.79 .72C.71 .92 .60 1 .45 1C.21 1 .08 .78 .08 .5C.08 .22 .21 0 .44 0C.58 0 .71 .09 .79 .30'), ('s', 's', 'M.79 1L.79 0')]),
 e1=dict(e=[('j', 't', 'M.10 .40L.84 .66C.80 .88 .67 1 .48 1C.24 1 .08 .78 .08 .5C.08 .2 .26 0 .50 0C.66 0 .78 .08 .84 .20')]),
 g2=dict(g=[('c', '', 'M.42 1C.22 1 .11 .88 .11 .69C.11 .50 .22 .38 .42 .38C.62 .38 .73 .50 .73 .69C.73 .88 .62 1 .42 1'), ('j', 'j', 'M.24 .44C.06 .34 .08 .15 .30 .13C.58 .11 .84 .10 .84 -.14C.84 -.36 .64 -.46 .42 -.46C.20 -.46 .04 -.38 .04 -.22C.04 -.08 .14 .02 .26 .13'), ('j', 't', 'M.62 .92C.70 .99 .78 1 .90 .98')]))
ALT.update(f1=dict(f=[('t', 't', 'M.74 1.40C.68 1.49 .60 1.5 .54 1.5C.38 1.5 .33 1.38 .32 1.2L.25 -.16C.23 -.38 .12 -.46 -.06 -.40'), ('t', 't', 'M.06 .97L.62 .97')]),
 v1=dict(v=[('t', 'j', 'M-.04 .90C.06 1.0 .16 1.0 .20 .86L.40 .01'), ('j', 't', 'M.40 .01C.62 .26 .78 .62 .74 1')], w=[('t', 'j', 'M-.04 .90C.06 1.0 .16 1.0 .20 .86L.36 .01'), ('j', 'j', 'M.36 .01L.66 .92'), ('j', 'j', 'M.66 .92L.84 .01'), ('j', 't', 'M.84 .01C1.06 .26 1.20 .62 1.16 1')],
  y=[('t', 'j', 'M-.02 .88C.08 1.0 .18 1.0 .19 .82L.20 .34C.20 .10 .30 0 .44 0C.58 0 .70 .10 .77 .30'), ('s', 't', 'M.80 1L.74 -.10C.71 -.34 .55 -.46 .34 -.46C.20 -.46 .10 -.41 .02 -.31')]))
def running(n, st, k): # the small letters of a running hand: a stroke that leads in, a foot that leads on to the next letter
    import re
    o = []
    for q, (a, b, p) in enumerate(st):
        m = re.search(r'L(-?[\d.]+) 0$', p)
        if m and b == 's' and n in 'adhiklmnu' and q == (1 if n == 'k' else len(st) - 1 if n != 'i' and n != 'd' else 0) + (1 if n == 'k' else 0) and n != 'k': x = float(m[1]); p = p[:m.start()] + f'L{x:.3f} .26C{x:.3f} .05 {x + .07 * k:.3f} -.02 {x + .25 * k:.3f} .13'; b = 't'
        m = re.match(r'M(-?[\d.]+) 1L', p)
        if m and a == 's' and n in 'ijmnpru': x = float(m[1]); o.append(('t', 'j', f'M{x - .20 * k:.3f} .80L{x:.3f} .97'))
        o.append((a, b, p))
    return o
ALTU = dict(A1=dict(A=[('s', 'j', 'M.02 0L.44 1'), ('j', 's', 'M.44 1L.86 0'), ('j', 'j', 'M.19 .42L.44 .22'), ('j', 'j', 'M.44 .22L.69 .42')]), A2=dict(A=[('s', 'j', 'M.02 0L.44 1'), ('j', 's', 'M.44 1L.86 0'), ('j', 'j', 'M.16 .30L.66 .48')]),
 M1=dict(M=[('s', 'j', 'M.02 0L.22 1'), ('j', 'j', 'M.22 1L.60 .18'), ('j', 'j', 'M.60 .18L.98 1'), ('j', 's', 'M.98 1L1.18 0')]),
 R1=dict(R=[('s', 's', 'M.11 1L.11 0'), ('j', 'j', 'M.11 .985L.38 .985C.61 .985 .69 .87 .69 .735C.69 .59 .59 .485 .38 .485L.11 .485'), ('j', 't', 'M.40 .485C.56 .30 .70 .02 1.06 -.10')],
  K=[('s', 's', 'M.11 1L.11 0'), ('s', 'j', 'M.74 1L.12 .42'), ('j', 't', 'M.33 .61C.52 .36 .68 .02 1.04 -.10')]))
def path(p, n=18):
    import re
    t = re.findall(r'[MLC]|-?\d*\.?\d+', p); P = []; i = 0; c = None; kinds = []
    while i < len(t):
        k = t[i]; i += 1
        if k == 'M': c = np.array([float(t[i]), float(t[i + 1])]); i += 2; P.append(c)
        elif k == 'L': e = np.array([float(t[i]), float(t[i + 1])]); i += 2; m = max(2, int(np.hypot(*(e - c)) * 16)); P += [c + (e - c) * u for u in np.linspace(0, 1, m + 1)[1:]]; c = e
        else:
            a, b, e = [np.array([float(t[i + 2 * q]), float(t[i + 2 * q + 1])]) for q in range(3)]; i += 6; P += [(1 - u) ** 3 * c + 3 * (1 - u) ** 2 * u * a + 3 * (1 - u) * u * u * b + u ** 3 * e for u in np.linspace(0, 1, n + 1)[1:]]; c = e
    return np.array(P)
def facet(P, p, k): # curves become straight cuts of a knife
    import re
    t = re.findall(r'([MLC])([^MLC]*)', p); out = []; c = None
    for a, b in t:
        v = [float(x) for x in re.findall(r'-?\d*\.?\d+', b)]
        if a in 'ML': c = np.array(v); out.append(c)
        else:
            A, B, E = np.array(v[:2]), np.array(v[2:4]), np.array(v[4:]); out += [(1 - u) ** 3 * c + 3 * (1 - u) ** 2 * u * A + 3 * (1 - u) * u * u * B + u ** 3 * E for u in np.linspace(0, 1, k + 1)[1:]]; c = E
    o = [out[0]]
    for a, b in zip(out, out[1:]): m = max(2, int(np.hypot(*(b - a)) * 14)); o += [a + (b - a) * u for u in np.linspace(0, 1, m + 1)[1:]]
    return np.array(o)
def nz(rn, n, l): # smooth noise round a closed line
    k = max(3, int(n / l)); v = rn.normal(size=k); x = np.arange(n) / n * k; i = x.astype(int) % k; f = x % 1; f = f * f * (3 - 2 * f); return v[i] * (1 - f) + v[(i + 1) % k] * f
def nib(w, t, a, sq=False):
    if sq: q = np.array([[-w, -t], [w, -t], [w, t], [-w, t]]) * .5
    else: u = np.linspace(0, 2 * np.pi, 17)[:-1]; q = np.c_[np.sign(np.cos(u)) * np.abs(np.cos(u)) ** .55 * w, np.sign(np.sin(u)) * np.abs(np.sin(u)) ** .55 * t] * .5
    c, s = np.cos(np.radians(a)), np.sin(np.radians(a)); return q @ np.array([[c, s], [-s, c]])
def sweep(P, S, o, rn):
    from shapely import MultiPoint
    N = [nib(o['nib'][0] * s, o['nib'][1] * s, o['nib'][2], o['poly'] > 0) for s in S]; g = []
    for i in range(len(P) - 1): g.append(MultiPoint(np.vstack([N[i] + P[i], N[i + 1] + P[i + 1]])).convex_hull)
    return unary_union(g)
def glyph(name, st, o, cap, rn, small=False):
    H = (o['xh'] if small else o['cap']) if cap else o['xh']; W = (H * .94 if cap else o['xh'] * 1.06) * o['wide']; G = []; cut = []; wet = []; th = o['nib'][0]
    def Y(y): y = np.asarray(y, float); return y * H if cap else np.where(y > 1, o['xh'] + (y - 1) / .5 * (o['asc'] - o['xh']), np.where(y < 0, y / .46 * -o['desc'], y * o['xh']))
    lo, hi = o['nib'][1] * .5, H - o['nib'][1] * .5
    if o['curs'] and not cap and name in LOW: st = running(name, st, o['curs'])
    for a, b, p in st:
        if a == 'dot': x, y = [float(v) for v in p.split()]; r = th * .5 * o['dot']; c = np.array([x * W, max(float(Y(y)), r * .92)]); G.append(Polygon(nib(2 * r, 2 * r * (.86 if o['poly'] else 1), 45 if o['poly'] else o['nib'][2], o['poly'] > 0) + c)); continue
        P = facet(None, p, o['poly']) if o['poly'] else path(p); P = np.c_[P[:, 0] * W, Y(P[:, 1])]; P[:, 1] = np.where((P[:, 1] >= -1) & (P[:, 1] < lo), np.maximum(P[:, 1], lo * .96 if b != 's' or True else 0), P[:, 1]); top = H if cap else None
        if cap: P[:, 1] = np.minimum(P[:, 1], hi + 2)
        else: P[:, 1] = np.where((P[:, 1] > hi) & (P[:, 1] < o['xh'] + 2), hi, P[:, 1])
        P = P[np.r_[True, np.hypot(*np.diff(P, axis=0).T) > .5]]
        if o['over'] and a != 'c':
            ex = lambda A, B, k: A + (A - B) / max(np.hypot(*(A - B)), 1e-6) * o['over'] * rn.uniform(.5, 1.1) * k
            if 1 or a != 's': P = np.vstack([ex(P[0], P[1], .35 if a == 's' else 1.), P])
            P = np.vstack([P, ex(P[-1], P[-2], .35 if b == 's' else 1.)])
        d = np.r_[0, np.cumsum(np.hypot(*np.diff(P, axis=0).T))]; L = d[-1]; u = d / L; S = np.ones(len(P)); q = th * 1.1
        if o['wob']: n = np.c_[-np.gradient(P[:, 1]), np.gradient(P[:, 0])]; n /= np.maximum(np.hypot(*n.T)[:, None], 1e-6); f = rn.uniform(.8, 1.6); P = P + n * (np.sin(u * 6.28 * f + rn.random() * 6.28) * o['wob'] * np.minimum(1, np.minimum(d, L - d) / 60 + .2))[:, None]
        if o['press']: S *= 1 + o['press'] * np.sin(u * 3.14 * rn.uniform(.8, 1.2) + rn.uniform(-.4, .4)) - o['press'] * .4
        for e, k in ((d, a), (L - d, b)):
            if o['flare'] and k in ('s', 't'): S *= 1 + o['flare'] * np.exp(-(e / (q * .9)) ** 2) * (1 if k == 's' else .8)
            if o['taper'] and k == 't': S *= 1 - o['taper'] * np.exp(-(e / (q * .8)) ** 1.5)
            if k == 'drop': S *= 1 - .45 * (1 - e / L)
        if b == 't' and a == 'drop': S = np.linspace(1.12, .55, len(P))
        if o['strands']: # two threads that turn round each other, with rungs
            n = np.c_[-np.gradient(P[:, 1]), np.gradient(P[:, 0])]; n /= np.maximum(np.hypot(*n.T)[:, None], 1e-6); m = max(14, int(L / 6)); k = np.interp(np.linspace(0, L, m), d, np.arange(len(d))); f = lambda A: np.c_[np.interp(k, np.arange(len(d)), A[:, 0]), np.interp(k, np.arange(len(d)), A[:, 1])]; Q, n = f(P), f(n); tw = max(1, round(L / 185)); w = np.sin(np.linspace(0, np.pi * 2 * tw, m) + (np.pi / 2 if a != 'c' else 0)); R = 40.
            for s in (1, -1): X = Q + n * (w * R * s)[:, None]; G.append(sweep(X, np.ones(m), o, rn))
            for i in range(0, m, max(2, int(m / (tw * 8)))):
                if abs(w[i]) > .45: G.append(LineString([Q[i] + n[i] * w[i] * R, Q[i] - n[i] * w[i] * R]).buffer(7))
            continue
        if o['dry'] and L > th * .8: # the ink runs out: the feather leaves streaks that run with the stroke, most of them towards its end
            ax = np.array([np.cos(np.radians(o['nib'][2])), np.sin(np.radians(o['nib'][2]))]) * o['nib'][0]
            for _ in range(rn.poisson(o['dry'] * (1.2 + L / 210))):
                u0 = np.clip(rn.beta(2.6, 1.3), .05, .95) * L; ln = rn.uniform(.25, 1.) * min(L * .5, 190); z = np.linspace(max(0, u0 - ln * .6), min(L, u0 + ln * .4), 9); off = ax * rn.uniform(-.40, .40); M = np.c_[np.interp(z, d, P[:, 0]), np.interp(z, d, P[:, 1])] + off; v = np.gradient(M, axis=0); v /= np.maximum(np.hypot(*v.T)[:, None], 1e-6); w_ = np.sin(np.linspace(0, np.pi, 9)) ** .7 * rn.uniform(1.6, 5.2) * rn.uniform(.6, 1.3, 9); n_ = np.c_[-v[:, 1], v[:, 0]] * w_[:, None]; q = Polygon(np.vstack([M + n_, (M - n_)[::-1]])).buffer(0); cut.append(q)
        if o['pool']: # where the feather is set down and lifted the ink stands in a pool
            for e, k, c in ((P[0], a, .30), (P[-1], b, .42)):
                if k in ('s', 't') and rn.random() < c * o['pool']: an = np.linspace(0, 6.283, 15)[:-1]; r = th * rn.uniform(.40, .58) * (1 + .16 * nz(rn, 14, 3)); G.append(Polygon(np.c_[np.cos(an), np.sin(an)] * r[:, None] + e + rn.normal(0, 6, 2)).buffer(0))
        G.append(sweep(P, S, o, rn)); sv = o['serif']; at = lambda q: np.array([np.interp(q, d, P[:, 0]), np.interp(q, d, P[:, 1])]); t0 = .0 if a == 'c' else th * .5
        if o['inline'] and L > th * 1.3: cut.append(LineString([at(q) for q in np.linspace(t0, L - t0, max(3, int(L / 12)))]).buffer(o['inline'] * .5, 4))
        if o['stitch'] and L > th: n_ = max(1, int((L - 2 * t0) / 52)); cut += [LineString([at(q), at(q + 28)]).buffer(7.5, 3) for q in t0 + (np.arange(n_) + .5) * (L - 2 * t0) / n_ - 14]
        for k, e, nx, back in ((a, P[0], at(min(L, th * .9)), 0), (b, P[-1], at(max(0, L - th * .9)), 1)):
            v = (e - nx) / max(np.hypot(*(e - nx)), 1e-6)
            if k == 's' and sv:
                dy = 1 if v[1] > 0 else -1; hw = th * .5 * S[-1 if back else 0]; w, h = hw + o['ser'][0], o['ser'][1] * th; y0 = e[1] + dy * o['nib'][1] * .5; sl = np.clip(v[0] / max(abs(v[1]), .3), -1, 1); x = e[0] + sl * o['nib'][1] * .4; head = dy > 0 and not cap; X = lambda z: x - sl * z # the middle of the stroke a little way in
                if sv == 'slab': G.append(box(x - w, min(y0, y0 - dy * h), x + (w if not head else hw * .9), max(y0, y0 - dy * h)))
                elif sv == 'hair': G.append(Polygon([(x - w, y0), (x + w, y0), (x + w, y0 - dy * 15), (X(h * 3) + hw * .9, y0 - dy * h * 3), (X(h * 3) - hw * .9, y0 - dy * h * 3), (x - w, y0 - dy * 15)]) if not head else Polygon([(x - w, y0 - 46), (x + hw * .9, y0 + 14), (x + hw * .9, y0 - 110), (x - hw * .5, y0 - 78), (x - w, y0 - 62)]))
                elif sv == 'wedge': G.append(Polygon([(x - w, y0), (x + w, y0), (x + w, y0 - dy * h * .7), (x + (w + hw) * .5, y0 - dy * h * 1.25), (X(h * 3.6) + hw * .9, y0 - dy * h * 3.6), (X(h * 3.6) - hw * .9, y0 - dy * h * 3.6), (x - (w + hw) * .5, y0 - dy * h * 1.25), (x - w, y0 - dy * h * .7)]) if not head else Polygon([(x - w, y0 - 52), (x - hw * .2, y0 - 8), (x + hw * .95, y0 + 22), (x + hw * .95, y0 - 130), (x - hw * .6, y0 - 104), (x - w, y0 - 74)]))
                elif sv == 'thorn': G.append(Polygon([(x - w, y0 + dy * 7), (x, y0 - dy * h * .22), (x + w, y0 + dy * 7), (x + hw * 1.15, y0 - dy * h * 1.1), (X(h * 3.2) + hw * .9, y0 - dy * h * 3.2), (X(h * 3.2) - hw * .9, y0 - dy * h * 3.2), (x - hw * 1.15, y0 - dy * h * 1.1)]))
                elif sv == 'foot' and dy < 0: G.append(Polygon([(x - hw, y0), (x + w, y0), (x + w + 10, y0 + h * .9), (X(h * 2.6) + hw * .9, y0 + h * 2.6), (X(h * 2.6) - hw * .9, y0 + h * 2.6)]))
                elif sv == 'foot': G.append(Polygon([(x - w - 8, y0 - h * .9), (x - hw * .6, y0), (x + hw, y0), (X(h * 2.8) + hw * .9, y0 - h * 2.8), (X(h * 2.8) - hw * .9, y0 - h * 2.8)]))
                elif sv == 'ball': G.append(Point(x, e[1] - dy * th * .08).buffer(th * .62))
            if k == 't' and a != 'drop' and name.isalpha() and len(name) == 1:
                flat = abs(v[1]) < .12 and abs(at(L * .5)[1] - e[1]) < 3
                if o['beak'] and flat and L > 120: # hooks on the arms of E F L T Z
                    z = o['beak'] * th * .62; m = e[1]; up = z if m < H * .3 or abs(m - H * .5) < H * .12 else 0; dn = z if m > H * .7 or abs(m - H * .5) < H * .12 else 0; up, dn = (up * .6, dn * .6) if up and dn else (up, dn); hb = o['nib'][1] * .5; q = v[0]; G.append(Polygon([(e[0] - q * th * .62, m - hb * .9), (e[0] + q * 6, m - hb - dn), (e[0] + q * 22, m - hb - dn), (e[0] + q * 22 if not dn else e[0] + q * 10, m + hb + up), (e[0] + q * 6, m + hb + up), (e[0] - q * th * .62, m + hb * .9)]).convex_hull if not (up and dn) else Polygon([(e[0] - q * th * .5, m), (e[0] + q * 6, m - hb - dn), (e[0] + q * 18, m - hb - dn), (e[0] + q * 18, m + hb + up), (e[0] + q * 6, m + hb + up)]))
                elif o['ball'] and not flat and name in 'acfrgjysCSGJ' : G.append(Point(*(e - v * th * .10)).buffer(th * o['ball']))
            if o['spur'] and k in ('s', 't') and rn.random() < min(.9, o['spur']): # a small shoot where a branch was
                c = rn.choice([-1, 1]); n = np.array([-v[1], v[0]]) * c; r = e + v * 2; G.append(Polygon([r + n * th * .1 - v * th * .5, r + n * th * (.45 + .3 * o['spur']) + v * th * .34, r - n * th * .2 + v * th * .12]))
    g = unary_union(G)
    if o['ink']: r = o['ink']; g = g.buffer(r, 6).buffer(-2 * r, 6).buffer(r, 6) if not o['poly'] else g.buffer(-r, join_style=2).buffer(r, join_style=2)
    if o['rough'] or o['hole']:
        ps = []
        for q in (g.geoms if isinstance(g, MultiPolygon) else [g]):
            rings = []
            for R in [q.exterior, *q.interiors]:
                m = max(12, int(R.length / 9)); X = np.array([R.interpolate(i / m, normalized=True).coords[0] for i in range(m)]); t = np.roll(X, -1, 0) - np.roll(X, 1, 0); t /= np.maximum(np.hypot(*t.T)[:, None], 1e-6); k = nz(rn, m, o['rl'] / 9) * .7 + nz(rn, m, o['rl'] / 27) * .45; rings.append(X + np.c_[t[:, 1], -t[:, 0]] * (k * o['rough'])[:, None])
            ps.append(Polygon(rings[0], rings[1:]).buffer(0))
        g = unary_union(ps)
        if o['hole']:
            x0, y0, x1, y1 = g.bounds; h = [Point(rn.uniform(x0, x1), rn.uniform(y0, y1)).buffer(rn.uniform(3, 9) * o['hole'], 3) for _ in range(int((x1 - x0) * (y1 - y0) / 5200 * o['hole'] + 1))]; g = g.difference(unary_union(h))
    if cut: g = g.difference(unary_union(cut))
    if o['gap'] and name.isalpha() and name in 'abdegopqcOQDCGBPRS': x0, y0, x1, y1 = g.bounds; x = {'a': .52, 'b': .58, 'p': .58, 'd': .42, 'q': .42, 'g': .42, 'D': .52, 'B': .5, 'P': .52, 'R': .5}.get(name, .5) * (x1 - x0) + x0; g = g.difference(box(x - o['gap'] * .5, y0 - 9, x + o['gap'] * .5, y1 + 9))
    if o['hair']: # the skin drinks: fine threads of ink creep out of the edge, in patches
        H_ = []
        for q in (g.geoms if isinstance(g, MultiPolygon) else [g]):
            R_ = q.exterior; m = int(R_.length / 7); f = nz(rn, max(m, 8), 9)
            for i in range(m):
                if f[i] < .55 or rn.random() > .5 * o['hair']: continue
                a = np.array(R_.interpolate(i / m, normalized=True).coords[0]); b = np.array(R_.interpolate((i + .4) / m, normalized=True).coords[0]); t = (b - a) / max(np.hypot(*(b - a)), 1e-6); n = np.array([t[1], -t[0]]); n = n if not q.contains(Point(a + n * 2)) else -n; l = rn.exponential(9) + 4; k = rn.uniform(1.8, 4.2); H_.append(Polygon([a - t * k - n * 4, a + n * min(l, 34) + t * rn.normal(0, 4), a + t * k - n * 4]).buffer(0))
        g = unary_union([g, *H_])
    if o['splat'] and name != 'quotesingle': # and it spatters
        x0, y0, x1, y1 = g.bounds; k = o['splat'] * (.35 if name in PUN else 1.)
        def drop(c, r, away=None):
            an = np.linspace(0, 6.283, 13)[:-1]; z = np.c_[np.cos(an), np.sin(an)] * (r * (1 + .20 * nz(rn, 12, 2.5)))[:, None]
            if away is not None and rn.random() < .5: v = away / max(np.hypot(*away), 1e-6); z += v * np.maximum(z @ v, 0)[:, None] * rn.uniform(.4, 1.8)
            return Polygon(z + c).buffer(0)
        for _ in range(rn.poisson(.55 * k)): # a flick of the feather: one big drop, a shower of little ones beyond it
            q = max(g.geoms, key=lambda e: e.area) if isinstance(g, MultiPolygon) else g; a = np.array(q.exterior.interpolate(rn.random(), normalized=True).coords[0]); c = np.array([(x0 + x1) * .5, (y0 + y1) * .5]); v = a - c; v = v / max(np.hypot(*v), 1e-6); R_ = (rn.uniform(17, 38) + 30 * (rn.random() < .3)) * min(1., .55 + .35 * o['splat'])
            if rn.random() < .75: # a blot: it burst when it fell, and its rim ran out in tongues
                c_ = a + v * rn.uniform(R_ * .2, R_ * 2.3); an = np.linspace(0, 6.283, 29)[:-1]; z = np.c_[np.cos(an), np.sin(an)] * (R_ * (1 + .10 * nz(rn, 28, 3)))[:, None]; B_ = [Polygon(z + c_).buffer(0)]
                for _ in range(rn.integers(4, 10)): t = rn.uniform(0, 6.283); e = np.array([np.cos(t), np.sin(t)]); f = np.array([-e[1], e[0]]); l = R_ * (1.15 + rn.exponential(.38)); k_ = R_ * rn.uniform(.07, .17); B_ += [Polygon([c_ + f * k_ * 2.2, c_ + e * l + f * k_ * .5, c_ + e * l - f * k_ * .5, c_ - f * k_ * 2.2]).buffer(0), Point(*(c_ + e * l)).buffer(k_ * rn.uniform(.9, 1.7), 4)]
                wet.append(unary_union(B_))
            for _ in range(rn.poisson(4.5)): l = rn.exponential(62) + R_ * 1.1; t = rn.normal(0, .55); cs, sn = np.cos(t), np.sin(t); w_ = np.array([v[0] * cs - v[1] * sn, v[0] * sn + v[1] * cs]); wet.append(drop(a + w_ * l, (rn.uniform(3., 7.) + rn.exponential(3.5)) * np.exp(-l / 260), w_))
        for _ in range(rn.poisson(1.3 * k)): wet.append(drop(rn.uniform([x0 - 20, y0 - 30], [x1 + 20, y1 + 30]), rn.uniform(2.2, 5.) + rn.exponential(2.5)))
    if o['worn']: # where hands, rain and years have rubbed: bites at the edges, scratches with the grain, flakes gone
        x0, y0, x1, y1 = g.bounds; k = o['worn']; w = []; ar = g.area / 9000
        def blob(c, r, el=1.): a = np.linspace(0, 6.283, 12)[:-1]; z = np.c_[np.cos(a) * el, np.sin(a)] * (r * rn.uniform(.55, 1.25, 11))[:, None]; t = rn.uniform(0, 3.14) if el == 1 else rn.normal(.9, .25); cs, sn = np.cos(t), np.sin(t); return Polygon(z @ np.array([[cs, sn], [-sn, cs]]) + c).buffer(0)
        for q in (g.geoms if isinstance(g, MultiPolygon) else [g]):
            for _ in range(rn.poisson(q.exterior.length / 330 * k)): w.append(blob(np.array(q.exterior.interpolate(rn.random(), normalized=True).coords[0]), rn.uniform(4, 10)))
        for _ in range(rn.poisson(ar * .55 * k)): w.append(blob(rn.uniform([x0, y0], [x1, y1]), rn.uniform(2.2, 5.5)))
        for _ in range(rn.poisson(ar * .30 * k)): w.append(blob(rn.uniform([x0, y0], [x1, y1]), rn.uniform(1.8, 3.4), rn.uniform(5, 13)))
        g = g.difference(unary_union(w))
    if o['slant']: g = affinity.skew(g, xs=o['slant'], origin=(0, 0))
    if o['bounce'] and name.isalpha() and len(name) == 1: g = affinity.rotate(affinity.translate(g, 0, rn.uniform(-1, 1) * o['bounce']), rn.uniform(-.14, .14) * o['bounce'], origin='centroid')
    g = g.buffer(0)
    if isinstance(g, MultiPolygon): m = max(q.area for q in g.geoms); g = MultiPolygon([q for q in g.geoms if q.area > min(m * .02, 900)]) # no crumbs
    if wet: return g.simplify(.7), affinity.skew(unary_union(wet), xs=o['slant'], origin=(0, 0))
    return g.simplify(.7), None
def side(g, left, ys): # how far the letter stands back from its edge, at every height
    x0, _, x1, _ = g.bounds; o = []
    for y in ys: c = g.intersection(LineString([(x0 - 9, y), (x1 + 9, y)])); o.append(120. if c.is_empty else min(120., (c.bounds[0] - x0) if left else (x1 - c.bounds[2])))
    return np.array(o)
def make(i, out):
    nm, k = F[i]; o = dict(D, **k); rn = np.random.default_rng(100 + i); S = {}; W = {}; low = dict(LOW); up = dict(UP); [low.update(ALT[a]) if a in ALT else up.update(ALTU[a]) for a in o['alt']]
    for d, cap in ((low, False), (up, True), (PUN, True)):
        for n, st in d.items(): 
            for k in range(o['turns'] if d is not PUN else 1): q = n + ('' if not k else '.' + 'xyz'[k]); S[q], W[q] = glyph(n.upper(), up[n.upper()], o, True, rn, True) if o['caps'] and d is low else glyph(n, st, o, cap, rn)
    ys = np.linspace(20, o['xh'] - 20, 9); names = ['.notdef', 'space'] + list(S); adv = {'.notdef': (400, 0), 'space': (int(215 * o['wide'] + 20), 0)}; GL = {}; prof = {}
    pen = TTGlyphPen(None); GL['.notdef'] = pen.glyph(); GL['space'] = TTGlyphPen(None).glyph()
    for N, g in S.items():
        n = N.split('.')[0]; L, R = side(g, True, ys), side(g, False, ys); l = o['sb'] - np.minimum(L, 90).mean() * .55 + 8; r = o['sb'] - np.minimum(R, 90).mean() * .55 + 8; x0, _, x1, _ = g.bounds
        if n in PUN: l = r = o['sb'] * .7
        if o['curs'] and n in 'fjgy': l = o['sb'] * .9 - np.minimum(L, 200).mean() * .88
        if o['curs'] and n in 'KRQ': r = o['sb'] * .6 - np.minimum(R, 200).mean() * .42
        if o['curs'] and n == 'f': r += 14
        if o['curs'] and n.isupper() and len(n) == 1: l += 8; r += 8
        g = affinity.translate(g, l - x0, 0); wt = W[N]; g = g if wt is None else unary_union([g, affinity.translate(wt, l - x0, 0)]); w = int(round(x1 - x0 + l + r)); pen = TTGlyphPen(None); prof.setdefault(n, (L + l, R + r))
        for q in (g.geoms if isinstance(g, MultiPolygon) else [g]):
            if q.area < 9: continue
            for R_, cw in ((q.exterior, True), *((h, False) for h in q.interiors)):
                c = np.round(np.array(R_.coords)[:-1]).astype(int); c = c[np.r_[True, (np.diff(c, axis=0) != 0).any(1)]]
                if len(c) < 3: continue
                ar = (c[:, 0] * np.roll(c[:, 1], -1) - np.roll(c[:, 0], -1) * c[:, 1]).sum(); c = c[::-1] if (ar > 0) == cw else c; pen.moveTo(tuple(map(int, c[0]))); [pen.lineTo(tuple(map(int, v))) for v in c[1:]]; pen.closePath()
        GL[N] = pen.glyph(); x = GL[N]; x.recalcBounds(None); adv[N] = (w, x.xMin if x.numberOfContours else 0)
    fam = 'GR ' + nm; fb = FontBuilder(1000, isTTF=True); fb.setupGlyphOrder(names); cm = {32: 'space', 160: 'space'}; cm.update({ord(CODE.get(n, n)): n for n in S if '.' not in n}); fb.setupCharacterMap(cm); fb.setupGlyf(GL); fb.setupHorizontalMetrics(adv); fb.setupHorizontalHeader(ascent=900, descent=-260); fb.setupNameTable(dict(familyName=fam, styleName='Regular', uniqueFontIdentifier=fam, fullName=fam, psName=fam.replace(' ', ''), version='1.0', copyright="Drawn for God's Rhythm (tools/fontsmith.py)")); fb.setupOS2(sTypoAscender=900, sTypoDescender=-260, usWinAscent=940, usWinDescent=300, sxHeight=o['xh'], sCapHeight=o['cap']); fb.setupPost()
    # pairs that would stand too far apart are drawn together
    fea = []
    B = [n for n in S if '.' not in n]; v = lambda n: '[' + ' '.join([n] + [n + '.' + z for z in 'yz' if n + '.' + z in S]) + ']'
    for a in B:
        if a in PUN and a not in ('quoteright', 'quotesingle', 'hyphen'): continue
        for b in B:
            if b in PUN and b not in ('period', 'comma', 'quoteright'): continue
            if not (a in 'AFLPTVWYKRfrvwykt' or b in 'ATVWYvwyj' or b in ('period', 'comma', 'quoteright')): continue
            gap = prof[a][1] + prof[b][0]; k = -np.clip((np.sort(gap)[:3].mean() * .5 + gap.mean() * .5) - 2.15 * o['sb'] - 14, 0, 105)
            if b in ('period', 'comma'): k = -np.clip(prof[a][1][:3].mean() - o['sb'] * 1.1, 0, 110)
            if k < -7: fea.append(f'enum pos {v(a)} {v(b)} {int(k)};')
    from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
    A = [n for n in B if n + '.y' in S]; turn = '' if o['turns'] < 3 else '@A = [' + ' '.join(A) + '];\n@B = [' + ' '.join(n + '.y' for n in A) + '];\n@C = [' + ' '.join(n + '.z' for n in A) + '];\n@G = [space ' + ' '.join(n for n in B if n not in A) + '];\nfeature calt {\nsub @A @A\' by @B;\nsub @B @A\' by @C;\nsub @B @G @A\' by @C;\nsub @A @G @A\' by @B;\n} calt;\n' # three hands take turns, so no two letters beside each other are the same
    addOpenTypeFeaturesFromString(fb.font, turn + 'feature kern {\n' + '\n'.join(fea) + '\n} kern;')
    f = f"{out}/{i + 1:02d}_{nm.replace(' ', '')}.ttf"; fb.save(f); print(i + 1, nm, os.path.getsize(f) // 1024, 'KB', len(fea), 'pairs')
if __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True); from concurrent.futures import ProcessPoolExecutor; L = [int(x) - 1 for x in sys.argv[2:]] or range(len(F))
    with ProcessPoolExecutor(4) as ex: [r.result() for r in [ex.submit(make, i, sys.argv[1]) for i in L]]
