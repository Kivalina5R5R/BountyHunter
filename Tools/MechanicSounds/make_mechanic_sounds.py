"""Synthesises the sounds of the stages' and the vault's mechanics into Assets/Audio/Mechanics (44.1 kHz,
16-bit mono WAV). Built from the same parts as the gameplay and boss sounds (it borrows their
functions), so they belong to the same soft, playful cartoon-cop set: round, low-passed, nothing shrill.

The stun gun (stages 2 and 3):
- SFX_Stun_Pickup       a bolt picked up: two springy plucks up over a tiny, muffled crackle
- SFX_Stun_Lock         the lock-on ring filling (1 s, played in step with it): soft pulses quickening
- SFX_Stun_Fire         the ball of electricity let go: a "pwoomp" and a wobbling zip away
- SFX_Stun_Hit          a thief stunned: a padded zap, then dizzy notes circling
- SFX_Stun_Hit_Npc      a passer-by in the way hit instead: a smaller zap and a glum two-note "uh-oh"
- SFX_Stun_Snatched     a thief stealing the bolt: a quick swipe and a sneaky little snicker

The vault (boss phase 1; its catch, smoke and arrival reuse the chase's sounds):
- SFX_Vault_Alarm       the boss touching a laser: two round "bwee-ooh" swings, no piercing bell
- SFX_Vault_Steal       the steal ring filling (4 s, played in step with it): a heartbeat and a rising hum
- SFX_Vault_Stolen      the diamond stolen: a swipe and a muted trombone's "wah, wah, wah, waaah"
- SFX_Vault_Secured     the diamond kept safe: a vault door thunk and a warm run up

Boxes on the floor:
- SFX_Box_Hold          a player standing on the mystery or tape box (1.5 s, in step): rattle and rising notes

The market:
- SFX_Wheel_Spin        the lucky wheel turning on the wall (2.5 s): wooden ticks slowing as it does
- SFX_Wheel_Land        the wheel stopping on its result: a thump and a small fanfare
- SFX_Cars_Move         the police cars driving over (1.4 s): an engine puttering, a soft siren, parked
- SFX_Cuffs_Shake       a cuffed thief's last 3 s: the handcuffs rattling faster and faster
- SFX_Cuffs_Break       the thief breaking free: the chain popping and a spring away
- SFX_Cuffs_Steal       another player taking a thief over: a swish past and one quick clack
- SFX_Deliver           a thief put in the police car: the door shut, the car rocking
- SFX_Deliver_Double    two at once: the door twice and a run of notes

The park:
- SFX_Tape_Seal         hiding spots taped off: the tape pulled in one long "shhhrrrp" and smoothed down

The wall:
- SFX_Poster_Stamp      CAUGHT slammed on a poster: a heavy "DOOMP" the board answers
- SFX_Poster_Tear       the poster coming down: its pin popping out, the sheet sailing down
- SFX_Board_Cuff        the boss board's next handcuffs snapping shut: a clack and a ringing note
- SFX_Star_Fly          the sheriff star leaving for the new leader (0.7 s): a twinkling swish
- SFX_Star_Land         the star pinned on the new leader: a tap and two notes

Run again after changing anything below:  python Tools/MechanicSounds/make_mechanic_sounds.py
Only some sounds:                          python Tools/MechanicSounds/make_mechanic_sounds.py SFX_Stun_Hit
Needs numpy and scipy.
"""
import os
import sys
import zlib

import numpy as np

TOOLS = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path[:0] = [os.path.join(TOOLS, "GameplaySounds"), os.path.join(TOOLS, "BossSounds")]
sys.dont_write_bytecode = True
import make_boss_sounds as boss  # noqa: E402
import make_gameplay_sounds as play  # noqa: E402
from make_boss_sounds import (  # noqa: E402
    RATE, attack, band, fade_end, lowpass, mallet, noise, place, room, seconds, steady, sweep, thump, tone)
from make_gameplay_sounds import glide, metal_click, pop, wood_block  # noqa: E402

boss.OUT = os.path.join(TOOLS, "..", "Assets", "Audio", "Mechanics")


def silence(length):
    return np.zeros(int(length * RATE))


def notes(out, at, gap, pitches, level=0.35, decay=7.0, last_decay=4.0):
    """Mallet notes one after another, the last left to ring."""
    for i, pitch in enumerate(pitches):
        last = i == len(pitches) - 1
        place(out, level * mallet(0.9 if last else 0.45, pitch, last_decay if last else decay), at + i * gap)


