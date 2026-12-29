"""The enemies of the lands, out of boxes like everyone else: see creatures.py for the names of joints and the units."""
from creatures import BONE, limbs
from voxel import both, box, model

INK = "140d06"


def crowd(name, legs, colour, tip, kind, reach=(3, 8), high=5):
    """Pairs of jointed legs to both sides, for whatever crawls. Neighbours step in turn."""
    from voxel import twin
    parts = []
    near, far = reach
    for n, (y, slant) in enumerate(legs):
        boxes = [box(near - 0.6, y - 0.7, high - 1.4, far - 1, y + 0.7, high, colour, kind), box(far - 1.6, y - 0.8 + slant * 0.4, high - 1.6, far + 0.2, y + 0.8 + slant * 0.4, high + 0.6, tip, kind),
                 box(far - 1.2, y - 0.6 + slant * 0.7, 1.4, far, y + 0.6 + slant * 0.7, high - 1, colour, kind), box(far - 0.9, y - 0.4 + slant, 0, far - 0.2, y + 0.4 + slant, 1.8, tip, kind)]
        for side in (-1, 1):
            letter = "AB"[(n + (side > 0)) % 2]
            parts.append(model(f"{name}_Leg{letter}{n * 2 + (side > 0)}", boxes if side > 0 else [twin(b) for b in boxes], pivot=(side * near, y, high - 0.7)))
    return parts


def boar():
    fur, dark, light, snout = "6b4a34", "3d291e", "8a6446", "b0796a"
    coat = (["..d....l..d.", ".dd..l.l...d", "...d.l...d..", ".l...d..dd..", ".l.d......l.", "...dd..l..l."], {"d": dark, "l": light})
    look = (["..............", ".ddd......ddd.", "..RRd....dRR..", "..RKd....dKR..", "..............", "..............", ".............."], {"d": dark, "R": "ff5a2a*", "K": INK})
    nose = (["..........", ".nn....nn.", ".nn....nn.", "..........", "dddddddddd"], {"n": "4a2620", "d": "8a5a4e"})
    body = [box(-5, -7, 5.4, 5, 4, 15, fur, "fur", left=coat, right=coat), box(-4.4, 3.6, 5.8, 4.4, 9.4, 13.6, fur, "fur", left=coat, right=coat), box(-4.4, -6.4, 4.6, 4.4, 8, 6, light, "fur"),
            box(-5.6, -6, 8, 5.6, -1, 13.6, dark, "fur"), *(box(-0.8, y, z, 0.8, y + 2.2, z + h, dark, "hair") for y, z, h in ((-6.6, 14.6, 3.2), (-4.2, 14.8, 3.6), (-1.8, 14.8, 3), (0.6, 14.6, 2.6), (3, 13.8, 2.4), (5.4, 13.2, 2)))]
    head = [box(-3.8, -12.4, 6.2, 3.8, -6.6, 13.6, fur, "fur", front=(*look, None, 0)), box(-2.4, -16.4, 6, 2.4, -12, 10, light, "fur"), box(-2.7, -17.2, 6.2, 2.7, -16, 9.8, snout, "skin", front=nose), box(-1, -12.8, 13.2, 1, -7, 15.4, dark, "hair"),
            *both(box(2.6, -9.6, 12.8, 4.8, -8.4, 16, dark, "fur"), box(2.2, -15.6, 6, 3.6, -14.2, 8, BONE, "bone"), box(3, -16.4, 7.6, 4.2, -15, 10.4, BONE, "bone"), box(3.2, -16.8, 10.2, 4, -15.8, 12, BONE, "bone"))]
    parts = [model("Boar_Body", body, pivot=(0, 0, 9)), model("Boar_Head", head, pivot=(0, -6.6, 10)), model("Boar_Jaw", [box(-2.2, -15.8, 4.6, 2.2, -10, 6.2, dark, "fur")], pivot=(0, -10, 6)),
             model("Boar_Tail0", [box(-0.5, 9.2, 9, 0.5, 10.2, 12.2, dark, "skin"), box(-0.9, 9.4, 7.2, 0.9, 10.8, 9.2, dark, "hair")], pivot=(0, 9.2, 12))]
    parts += limbs("Boar", "Leg", [box(1.6, 5, 1.4, 4.4, 8.4, 7.4, fur, "fur"), box(1.8, 5, 0, 4.2, 8, 1.6, INK, "leather")], (3, 6.6, 7))
    parts += limbs("Boar", "Arm", [box(1.8, -5.6, 1.4, 4.8, -2.2, 7, fur, "fur"), box(2, -5.6, 0, 4.6, -2.4, 1.6, INK, "leather")], (3.2, -3.8, 6.6), "BA")
    return parts


