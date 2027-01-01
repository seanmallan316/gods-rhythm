#!/usr/bin/env python3
"""Loose ink: six splashes as they fall from an overfull feather, for the headings of the book and the scrolls. inkblots.py <out.webp>  (3 x 2 tiles of 320, white with the ink in the alpha)"""
import sys, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as gf
rn = np.random.default_rng(11); T = 320; Q = 2; N = T * Q; out = np.zeros((2 * N, 3 * N)); Y, X = np.mgrid[:N, :N].astype(float)
def noise(s): a = gf(rn.normal(size=(N, N)), s * Q, mode='wrap'); return a / a.std()
for k in range(6):
    f = np.full((N, N), 1e3); c = np.array([.5, .5]) * N + rn.normal(0, 10 * Q, 2); R = [46, 30, 54, 24, 38, 60][k] * Q; dir_ = rn.uniform(0, 6.28); wx, wy = noise(9) * 2.2 * Q, noise(9) * 2.2 * Q; x, y = X + wx, Y + wy
    def blob(px, py, r): global f; f = np.minimum(f, np.hypot(x - px, y - py) - r)
    def tongue(a, l, w): # runs out thin and ends in a bead
        global f; e = np.array([np.cos(a), np.sin(a)]); u = np.clip(((x - c[0]) * e[0] + (y - c[1]) * e[1]) / l, 0, 1); d = np.hypot(x - c[0] - e[0] * u * l, y - c[1] - e[1] * u * l); f = np.minimum(f, d - w * (1 - u) ** 1.5 * 2.6 - w * .42); blob(c[0] + e[0] * l, c[1] + e[1] * l, w * rn.uniform(.8, 1.7))
    th = np.arctan2(y - c[1], x - c[0]); f = np.hypot(x - c[0], y - c[1]) - R * (1 + .10 * np.sin(3 * th + k) + .07 * np.sin(5 * th + 2 * k))
    for _ in range(rn.integers(11, 20)): a = dir_ + rn.normal(0, 1.5); tongue(a, R * (1.12 + rn.exponential(.42)), R * rn.uniform(.03, .10))
    for _ in range(rn.integers(40, 80)): a = dir_ + rn.normal(0, .9) + (np.pi if rn.random() < .15 else 0); l = R * (1.25 + rn.exponential(.75)); r = (rn.exponential(2.1) + .9) * Q * (1.6 if rn.random() < .1 else 1); px, py = c[0] + np.cos(a) * l, c[1] + np.sin(a) * l; (20 * Q < px < N - 20 * Q and 20 * Q < py < N - 20 * Q) and blob(px, py, r)
    a = np.clip(.5 - (f + noise(1.6) * .8 * Q) / (1.6 * Q), 0, 1); rim = np.exp(-((f + 3.5 * Q) / (3.2 * Q)) ** 2); body = .945 + .055 * rim + .020 * noise(14) + .012 * noise(3); a = a * np.clip(body, .85, 1); a = np.maximum(a, np.exp(-np.maximum(f, 0) / (5 * Q)) * .13 * (f > 0)) # darker rim where it dried, a faint stain round it
    e = np.minimum.reduce([X, Y, N - 1 - X, N - 1 - Y]) / (14 * Q); out[(k // 3) * N:(k // 3 + 1) * N, (k % 3) * N:(k % 3 + 1) * N] = a * np.clip(e, 0, 1)
A = Image.fromarray((out * 255).astype(np.uint8)).resize((3 * T, 2 * T), Image.LANCZOS); W = Image.new('RGBA', A.size, (255, 255, 255, 0)); W.putalpha(A); W.save(sys.argv[1], quality=90, exact=True)