def crackle(length, count, low=500, high=2200):
    """Muffled electricity: uneven little snaps, kept out of the stinging range."""
    out = silence(length)
    for _ in range(count):
        snap = seconds(0.02)
        place(out, boss.rng.uniform(0.3, 1) * band(noise(0.02), low, high) * np.exp(-snap * 220),
              boss.rng.uniform(0, length * 0.9))
    return out


def buzz(length, pitch):
    """A padded electric buzz: a low tone rich in harmonics, jittering unevenly like a spark gap."""
    t = seconds(length)
    jitter = lowpass(noise(length), 60)
    pitch = pitch * (1 + 0.05 * jitter / (np.abs(jitter).max() + 1e-9))
    body = sum(tone(pitch * k) / k ** 0.7 for k in range(1, 16))
    return body * (0.7 + 0.3 * np.sign(np.sin(2 * np.pi * 23 * t)))


def jingle(level=1.0):
    """Handcuffs shaken once: a few small links knocking, each ringing at several unrelated pitches."""
    out = silence(0.2)
    for at in (0.0, 0.025, 0.06):
        t = seconds(0.13)
        pitch = boss.rng.uniform(1250, 1700)
        link = sum(a * steady(0.13, pitch * r) * np.exp(-t * d)
                   for r, a, d in ((1, 0.5, 45), (1.53, 0.45, 55), (2.13, 0.35, 65), (2.71, 0.2, 80)))
        link += 0.35 * band(noise(0.13), 1500, 4000) * np.exp(-t * 180)
        place(out, boss.rng.uniform(0.5, 1) * link * attack(t, 0.001), at + boss.rng.uniform(0, 0.012))
    return level * lowpass(out, 3800)


# The stun gun ----------------------------------------------------------------------------------------

def stun_pickup():
    out = silence(0.75)
    place(out, 0.3 * crackle(0.3, 14), 0)
    for at, start, end in ((0.0, 260, 390), (0.1, 390, 590)):
        t = seconds(0.25)
        place(out, 0.5 * tone(glide(0.25, start, end, 2)) * np.exp(-t * 14) * attack(t, 0.005), at)
    place(out, 0.35 * mallet(0.5, 784, 7), 0.2)
    return fade_end(room(lowpass(out, 2600), 0.3, 0.12), 0.1)


def stun_lock(length=1.0):
    out = silence(length)
    t = seconds(length)
    hum = tone(165 * 2 ** (t / length)) + 0.25 * tone(330 * 2 ** (t / length))
    out += 0.14 * hum * np.minimum(1, t / 0.08) * (0.3 + 0.7 * t / length)
    at = 0.0
    while at < length - 0.05:
        u = at / length
        place(out, (0.3 + 0.35 * u) * mallet(0.12, 330 * 2 ** u, 32), at)
        at += 0.16 - 0.09 * u
    return fade_end(lowpass(out, 2200), 0.03)


def stun_fire():
    out = silence(0.6)
    place(out, 0.8 * thump(0.25, 260, 95, 16), 0)
    t = seconds(0.45)
    zip_away = tone(glide(0.45, 720, 260, 2) * (1 + 0.07 * np.sin(2 * np.pi * 32 * t)))
    place(out, 0.4 * zip_away * np.exp(-t * 8) * attack(t, 0.006), 0.01)
    place(out, 0.4 * sweep(0.4, 1100, 450) * np.exp(-seconds(0.4) * 8), 0.02)
    place(out, 0.25 * crackle(0.35, 14), 0.02)
    return fade_end(lowpass(out, 2400), 0.1)


def stun_hit():
    out = silence(1.3)
    t = seconds(0.42)
    place(out, 0.45 * thump(0.2, 230, 95, 20), 0)
    place(out, 0.28 * band(buzz(0.42, 95), 180, 2400) * np.exp(-t * 4) * np.minimum(1, (0.42 - t) / 0.08) * attack(t, 0.006), 0)
    place(out, 0.5 * crackle(0.45, 45, 900, 3600), 0)
    # Dizzy: two notes swaying round each other as the stars come up, slowing as they fade.
    for i, at in enumerate((0.42, 0.56, 0.71, 0.87)):
        n = seconds(0.4)
        pitch = (587, 494)[i % 2] * (1 + 0.02 * np.sin(2 * np.pi * 7 * n))
        place(out, (0.34 - 0.06 * i) * tone(pitch) * np.exp(-n * 9) * attack(n, 0.01), at)
    # Its short spikes rounded off, so it can be as loud as a catch without a sharp peak.
    out = np.tanh(2 * out / np.abs(out).max())
    return fade_end(room(lowpass(out, 3200), 0.3, 0.12), 0.2)