def wolf():
    fur, dark, light, ice = "8b93a3", "565e70", "d5dbe4", "9fdcff*"
    coat = (["ddd.dd.ddd.d", ".dd...d..d..", "..d..d......", "............", "l..l....l..l", "llllllllllll"], {"d": dark, "l": light})
    look = (["dd........dd", "ddd..dd..ddd", ".IId.dd.dII.", ".IKd....dKI.", "l..........l", "ll........ll"], {"d": dark, "I": ice, "K": INK, "l": light})
    muzzle = (["..kkkk..", "...kk...", "l......l", "llllllll"], {"k": INK, "l": light})
    ear = (["..", "pp", "pp"], {"p": "c98f8f"})
    body = [box(-2.9, -5.4, 7.2, 2.9, 5.8, 13.4, fur, "fur", left=coat, right=coat), box(-3.8, -7.4, 7.4, 3.8, -2.4, 15, fur, "fur", left=coat, right=coat, front=(["l..ll..l", ".llllll.", ".llllll.", "..llll.."], {"l": light})),
            box(-1.2, -6, 14.8, 1.2, 4.4, 15.6, dark, "hair"), box(-2.5, 0, 6.6, 2.5, 5.4, 7.4, light, "fur")]
    head = [box(-3, -11.4, 11.8, 3, -6.6, 17, fur, "fur", front=(*look, None, 0)), box(-1.7, -15.4, 11.8, 1.7, -11.2, 14.2, fur, "fur", front=muzzle), box(-0.8, -15.8, 13.4, 0.8, -15, 14.4, INK, "leather"),
            *both(box(1, -8.6, 16.8, 2.9, -7.6, 19.4, dark, "fur", front=ear), box(2.8, -9.4, 11.6, 3.8, -6.4, 15, light, "fur"), box(0.9, -15.2, 10.8, 1.5, -14.6, 12, BONE, "bone"), box(1, -13, 11, 1.5, -12.5, 12, BONE, "bone"))]
    parts = [model("Wolf_Body", body, pivot=(0, 0, 10)), model("Wolf_Head", head, pivot=(0, -6.6, 13.6)), model("Wolf_Jaw", [box(-1.4, -14.8, 10.2, 1.4, -10.4, 11.6, light, "fur"), box(-0.9, -14.4, 11.5, 0.9, -11, 11.8, "b0505a", "plain")], pivot=(0, -10.6, 11.6)),
             model("Wolf_Tail0", [box(-1.2, 5.4, 10.2, 1.2, 9.4, 12.6, fur, "fur"), box(-1.6, 9, 8.6, 1.6, 13, 11.8, dark, "fur"), box(-1, 12.8, 8.4, 1, 15.2, 10.4, light, "fur")], pivot=(0, 5.4, 12))]
    parts += limbs("Wolf", "Leg", [box(1, 3, 5, 3.4, 6, 10, fur, "fur"), box(1.3, 4, 1, 3, 5.6, 5.4, dark, "fur"), box(1.1, 2.6, 0, 3.2, 5.7, 1.4, light, "fur")], (2.2, 4.6, 9.4))
    parts += limbs("Wolf", "Arm", [box(1.4, -5.6, 5, 3.6, -3, 9.6, fur, "fur"), box(1.6, -5.2, 1, 3.3, -3.6, 5.4, dark, "fur"), box(1.4, -6.4, 0, 3.5, -3.4, 1.4, light, "fur")], (2.5, -4.3, 9), "BA")
    return parts


def stump():
    bark, dark, wood, moss, cap = "6e5138", "46321f", "c49a62", "5f8a3a", "c8472f"
    grain = (["d..d...d..d.", "d..d.d.d..d.", ".d...d...d..", ".d.d.d.d.d.d", "d..d...d.d..", "d.d..d.d...d", "d.d..d...d.d"], {"d": dark})
    rings = (["bbbbbbbbbbbb", "bwwwwwwwwwwb", "bwrrrrrrrrwb", "bwrwwwwwwrwb", "bwrwrrrrwrwb", "bwrwrwwrwrwb", "bwrwrwwrwrwb", "bwrwrrrrwrwb", "bwrwwwwwwrwb", "bwrrrrrrrrwb", "bwwwwwwwwwwb", "bbbbbbbbbbbb"], {"b": dark, "w": wood, "r": "9c7442"})
    look = (["..............", ".kkkk....kkkk.", ".kYYkk..kkYYk.", ".kYWYk..kYWYk.", ".kkkkk..kkkkk.", "..............", "......kk......", ".k..........k.", ".kkOkkOOkkOkk.", "..kkOOkkOOkk..", "...kkkkkkkk..."], {"k": "1c120a", "Y": "b6f04a*", "W": "f4ffc0*", "O": "7fb02a*"})
    body = [box(-6, -6, 4, 6, 6, 13, bark, "wood", left=grain, right=grain, back=grain, front=grain), *both(box(5.4, -3, 3.4, 7, 2.6, 9, dark, "wood")), box(-3, 5.4, 3.4, 3, 7, 10, dark, "wood"), box(-6.6, -6.6, 3.4, -2.6, -3, 7.6, moss, "fur"), box(2, -6.8, 3.4, 6.4, -5, 6, dark, "wood")]
    head = [box(-6.2, -6.2, 12.8, 6.2, 6.2, 22, bark, "wood", front=(*look, None, 0), left=grain, right=grain, back=grain, top=rings), box(-6.8, 0, 19, -2, 6.8, 22.8, moss, "fur"), box(3, 3, 21.6, 6.6, 6.6, 26.6, bark, "wood"), box(4.4, 4.4, 26.2, 6.4, 6.4, 28.6, dark, "wood"),
            box(6, -4, 16, 8.4, -1.4, 17, cap, "skin", top=(["w.", ".w"], {"w": "f4ead8"})), box(6, 0, 13.6, 7.8, 2, 14.4, cap, "skin"), box(-4.4, 2.4, 22.6, -3.6, 3.2, 24, "e8dcc4", "plain"), box(-5.4, 1.4, 23.8, -2.6, 4.2, 25.2, cap, "skin", top=(["w..", "..w", ".w."], {"w": "f4ead8"}))]
    parts = [model("Stump_Body", body, pivot=(0, 0, 5)), model("Stump_Head", head, pivot=(0, 2, 13)),
             model("Stump_Lid", both(box(0.7, -6.7, 17.4, 5.7, -6, 21.4, bark, "wood", front=grain)) + [box(-5.7, -6.7, 12.8, 5.7, -6, 15.8, bark, "wood", front=grain)], pivot=(0, -6.4, 17))]
    parts += limbs("Stump", "Leg", [box(1.4, -3.4, 0.8, 5.4, 3, 5.4, bark, "wood"), box(1, -5.6, 0, 3, -1.4, 1.8, dark, "wood"), box(3.8, -4.6, 0, 6.6, -1, 1.6, dark, "wood"), box(2.4, 1.4, 0, 5.2, 5, 1.8, dark, "wood")], (3.4, 0, 5))
    parts += limbs("Stump", "Arm", [box(6, -1.6, 12, 9, 1.4, 18.6, bark, "wood"), box(8.6, -0.6, 16.6, 11, 0.6, 17.8, dark, "wood"), box(10.4, -0.8, 17.4, 12.2, 0.8, 19, moss, "fur")], (7, 0, 17.6), "BA")
    parts += limbs("Stump", "Fore", [box(6.4, -1.9, 6.6, 9.6, 1.6, 12.4, dark, "wood"), *(box(x, y, 2.6, x + 1.1, y + 1.1, 7, bark, "wood") for x, y in ((6.2, -2.2), (7.8, -2.6), (9.2, -1.2), (7.2, 0.6)))], (7.8, 0, 12), "BA")
    return parts


def hornet():
    black, gold, wing, eye = "2a2026", "f0a92c", "cfe6ee", "d8334a"
    band = (["g.gg.g..g.g.", "kkkkkkkkkkkk", "............", "............", "kkkkkkkkkkkk", "............"], {"k": black, "g": "ffd070"})
    parts = [model("Hornet_Body", [box(-2.6, -2.6, 4.4, 2.6, 2.6, 9, black, "fur", top=(["..gg..", ".gggg.", ".gggg.", "..gg.."], {"g": gold})), box(-1.2, 2.4, 5.2, 1.2, 3.8, 7.6, black, "scale"), *(box(s * 1.7 - 0.3, y, 1.8, s * 1.7 + 0.3, y + 0.6, 4.6, gold, "scale") for s in (-1, 1) for y in (-1.8, 0, 1.6)),
                                   *(box(s * 1.7 - 0.25, y + 0.5, 0.4, s * 1.7 + 0.25, y + 1, 2, black, "scale") for s in (-1, 1) for y in (-1.8, 0, 1.6))], pivot=(0, 0, 6.6)),
             model("Hornet_Head", [box(-2.5, -5.8, 4.6, 2.5, -2.4, 9, gold, "skin", front=(["..........", "RRR....RRR", "RWR....RWR", "RRR....RRR", "RR......RR", "...kkkk...", "..kk..kk.."], {"R": eye, "W": "ffb0a8", "k": black})), *both(box(2.2, -5.4, 5.8, 3, -3, 8.6, eye, "gem"), box(0.6, -6.6, 8.8, 1.2, -4.4, 9.4, black, "scale"), box(0.8, -8.6, 9.2, 1.5, -6.2, 9.9, black, "scale"))], pivot=(0, -2.4, 6.8)),
             model("Hornet_Jaw", both(box(0.5, -7.2, 4, 1.5, -5.4, 5.2, black, "bone")), pivot=(0, -5.4, 4.8)),
             model("Hornet_Tail0", [box(-2.7, 3.6, 3.6, 2.7, 6.2, 8.8, gold, "scale", top=band, left=band, right=band), box(-3, 6, 2.6, 3, 8.4, 8.4, black, "scale"), box(-2.7, 8.2, 2, 2.7, 10.4, 7.2, gold, "scale"), box(-2, 10.2, 1.6, 2, 12, 5.6, black, "scale"), box(-1.1, 11.8, 1.4, 1.1, 13, 3.6, gold, "scale"), box(-0.4, 12.8, 0.8, 0.4, 15.4, 1.8, BONE, "bone")], pivot=(0, 3.4, 6.6))]
    vein = (["v...v...v...", ".v..v..v..v.", "..v.vvvvvvvv", "vvvvv...v..v", "...v..v...v.", "....v...v..."], {"v": "8fb6c6"})
    parts += limbs("Hornet", "Arm", [box(1.2, -2, 9, 12, 1.6, 9.4, wing, "plain", top=vein, bottom=vein), box(1.2, 1.4, 8.8, 9, 4.4, 9.1, wing, "plain", top=vein, bottom=vein)], (1.2, 0, 9.1))
    return parts