def stun_hit_npc():
    out = silence(0.9)
    t = seconds(0.22)
    place(out, 0.35 * thump(0.15, 210, 100, 24), 0)
    place(out, 0.26 * band(buzz(0.22, 88), 180, 2000) * np.exp(-t * 6) * np.minimum(1, (0.22 - t) / 0.06) * attack(t, 0.006), 0)
    place(out, 0.4 * crackle(0.24, 22, 900, 3200), 0)
    for at, start, end, length in ((0.28, 350, 330, 0.16), (0.48, 277, 225, 0.34)):
        n = seconds(length)
        pitch = glide(length, start, end, 1.5)
        voice = tone(pitch) + 0.4 * tone(2 * pitch) + 0.2 * tone(3 * pitch)
        place(out, 0.36 * voice * np.sin(np.pi * n / length) ** 0.7, at)
    return fade_end(lowpass(out, 2600), 0.08)


def stun_snatched():
    out = silence(0.85)
    t = seconds(0.2)
    place(out, 0.8 * sweep(0.2, 450, 1300) * np.sin(np.pi * t / 0.2) ** 2, 0)
    place(out, 0.4 * pop(380, 680, 0.07), 0.16)
    # "Heh-heh-heh": three little nasal hops down.
    for i, pitch in enumerate((440, 392, 349)):
        n = seconds(0.1)
        voice = tone(glide(0.1, pitch * 1.12, pitch, 2)) + 0.4 * tone(2 * glide(0.1, pitch * 1.12, pitch, 2))
        place(out, (0.42 - 0.05 * i) * voice * np.sin(np.pi * n / 0.1) ** 0.8, 0.32 + i * 0.14)
    return fade_end(lowpass(out, 2000), 0.05)


# The vault -------------------------------------------------------------------------------------------

def vault_alarm():
    length = 1.1
    t = seconds(length)
    # Two swings of a toy police siren, round and mid-low, over a low pulse.
    swing = 0.5 - 0.5 * np.cos(2 * np.pi * t / 0.5)
    pitch = 390 + 230 * swing
    siren = tone(pitch) + 0.3 * tone(2 * pitch) + 0.12 * tone(3 * pitch)
    shape = np.minimum(1, t / 0.04) * np.minimum(1, (length - t) / 0.2)
    out = 0.5 * siren * shape * (0.7 + 0.3 * swing)
    for at in (0.0, 0.5):
        place(out, 0.6 * thump(0.2, 160, 80, 16), at)
    return fade_end(room(lowpass(out, 1500), 0.3, 0.15), 0.1)


def vault_steal(length=4.0):
    out = silence(length)
    t = seconds(length)
    u = t / length
    pitch = 98 * 2 ** (u * 1.0)
    hum = tone(pitch) + 0.5 * tone(pitch * 1.5) + 0.3 * tone(pitch * 2)
    out += 0.17 * hum * np.minimum(1, t / 0.2) * (0.35 + 0.65 * u ** 1.3) * (0.85 + 0.15 * np.sin(2 * np.pi * 5 * t))
    # A double heartbeat, quicker and higher as the ring fills; a small note joins over the second half.
    at = 0.0
    while at < length - 0.2:
        k = at / length
        place(out, (0.6 + 0.3 * k) * thump(0.18, 170 + 60 * k, 75 + 30 * k, 22), at)
        place(out, (0.35 + 0.2 * k) * thump(0.15, 150 + 60 * k, 70 + 30 * k, 26), at + 0.13)
        if k > 0.4:
            place(out, 0.3 * k * mallet(0.2, 392 * 2 ** ((k - 0.4) * 0.8), 18), at)
        at += 0.72 - 0.4 * k
    return fade_end(lowpass(out, 1800), 0.05)