def golem():
    stone, dark, light, snow = "8d8a86", "5f5c5c", "b0aba3", "a9b06a"
    core = (["..kkkkkk..", ".kBBkkBBk.", "kBCCBBCCBk", "kBCWCCWCBk", ".kBCWWCBk.", "..kBCCBk..", "...kBBk..."], {"k": "3a3e48", "B": "3f8fc0*", "C": "7fd8ff*", "W": "e8fbff*"})
    look = (["..............", "kkkkkk..kkkkkk", ".kCCWk..kWCCk.", ".kkkkk..kkkkk.", "......kk......", "......kk......", "..kkkkkkkkkk.."], {"k": "3a3e48", "C": "7fd8ff*", "W": "e8fbff*"})
    body = [box(-4.4, -3, 9.4, 4.4, 3, 14, dark, "rock"), box(-7.4, -4.6, 13.6, 7.4, 4.6, 24, stone, "rock", front=(*core, None, 9)), box(-6, 4.2, 15, 6, 6.4, 23, light, "rock"), box(-7.8, -3, 23.6, -1, 5.4, 25, snow, "fur"), box(2, 0, 23.6, 7, 5.8, 24.8, snow, "fur"),
            *both(box(6.6, -4, 21, 11.6, 4, 26.6, light, "rock"), box(6.4, -4.4, 26.2, 11.8, 4.2, 27.6, snow, "fur")), box(8, 0, 27, 10.4, 2.4, 31, "7fd8ff", "gem"), box(9.8, 1, 27, 11.4, 2.6, 29.4, "7fd8ff", "gem")]
    head = [box(-3.8, -8.4, 21.8, 3.8, -2.4, 28, stone, "rock", front=(*look, None, 4)), box(-4.4, -9, 26.2, 4.4, -4, 28.2, light, "rock"), box(-4.2, -8.8, 28, 4.2, -2, 29.4, snow, "fur")]
    parts = [model("Golem_Body", body, pivot=(0, 0, 10)), model("Golem_Head", head, pivot=(0, -2.6, 23.6)), model("Golem_Jaw", [box(-3.4, -8.8, 19.8, 3.4, -3.2, 22, dark, "rock")], pivot=(0, -3.4, 21.6))]
    parts += limbs("Golem", "Leg", [box(0.8, -2.8, 4.8, 5.6, 2.8, 10.4, stone, "rock")], (3.2, 0, 9.8))
    parts += limbs("Golem", "Shin", [box(0.4, -3.4, 0, 6.2, 3.4, 5.2, light, "rock"), box(1.4, -4.2, 0, 5.4, -3, 2.4, dark, "rock")], (3.2, 0, 5))
    parts += limbs("Golem", "Arm", [box(7.6, -2.4, 13.6, 11.6, 2.4, 22, stone, "rock")], (9.4, 0, 21.4), "BA")
    parts += limbs("Golem", "Fore", [box(7, -3.2, 4.4, 12.6, 3.2, 14, light, "rock"), box(6.8, -3.6, 10.6, 12.8, 3.4, 12, "4f9fc4", "gem"), *(box(x, -4.2, 3.6, x + 1.6, -2.6, 6.8, dark, "rock") for x in (7.2, 9, 10.8))], (9.6, 0, 13.6), "BA")
    return parts


def scorpion():
    shell, dark, light, sting = "b5763a", "6f4322", "dba35a", "b8f04a"
    plate = (["dddddddd", "..l..l..", ".l....l.", "dddddddd", "..l..l..", ".l....l."], {"d": dark, "l": light})
    body = [box(-3.8, -4, 3.4, 3.8, 1, 7.6, shell, "scale", top=plate), box(-4.4, 0.6, 3.2, 4.4, 4.4, 7.4, shell, "scale", top=plate), box(-3.4, 4, 3.4, 3.4, 7, 6.8, dark, "scale", top=plate), box(-3.2, -3.6, 2.8, 3.2, 6, 3.6, light, "skin"), *(box(-0.5, y, 7.2, 0.5, y + 1, 8.6, BONE, "bone") for y in (-2.6, 0, 2.4))]
    look = (["............", ".YY.YY.YY...", ".YK.YK.KY...", "............", "dddddddddddd"], {"Y": "ff9a2a*", "K": INK, "d": dark})
    tail = [box(-1.7, 6.4, 4, 1.7, 9.6, 6.8, shell, "scale"), box(-1.6, 9, 5, 1.6, 12, 8.6, dark, "scale"), box(-1.5, 10.6, 8.2, 1.5, 13, 12, shell, "scale"), box(-1.4, 9.6, 11.6, 1.4, 12.2, 15, dark, "scale"), box(-1.3, 6.4, 13.6, 1.3, 10, 16, shell, "scale"),
            box(-1.7, 3, 13, 1.7, 6.8, 16.6, sting, "gem"), box(-0.7, 1.4, 11.8, 0.7, 3.4, 14.2, INK, "bone"), box(-0.4, 0.8, 10.6, 0.4, 1.8, 12.2, INK, "bone")]
    parts = [model("Scorpion_Body", body, pivot=(0, 0, 4.6)), model("Scorpion_Head", [box(-3, -6.6, 3.4, 3, -3.8, 6.8, shell, "scale", front=look)], pivot=(0, -4, 5)),
             model("Scorpion_Jaw", both(box(0.4, -7.8, 3, 1.6, -6.2, 4.6, dark, "bone")), pivot=(0, -6.4, 4)), model("Scorpion_Tail0", tail, pivot=(0, 6.6, 5))]
    parts += limbs("Scorpion", "Arm", [box(3, -6.4, 3.4, 6, -3.6, 5.6, shell, "scale"), box(5, -9.4, 3.2, 7.4, -5.6, 5.8, dark, "scale")], (3.4, -4, 4.6), "BA")
    parts += limbs("Scorpion", "Fore", [box(4.2, -12.6, 2.8, 8.6, -9, 6.6, shell, "scale", top=plate), box(6.8, -16.4, 3.2, 8.6, -12.4, 6, light, "bone"), box(4.2, -15.6, 3.4, 5.6, -12.4, 5.8, dark, "bone")], (6.2, -9, 4.6), "BA")
    return parts + crowd("Scorpion", ((-2, -1.6), (0.8, 0), (3.6, 1.8)), shell, dark, "scale", (3.6, 8.4), 5)


def bogling():
    skin, dark, belly, weed = "5d7f4a", "38502f", "a9b878", "7fae3c"
    warts = (["..d...d.....", ".d...ddd..d.", "...d..d.....", "d....d...dd.", "..dd......d."], {"d": dark})
    tummy = (["bbbbbbbb", "bbbbbbbb", "bbcbbcbb", ".bbbbbb."], {"b": belly, "c": "8a9a5c"})
    mouth = (["..................", "..................", "dddddddddddddddddd"], {"d": "24341c"})
    look = (["YYYY", "YKKY", "YKKY"], {"Y": "ffb02a*", "K": INK})
    body = [box(-4.6, -3.4, 4.4, 4.6, 4, 11.4, skin, "skin", front=tummy, back=warts, left=warts, right=warts), box(-5, -1.4, 9.6, 5, 4.6, 12, weed, "fur"), box(-4.8, 3.6, 5, -1, 5, 11, weed, "fur"), box(1, 3.8, 7, 3.6, 5, 11.4, dark, "fur")]
    head = [box(-5.2, -6, 12.4, 5.2, 2.6, 15.6, skin, "skin", front=mouth, top=warts, left=warts, right=warts), *both(box(2, -5.4, 15.2, 4.8, -2.4, 18, skin, "skin", front=look)), box(-4, -1.6, 15.4, 4, 4, 16.3, weed, "fur"), box(-1.6, -0.6, 16.2, 0.4, 1.4, 17.4, "f0c0d8", "plain"), box(-1.1, -0.1, 17.3, -0.1, 0.9, 18, "ffe07a", "plain"), box(-5.6, 0.6, 9.8, -4.4, 3, 15.4, weed, "fur")]
    parts = [model("Bogling_Body", body, pivot=(0, 0, 5)), model("Bogling_Head", head, pivot=(0, 1.6, 12.6)), model("Bogling_Jaw", [box(-4.9, -5.8, 10.6, 4.9, 1.6, 12.6, belly, "skin"), box(-4.2, -5.2, 12.5, 4.2, 0.4, 12.8, "a83e52", "plain")], pivot=(0, 1.4, 12.4))]
    parts += limbs("Bogling", "Leg", [box(2.2, -2.4, 2.4, 5.8, 3, 6, skin, "skin", right=warts)], (3.6, 0.4, 5.4))
    parts += limbs("Bogling", "Shin", [box(2.6, -0.6, 0.6, 5.2, 2, 3, dark, "skin"), box(2, -4.2, 0, 6.4, 1.8, 1, skin, "skin")], (3.8, 0.8, 2.8))
    parts += limbs("Bogling", "Arm", [box(4.6, -1.2, 6.8, 7, 1.4, 11.4, skin, "skin")], (5.4, 0, 10.8), "BA")
    parts += limbs("Bogling", "Fore", [box(4.8, -1.4, 2.8, 6.9, 1, 7, dark, "skin"), *(box(x, -2.4, 1.4, x + 0.8, -0.6, 3.4, skin, "skin") for x in (4.5, 5.6, 6.7))], (5.8, 0, 6.8), "BA")
    return parts


def snapper():
    stalk, leaf, vein, red = "5a8f3a", "3f7a34", "8cc65a", "c4365a"
    veins = (["..v..", "v.v.v", ".vvv.", "..v..", "v.v.v", ".vvv."], {"v": vein})
    spots = (["..r....r..", "r....r....", "...r....r.", ".r....r..."], {"r": red})
    gum = (["pppppppppppp", "pPPpppppPPpp", "pPppPPppPppp", "pppPPPPppppp", "pPppPPppppPp", "pppppppppppp"], {"p": red, "P": "f07a94"})
    body = [box(-1.6, -1.4, 0, 1.6, 1.8, 6, stalk, "skin"), box(-1.4, 0.6, 5.6, 1.4, 3.4, 11, stalk, "skin"), box(-1.3, -0.6, 10.4, 1.3, 2.4, 14.8, stalk, "skin"), *(box(s * 1.8 - 0.4, 1.4, z, s * 1.8 + 0.4, 2.2, z + 1, vein, "bone") for s, z in ((-1, 3), (1, 5.4), (-1, 8.4), (1, 11)))]
    teeth = [box(x - 0.45, -10.8, 14.2, x + 0.45, -10, 17, BONE, "bone") for x in (-4.4, -2.2, 0, 2.2, 4.4)]
    head = [box(-5.4, -10.4, 16.4, 5.4, 1, 20.4, leaf, "skin", top=spots, left=spots, right=spots, bottom=gum, front=(["..........", "Y..Y..Y..Y", "..........", "rrrrrrrrrr"], {"Y": "ffe04a*", "r": red})), box(-4.2, -8.6, 20.2, 4.2, -0.4, 21.6, leaf, "skin", top=spots), *teeth, *both(box(5.2, -8, 15, 5.9, -7.2, 17, BONE, "bone"), box(5.2, -4.6, 15, 5.9, -3.8, 17, BONE, "bone")),
            box(-0.6, -5, 21.4, 0.6, 0, 23, vein, "skin"), box(-2.6, -0.6, 21, 2.6, 2.4, 25, "e85a80", "fur"), box(-1.2, -1.2, 22.2, 1.2, -0.4, 24, "ffd84a", "glow")]
    low = [box(-5, -10, 12.6, 5, 1, 15.4, stalk, "skin", top=gum, left=spots, right=spots), *(box(x - 0.45, -10.4, 14.8, x + 0.45, -9.6, 17, BONE, "bone") for x in (-3.3, -1.1, 1.1, 3.3))]
    parts = [model("Snapper_Body", body, pivot=(0, 0, 0.5)), model("Snapper_Head", head, pivot=(0, 0.8, 16)), model("Snapper_Jaw", low, pivot=(0, 0.6, 15.2))]
    parts.append(model("Snapper_Tail0", [box(-2, -9.6, 0.4, 2, -1.4, 1.2, leaf, "skin", top=veins), box(-1.2, -12.4, 0.2, 1.2, -9.2, 0.9, vein, "skin")], pivot=(0, -1.4, 0.8)))
    parts.append(model("Snapper_Tail1", [box(-2, 1.6, 0.4, 2, 9, 1.2, leaf, "skin", top=veins), box(-1.2, 8.8, 0.2, 1.2, 12, 0.9, vein, "skin")], pivot=(0, 1.6, 0.8)))
    parts += limbs("Snapper", "Arm", [box(1.4, -2.2, 0.6, 9, 2.2, 1.4, leaf, "skin", top=veins), box(8.8, -1.4, 0.4, 12, 1.4, 1.1, vein, "skin"), box(3, 1.8, 1, 7, 5, 1.7, stalk, "skin", top=veins), box(2.4, -5.4, 0.8, 6, -2, 1.5, stalk, "skin", top=veins)], (1.5, 0, 1))
    return parts