def vault_stolen():
    out = silence(2.1)
    t = seconds(0.3)
    place(out, 0.8 * sweep(0.3, 350, 1200) * np.sin(np.pi * t / 0.3) ** 2, 0)
    # A muted trombone's "wah, wah, wah, waaah", each note sagging.
    for i, (pitch, length) in enumerate(((330, 0.24), (311, 0.24), (294, 0.24), (277, 0.95))):
        n = seconds(length)
        sag = pitch * (1 - 0.05 * n / length) * (1 + (0.015 if i == 3 else 0) * np.sin(2 * np.pi * 5.5 * n))
        brass = sum(tone(sag * k) / k ** 1.2 for k in range(1, 8))
        wah = np.sin(np.pi * np.minimum(1, n / length)) ** 0.6
        soft = lowpass(brass, 500) * (1 - wah) + lowpass(brass, 1400) * wah
        place(out, 0.3 * soft * np.minimum(1, n / 0.025) * np.minimum(1, (length - n) / 0.08) * np.exp(-n * 1.2), 0.28 + i * 0.27)
    place(out, 0.5 * thump(0.5, 120, 62, 9), 1.09)
    return fade_end(room(lowpass(out, 1900), 0.4, 0.2), 0.25)


def vault_secured():
    out = silence(2.0)
    # The heavy door shut, its bolt turned, then the good news.
    place(out, 0.9 * thump(0.4, 150, 60, 9), 0)
    place(out, 0.25 * lowpass(metal_click(700), 1800), 0.0)
    place(out, 0.3 * lowpass(metal_click(950), 2200), 0.16)
    notes(out, 0.32, 0.1, (392, 494, 587, 784), 0.34, 7, 3.2)
    for pitch in (392, 494, 587):
        place(out, 0.13 * mallet(1.2, pitch, 3), 0.62)
    return fade_end(room(lowpass(out, 2600), 0.4, 0.2), 0.35)


# Boxes on the floor ----------------------------------------------------------------------------------

def box_hold(length=1.5):
    out = silence(length)
    scale = (262, 294, 330, 392, 440, 523, 587, 659)
    for i, pitch in enumerate(scale):
        at = length * i / len(scale)
        place(out, (0.28 + 0.02 * i) * mallet(0.25, pitch, 14), at)
        for k in range(2):
            place(out, (0.16 + 0.02 * i) * thump(0.06, 260 + 12 * i, 170 + 10 * i, 50), at + k * 0.09)
    return fade_end(lowpass(out, 2300), 0.04)


# The market ------------------------------------------------------------------------------------------

def wheel_spin(length=2.5):
    out = silence(length)
    # As LuckyWheelSpin turns: what is left to turn is (1 - t)^3 of about 16 segments; a tick each.
    turning = 16.0
    for k in range(int(turning)):
        left = k + 0.5
        at = length * (1 - (left / turning) ** (1 / 3))
        slow = at / length
        place(out, (0.35 + 0.4 * slow) * wood_block(520 - 90 * slow), at)
        place(out, 0.2 * thump(0.06, 240, 150, 45), at)
    t = seconds(length)
    out += 0.16 * lowpass(noise(length), 700) * np.minimum(1, t / 0.15) * (1 - t / length) ** 2
    return fade_end(lowpass(out, 2200), 0.03)


def wheel_land():
    out = silence(1.6)
    place(out, 0.8 * thump(0.3, 180, 75, 12), 0)
    place(out, 0.3 * wood_block(430), 0)
    for at, pitch in ((0.08, 523), (0.2, 523), (0.28, 659)):
        place(out, 0.33 * mallet(0.3, pitch, 11), at)
    for pitch in (392, 523, 659, 784):
        place(out, 0.2 * mallet(1.1, pitch, 3.6), 0.42)
    return fade_end(room(lowpass(out, 2600), 0.35, 0.18), 0.3)


def cars_move():
    out = silence(1.75)
    t = seconds(1.4)
    u = t / 1.4
    # An engine as a run of small puffs, its body in the middle so small speakers carry it.
    rev = 34 + 30 * np.sin(np.pi * u)
    beat = np.exp(-((np.cumsum(rev) / RATE) % 1) * 5)
    engine = band(noise(1.4), 140, 1100) * beat + 0.5 * sum(tone(rev * k) / k for k in (2, 3, 4, 6, 8))
    shape = np.minimum(1, t / 0.12) * np.minimum(1, (1.4 - t) / 0.2)
    place(out, 0.4 * engine * shape, 0)
    place(out, 0.25 * sweep(1.4, 500, 1100) * np.sin(np.pi * u) ** 2, 0)
    siren = 560 + 170 * np.sin(2 * np.pi * 1.43 * t - np.pi / 2)
    place(out, 0.24 * (tone(siren) + 0.3 * tone(2 * siren) + 0.12 * tone(3 * siren)) * shape, 0)
    # Parked: it rocks back on its springs.
    place(out, 0.6 * thump(0.2, 170, 85, 17), 1.4)
    place(out, 0.25 * thump(0.15, 190, 100, 22), 1.54)
    return fade_end(lowpass(out, 2400), 0.08)