def shellback():
    shell, dark, light, meat, claw = "3f7f9c", "28526a", "8fd8e4", "d9764a", "e89a5a"
    swirl = (["LLLLLLLLLLLL", "L..........L", "L.dddddddd.L", "L.d......d.L", "L.d.LLLL.d.L", "L.d.L..L.d.L", "L.d.LL...d.L", "L.d....dd..L", "L.ddddd....L", "L.........LL"], {"L": light, "d": dark})
    body = [box(-4, -4.4, 2.6, 4, 3, 5.6, meat, "scale"), box(-6.4, -3, 5, 6.4, 6.6, 13, shell, "scale", left=swirl, right=swirl), box(-5.4, -4.4, 6, 5.4, -2.8, 12, light, "scale"), box(-4.8, -1, 12.6, 4.8, 6, 15.4, shell, "scale"), box(-3, 1.4, 15, 3, 6.6, 17.2, dark, "scale"), box(-1.4, 4, 16.8, 1.4, 7.4, 18.4, light, "bone"),
            box(-5, 6.2, 5.6, 5, 9, 11.4, dark, "scale"), *(box(x - 0.7, y, z, x + 0.7, y + 1.4, z + 1.8, BONE, "bone") for x, y, z in ((-4, -1.6, 12.8), (4, -1.6, 12.8), (0, -1.6, 14.8), (-5.4, 4.6, 12.8), (5.4, 4.6, 12.8))),
            box(-6.8, 2, 11.6, -4, 5.4, 13.8, "6fae5a", "fur"), box(3.4, 5.4, 9, 6.8, 7.4, 12, "e8a0b8", "skin")]
    head = [box(-2.8, -7, 2.8, 2.8, -4, 5.8, meat, "scale", front=(["........", "........", "..kkkk..", "........"], {"k": "6a2c18"})), *both(box(1, -6.6, 5.6, 1.8, -5.8, 8.4, meat, "scale"), box(0.7, -7, 8.2, 2.1, -5.4, 9.8, INK, "gem", front=(["Y.", ".."], {"Y": "fff0b0*"})), box(1.8, -8.6, 3.4, 2.3, -6.8, 3.9, claw, "bone"))]
    parts = [model("Shellback_Body", body, pivot=(0, 0, 4)), model("Shellback_Head", head, pivot=(0, -4, 4.2))]
    big, small = [box(3.4, -7, 3, 6.4, -3.6, 5.6, meat, "scale"), box(3, -12, 2, 8.4, -6.6, 7.6, claw, "scale"), box(5.8, -16.6, 2.6, 8.4, -11.8, 7, claw, "bone"), box(3, -15.6, 2.8, 4.8, -11.8, 6.2, meat, "bone")], [box(-6, -6.4, 3, -3.4, -3.6, 5.2, meat, "scale"), box(-6.6, -10, 2.6, -3.4, -6, 5.8, claw, "scale"), box(-6.6, -13, 3, -5.2, -9.8, 5.4, claw, "bone"), box(-4.6, -12.4, 3, -3.4, -9.8, 5.2, meat, "bone")]
    parts += [model("Shellback_ArmA", big, pivot=(3.6, -4, 4.4)), model("Shellback_ArmB", small, pivot=(-3.6, -4, 4.2))]
    return parts + crowd("Shellback", ((-1.8, -1.4), (1, 0.2), (3.6, 1.8)), meat, claw, "scale", (3.8, 9), 4.6)


def sporeling():
    stem, dark, cap, glow = "d8ccb4", "a3957a", "6a3f9a", "b07aff"
    dots = (["....gg......", ".gg.gg...gg.", ".gg......gg.", ".....gg.....", "..g..gg..g..", ".........gg.", ".ggg.....gg.", ".ggg..g....."], {"g": "d8b0ff*"})
    gills = (["dldldldldldl"] * 12, {"d": "4a2f6a", "l": "c49af0*"})
    look = (["............", ".kkk....kkk.", ".kVk....kVk.", ".kVk....kVk.", "............", "....kkkk....", "...kkkkkk..."], {"k": "1c1226", "V": "e6c8ff*"})
    body = [box(-3.2, -2.8, 3, 3.2, 2.8, 9, stem, "skin", front=(["d......d", "..d.....", ".....d..", ".d....d."], {"d": dark})), box(-3.8, -3.4, 2.4, 3.8, 3.4, 5, dark, "skin"), box(-4.4, -4, 8.2, 4.4, 4, 9.6, "efe6d2", "cloth")]
    head = [box(-3, -3, 9.4, 3, 2.8, 14.4, stem, "skin", front=(*look, None, 0)), box(-7.6, -7.4, 14, 7.6, 7.4, 17.6, cap, "skin", front=dots, left=dots, right=dots, back=dots, bottom=gills, top=dots), box(-5.8, -5.8, 17.4, 5.8, 5.8, 20.6, cap, "skin", front=dots, left=dots, right=dots, back=dots, top=dots), box(-3, -3, 20.4, 3, 3, 22.2, glow, "skin", top=dots),
            box(5, 3, 17.4, 6.4, 4.4, 19, stem, "plain"), box(4, 2, 18.8, 7.4, 5.4, 20.6, glow, "glow")]
    parts = [model("Sporeling_Body", body, pivot=(0, 0, 3)), model("Sporeling_Head", head, pivot=(0, 0, 9.6))]
    parts += limbs("Sporeling", "Leg", [box(0.6, -1.6, 0, 3.2, 1.6, 3.2, dark, "skin"), box(0.4, -2.8, 0, 3.4, 1.8, 1, stem, "skin")], (1.9, 0, 3))
    parts += limbs("Sporeling", "Arm", [box(3.2, -1, 4.8, 5.2, 1, 8.6, stem, "skin"), box(3.1, -1.2, 3, 5.4, 1.2, 5.2, glow, "skin")], (3.8, 0, 8), "BA")
    return parts


def shardling():
    rose, violet, pale, rock = "d85ac0", "8a5ae0", "ffc8f4", "5a5068"
    core = (["...kk...", "..kWWk..", ".kWPPWk.", ".kPWWPk.", "..kPPk..", "...kk..."], {"k": "3a2450", "W": "ffffff*", "P": "ff9af0*"})
    look = (["............", ".kkkk..kkkk.", ".kWWk..kWWk.", "..kk....kk..", "............", "............"], {"k": "2c1a40", "W": "fff0ff*"})
    body = [box(-3.4, -2.6, 6, 3.4, 2.6, 13.6, violet, "gem", front=(*core, None, 0)), box(-2.8, -2.2, 5, 2.8, 2.2, 6.6, rock, "rock"), *both(box(3, -1.6, 11.6, 5.8, 1.8, 15, rose, "gem"), box(4, -0.8, 14.6, 5.8, 1, 18.4, pale, "gem")), box(-1.6, 2, 9, 1.6, 4.6, 17.6, rose, "gem"), box(-3, 2.2, 8, -1.2, 4, 13.4, pale, "gem"), box(1.4, 2.2, 8.6, 3, 4, 15, violet, "gem")]
    head = [box(-2.7, -3, 14, 2.7, 2.2, 18.6, rose, "gem", front=(*look, None, 0)), box(-1.2, -1.4, 18.2, 1.2, 1.2, 23, pale, "gem"), box(-2.8, -0.8, 18.2, -1, 1.4, 20.8, violet, "gem"), box(1, -1, 18.2, 2.8, 1, 21.4, violet, "gem")]
    parts = [model("Shardling_Body", body, pivot=(0, 0, 6)), model("Shardling_Head", head, pivot=(0, 0, 14))]
    parts += limbs("Shardling", "Leg", [box(0.6, -1.5, 3, 3.2, 1.5, 6.6, rock, "rock")], (1.9, 0, 6))
    parts += limbs("Shardling", "Shin", [box(0.5, -1.7, 0.6, 3.3, 1.8, 3.4, violet, "gem"), box(0.8, -3, 0, 3, 1.4, 1.2, rock, "rock")], (1.9, 0, 3.2))
    parts += limbs("Shardling", "Arm", [box(3.8, -1.2, 8, 6, 1.2, 12, rock, "rock")], (4.8, 0, 11.6), "BA")
    parts += limbs("Shardling", "Fore", [box(3.6, -1.6, 4.4, 6.4, 1.4, 8.4, rose, "gem"), box(4.1, -1.2, 1, 5.9, 0.6, 4.8, pale, "gem"), box(4.6, -0.8, -1, 5.4, 0.2, 1.4, "ffffff", "gem")], (5, 0, 8), "BA")
    return parts