def cuffs_shake(length=3.0):
    out = silence(length)
    at = 0.0
    while at < length - 0.2:
        u = at / length
        place(out, jingle(0.4 + 0.5 * u), at)
        at += 0.34 - 0.22 * u
    return fade_end(out, 0.04)


def cuffs_break():
    out = silence(0.8)
    place(out, 0.9 * metal_click(1350), 0)
    place(out, 0.7 * thump(0.12, 320, 140, 28), 0)
    t = seconds(0.45)
    spring = glide(0.45, 230, 520, 1.6) * (1 + 0.14 * np.sin(2 * np.pi * 17 * t) * np.exp(-t * 4))
    place(out, 0.6 * tone(spring) * np.exp(-t * 6) * attack(t), 0.05)
    for at, level in ((0.3, 0.3), (0.42, 0.2), (0.51, 0.12)):
        place(out, jingle(level), at)
    return fade_end(lowpass(out, 3800), 0.08)


def cuffs_steal():
    out = silence(0.7)
    t = seconds(0.22)
    place(out, 0.8 * sweep(0.22, 500, 1400) * np.sin(np.pi * t / 0.22) ** 2, 0)
    place(out, 0.9 * metal_click(1500), 0.2)
    place(out, 0.6 * thump(0.1, 340, 190, 36), 0.2)
    for at, pitch in ((0.27, 440), (0.35, 659)):
        place(out, 0.34 * mallet(0.35, pitch, 11), at)
    return fade_end(lowpass(out, 3800), 0.08)


def deliver(double=False):
    out = silence(1.5 if double else 0.75)
    # The car door: a padded "chunk" with the latch in it, and the car settling on its springs.
    def door(at, level):
        place(out, level * 0.9 * thump(0.28, 170, 72, 14), at)
        place(out, level * 0.7 * band(noise(0.18), 200, 1800) * np.exp(-seconds(0.18) * 32), at)
        place(out, level * 0.4 * lowpass(metal_click(1100), 3000), at + 0.03)

    door(0, 1)
    if double:
        door(0.2, 0.9)
        notes(out, 0.55, 0.085, (523, 659, 784, 880), 0.32, 9, 4.5)
    else:
        place(out, 0.35 * thump(0.16, 140, 75, 20), 0.2)
        place(out, 0.18 * thump(0.14, 150, 80, 24), 0.34)
    return fade_end(room(lowpass(out, 2800), 0.3, 0.1), 0.12)


# The park --------------------------------------------------------------------------------------------

def tape_seal():
    out = silence(0.95)
    # The roll pulled in one long "shhhrrrp": an unbroken hiss, its colour climbing as the tape runs
    # out, purring gently from the glue letting go (no separate snaps, which sound like crackers).
    length = 0.55
    t = seconds(length)
    u = t / length
    purr = 1 + 0.22 * tone(70 + 70 * u)
    pull = (sweep(length, 550, 1900, 0.7) + 0.25 * band(noise(length), 1200, 3200)) * purr
    place(out, 0.7 * pull * np.sin(np.pi * np.minimum(1, u / 0.5) / 2) ** 1.5 * np.minimum(1, (length - t) / 0.05), 0)
    # Smoothed down with a hand: two soft rubs.
    for at, level in ((0.56, 0.5), (0.72, 0.35)):
        r = seconds(0.16)
        place(out, level * sweep(0.16, 900, 450) * np.sin(np.pi * r / 0.16) ** 1.5, at)
        place(out, 0.6 * level * thump(0.12, 190, 110, 28), at + 0.02)
    return fade_end(lowpass(out, 3200), 0.1)


# The wall --------------------------------------------------------------------------------------------

def poster_stamp():
    out = silence(0.8)
    # A heavy wooden stamp slammed on the board: a deep hit the whole board answers, its slap and
    # knock on top, so small speakers carry the weight too.
    place(out, 1.0 * thump(0.5, 190, 58, 9), 0)
    place(out, 0.75 * thump(0.3, 330, 125, 15), 0)
    place(out, 0.45 * play.wood_knock(190), 0)
    place(out, 0.7 * band(noise(0.16), 250, 2000) * np.exp(-seconds(0.16) * 32), 0)
    # The board rattling back against the wall.
    place(out, 0.3 * thump(0.2, 160, 80, 18), 0.11)
    # Pushed together, so it is dense rather than merely loud at its peak.
    out = np.tanh(1.8 * out / np.abs(out).max())
    return fade_end(room(lowpass(out, 2400), 0.3, 0.12), 0.2)


def poster_tear():
    out = silence(0.85)
    # The poster coming down, in the pinning's own sounds the other way round: the pin popping out of
    # the cork, then the sheet sailing down in three soft, slowing swishes and settling.
    place(out, 0.65 * pop(300, 560, 0.09), 0)
    place(out, 0.45 * thump(0.1, 300, 180, 38), 0)
    for at, length, high, level in ((0.07, 0.2, 1500, 0.75), (0.25, 0.22, 1150, 0.55), (0.45, 0.26, 850, 0.4)):
        t = seconds(length)
        place(out, level * sweep(length, high, high * 0.5, 0.6) * np.sin(np.pi * t / length) ** 2, at)
    place(out, 0.22 * thump(0.1, 200, 120, 32), 0.68)
    return fade_end(lowpass(out, 2600), 0.08)


def board_cuff():
    out = silence(1.1)
    for k in range(3):
        place(out, 0.35 * metal_click(1700 + 90 * k), k * 0.045)
    place(out, 0.85 * thump(0.15, 330, 150, 24), 0.16)
    place(out, 0.9 * metal_click(1350), 0.16)
    notes(out, 0.22, 0.09, (523, 784), 0.36, 9, 4.5)
    return fade_end(room(lowpass(out, 3800), 0.3, 0.15), 0.2)


def star_fly(length=0.7):
    t = seconds(length)
    out = 0.5 * sweep(length, 400, 1100) * np.sin(np.pi * t / length) ** 1.5
    for i, pitch in enumerate((523, 587, 659, 784, 880)):
        place(out, 0.2 * mallet(0.25, pitch, 15), 0.06 + i * 0.11)
    return fade_end(lowpass(out, 2400), 0.06)


def star_land():
    out = silence(0.9)
    place(out, 0.7 * thump(0.14, 280, 130, 26), 0)
    place(out, 0.25 * lowpass(metal_click(1000), 2200), 0)
    notes(out, 0.04, 0.09, (659, 988), 0.34, 10, 5)
    return fade_end(room(lowpass(out, 2500), 0.3, 0.15), 0.15)


# Every sound: its file, how it is made and its peak.
SOUNDS = [
    ("SFX_Stun_Pickup", stun_pickup, 0.6),
    ("SFX_Stun_Lock", stun_lock, 0.45),
    ("SFX_Stun_Fire", stun_fire, 0.65),
    ("SFX_Stun_Hit", stun_hit, 0.7),
    ("SFX_Stun_Hit_Npc", stun_hit_npc, 0.6),
    ("SFX_Stun_Snatched", stun_snatched, 0.45),
    ("SFX_Vault_Alarm", vault_alarm, 0.55),
    ("SFX_Vault_Steal", vault_steal, 0.55),
    ("SFX_Vault_Stolen", vault_stolen, 0.56),
    ("SFX_Vault_Secured", vault_secured, 0.7),
    ("SFX_Box_Hold", box_hold, 0.5),
    ("SFX_Wheel_Spin", wheel_spin, 0.55),
    ("SFX_Wheel_Land", wheel_land, 0.7),
    ("SFX_Cars_Move", cars_move, 0.6),
    ("SFX_Cuffs_Shake", cuffs_shake, 0.5),
    ("SFX_Cuffs_Break", cuffs_break, 0.65),
    ("SFX_Cuffs_Steal", cuffs_steal, 0.65),
    ("SFX_Deliver", deliver, 0.7),
    ("SFX_Deliver_Double", lambda: deliver(True), 0.7),
    ("SFX_Tape_Seal", tape_seal, 0.6),
    ("SFX_Poster_Stamp", poster_stamp, 0.85),
    ("SFX_Poster_Tear", poster_tear, 0.5),
    ("SFX_Board_Cuff", board_cuff, 0.65),
    ("SFX_Star_Fly", star_fly, 0.45),
    ("SFX_Star_Land", star_land, 0.55),
]


if __name__ == "__main__":
    # Each sound has its own random seed (from its name), so remaking one leaves the others as they
    # were; the borrowed functions draw from the same numbers.
    wanted = set(sys.argv[1:])
    for name, make, peak in SOUNDS:
        if wanted and name not in wanted:
            continue
        boss.rng = play.rng = np.random.default_rng(zlib.crc32(name.encode()))
        boss.save(name + ".wav", boss.finish(make(), peak))