def frostling():
    ice, deep, pale, white = "8fd0ea", "4f93bf", "c8f0fc", "f4fcff"
    frost = (["w..w...w..w.", ".w...w...w..", "...w...w...w", "w....w....w.", "..w.....w..."], {"w": white})
    look = (["............", "............", ".kkkk..kkkk.", ".kWWk..kWWk.", ".kkWk..kWkk.", "............", "...kkkkkk...", "............"], {"k": "173a56", "W": "eaffff*"})
    body = [box(-3, -2.2, 8, 3, 2.2, 15.4, ice, "gem", front=frost, back=frost), box(-3.8, -2.8, 13.4, 3.8, 2.8, 16, white, "fur"), box(-3.3, -2.5, 8.4, 3.3, 2.5, 9.8, deep, "gem"), *both(box(3.4, -1.4, 15, 5.2, 1.4, 18, pale, "gem"))]
    head = [box(-3, -3, 16, 3, 2.6, 21, ice, "gem", front=(*look, None, 0), left=frost, right=frost, back=frost), box(-3.4, -3.4, 20.2, 3.4, 3, 21.6, white, "fur"), *(box(x - 0.6, y - 0.6, 21.4, x + 0.6, y + 0.6, 21.4 + h, pale, "gem") for x, y, h in ((-2.4, -2.2, 2.4), (0, -2.6, 3.8), (2.4, -2.2, 2.4), (-2.4, 1.6, 1.8), (2.4, 1.6, 1.8))), box(-1.6, -3.4, 13.8, 1.6, -2.4, 16.2, white, "fur"), box(-0.8, -3.2, 12.2, 0.8, -2.4, 14, pale, "gem")]
    parts = [model("Frostling_Body", body, pivot=(0, 0, 9)), model("Frostling_Head", head, pivot=(0, 0, 16.2))]
    for n, (x, y, long) in enumerate(((-2.2, -1.4, 6), (0, -1.6, 7.6), (2.2, -1.4, 5.4), (-2.2, 1.4, 5), (0, 1.6, 6.6), (2.2, 1.4, 6))):
        parts.append(model(f"Frostling_Tail{n}", [box(x - 1.1, y - 0.8, 8.4 - long * 0.5, x + 1.1, y + 0.8, 8.5, ice if n % 2 else pale, "gem"), box(x - 0.6, y - 0.45, 8.4 - long, x + 0.6, y + 0.45, 8.5 - long * 0.5, pale if n % 2 else white, "gem")], pivot=(x, y, 8.5)))
    parts += limbs("Frostling", "Arm", [box(3.4, -1, 10.6, 5.2, 1, 15.6, deep, "gem")], (4.2, 0, 15), "BA")
    parts += limbs("Frostling", "Fore", [box(3.2, -1.3, 7, 5.4, 1.2, 11, ice, "gem"), *(box(x, -1.2, 4.2, x + 0.6, -0.5, 7.2, white, "gem") for x in (3.2, 4, 4.8)), box(3, -1.5, 9.8, 5.6, 1.4, 11, white, "fur")], (4.3, 0, 10.8), "BA")
    return parts


def emberling():
    crust, dark, hot, bright = "3d3034", "241b1e", "ff7a22", "ffd85a"
    crack = (["..o....o..", ".oYo..o...", "..o.ooYo..", "o....oYo.o", "Yo..o.o.oY", "o..oYo...o", "...o......"], {"o": "ff6a1c*", "Y": "ffd05a*"})
    look = (["............", ".YY......YY.", ".YWY....YWY.", "..YY....YY..", "............", ".oOoOoOoOoo.", ".oYYYYYYYYo.", "..oYYYYYYo..", "...oooooo..."], {"Y": "ffd85a*", "W": "ffffff*", "o": "ff6a1c*", "O": dark})
    body = [box(-4.6, -4.4, 2.4, 4.6, 4.4, 10, crust, "rock", front=(*look, None, 0), left=crack, right=crack, back=crack), box(-3.8, -3.6, 9.6, 3.8, 3.8, 11.4, dark, "rock", top=crack), box(-5.2, 0, 4, -4.2, 3.4, 8, dark, "rock"), box(4.2, -2.6, 3.4, 5.2, 1.4, 6.6, dark, "rock"), box(-4, 4, 3.6, 3, 5.2, 8, dark, "rock")]
    parts = [model("Emberling_Body", body, pivot=(0, 0, 3))]
    for n, (x, y, h, colour) in enumerate(((-2, 0.4, 4.6, hot), (0.4, 1.6, 6.4, bright), (2.2, -0.4, 4, hot), (0, -1.4, 3.2, bright))):
        parts.append(model(f"Emberling_Tail{n}", [box(x - 1.3, y - 1.3, 11, x + 1.3, y + 1.3, 11 + h * 0.5, hot, "glow"), box(x - 0.8, y - 0.8, 11 + h * 0.45, x + 0.8, y + 0.8, 11 + h * 0.8, colour, "glow"), box(x - 0.4, y - 0.4, 11 + h * 0.75, x + 0.4, y + 0.4, 11 + h, bright, "glow")], pivot=(x, y, 11)))
    parts += limbs("Emberling", "Leg", [box(1, -1.6, 0, 3.8, 1.8, 2.8, dark, "rock"), box(0.8, -2.8, 0, 4, 0, 1.2, crust, "rock")], (2.4, 0, 2.6))
    parts += limbs("Emberling", "Arm", [box(4.4, -1.2, 3, 6.8, 1.2, 6.4, crust, "rock"), box(4.6, -1.4, 1.6, 7, 1.2, 3.6, hot, "lava")], (4.8, 0, 6), "BA")
    return parts


NATIVES = (boar, stump, hornet, wolf, golem, scorpion, bogling, snapper, shellback, sporeling, shardling, frostling, emberling)
