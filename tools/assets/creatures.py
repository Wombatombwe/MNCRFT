"""Enemies and gnomes out of boxes. They look towards -Y; units are sixteenths of a metre.
Parts named Body, Head, Jaw, Lid, Hang, Sack, Tail, Leg, Shin, Arm, Fore and Tip are joints which the game moves (SiegeView.cs).
Legs and arms on opposite sides swing in turn: letters A and B."""
import math

from voxel import both, box, model, twin

BONE = "d6ccb4"


def limbs(name, part, boxes, pivot, letters="AB"):
    """The boxes are given for the right side (+X)."""
    return [model(f"{name}_{part}{letters[0]}", [twin(b) for b in boxes], pivot=(-pivot[0], *pivot[1:])),
            model(f"{name}_{part}{letters[1]}", boxes, pivot=pivot)]


def crawler():
    shell, hide, leg, dark = "54407a", "6d5590", "33294a", "221b33"
    marks = (["..m....m..", ".mm....mm.", "..m.mm.m..", "....mm....", "...m..m...", "..m....m.."], {"m": "8f6bc2"})
    body = [box(-4, 1, 5.5, 4, 10, 12, shell, "scale", top=marks), box(-3.4, 1.8, 11.8, 3.4, 9, 12.8, hide, "scale", top=marks), box(-3, -4.2, 6, 3, 1.4, 10.8, hide, "fur"),
            box(-2.4, 9.8, 6.6, 2.4, 11, 10.6, shell, "scale")]
    for y, h in ((-2.6, 1.6), (0, 2), (3, 2.4), (6, 2)):
        z = 10.6 if y < 1 else 12.6
        body += [box(-0.75, y, z, 0.75, y + 1.7, z + h * 0.6, BONE, "bone"), box(-0.4, y + 0.6, z + h * 0.5, 0.4, y + 1.9, z + h, BONE, "bone")]
    face = (["..............", ".ww..o..o..ww.", ".wwd......dww.", "..dYYd..dYYd..", "..dYKd..dKYd..", "..dYKd..dKYd..", "...dd....dd...", ".o..........o.", "....d.dd.d....", "..............", ".............."],
            {"d": dark, "Y": "ffc23c*", "K": "1a0f08", "o": "ff8a2a*", "w": "8f6bc2"})
    parts = [model("Crawler_Body", body, pivot=(0, 1, 7)),
             model("Crawler_Head", [box(-3.5, -9.4, 5.4, 3.5, -4, 10.9, shell, "fur", front=face), box(-3, -9, 10.8, 3, -4.6, 11.5, hide, "fur")], pivot=(0, -4, 7.4)),
             model("Crawler_Jaw", both(box(0.9, -10.8, 4.6, 2.4, -8.6, 6.2, dark, "skin"), box(1.2, -12.2, 3.8, 2.2, -10.6, 5.6, BONE, "bone"), box(0.6, -12.8, 3.4, 1.5, -11.9, 4.6, BONE, "bone")), pivot=(0, -8.4, 5.6))]
    for n, y in enumerate((-3, 0.4, 4)):
        d = (n - 1) * 1.4
        boxes = [box(2.6, y - 0.8, 7.4, 6.6, y + 0.8, 9, leg, "fur"), box(5.6, y - 1 + d * 0.4, 7.8, 7.6, y + 1 + d * 0.4, 9.8, hide, "scale"),
                 box(6, y - 0.7 + d * 0.6, 3.4, 7.4, y + 0.7 + d * 0.6, 8, leg, "fur"), box(6.3, y - 0.5 + d * 0.8, 0.8, 7.3, y + 0.5 + d * 0.8, 3.6, dark, "fur"), box(6.5, y - 0.3 + d * 0.8, 0, 7.1, y + 0.3 + d * 0.8, 1, BONE, "bone")]
        for side in (-1, 1):
            letter = "AB"[(n + (side > 0)) % 2]
            parts.append(model(f"Crawler_Leg{letter}{n * 2 + (side > 0)}", boxes if side > 0 else [twin(b) for b in boxes], pivot=(side * 2.8, y, 8.2)))
    return parts


def spitter():
    skin, dark, belly, sack = "5f8a42", "41652f", "a3b56a", "c4e23c"
    tummy = (["bbbbbbbbbb", "bbbbbbbbbb", "cccccccccc", "bbbbbbbbbb", "bbbbbbbbbb", "cccccccccc", "bbbbbbbbbb", ".bbbbbbbb."], {"b": belly, "c": "8a9c55"})
    spots = (["..d....d..", ".dd...ddd.", "......dd..", "...d......", "..ddd...d.", "...d...dd.", ".......d.."], {"d": dark})
    trunk = [box(-3.4, -2.4, 8.6, 3.4, 2.6, 16.6, skin, "skin", front=(*tummy, None, 7), back=spots, left=spots, right=spots), box(-3.8, -2.7, 8.2, 3.8, 2.9, 10, dark, "leather", front=(["yyy", "yKy", "yyy"], {"y": "d2a63c", "K": "5a3f14"}))]
    trunk += [box(x, 2.4, z, x + 1.4, 3.5, z + 1.4, dark) for x, z in ((-2.6, 14.4), (0.8, 15), (-0.8, 12.6), (1.6, 11.4), (-2.8, 11.2))]
    muzzle = (["..................", "..................", "..................", "...n..........n...", "..................", "dddddddddddddddddd"], {"n": "24381a", "d": "2d4720"})
    look = (["bbbbb", "YYKKb", "YYKKY", "YYKKY"], {"b": "2d4720", "Y": "ffc84a*", "K": "140d06"})
    head = [box(-4.5, -5.6, 17.6, 4.5, 2.6, 20.9, skin, "skin", front=muzzle, back=spots, top=spots), box(-4, -4.4, 20.6, 4, 2.2, 21.6, skin, "skin", top=spots),
            *both(box(1.5, -5.2, 20.6, 4.1, -2.2, 23, skin, "skin", front=look), box(1.2, -5.5, 22.6, 4.4, -2, 23.4, dark), box(4.4, -1.4, 18.6, 5.8, -0.4, 21.6, dark, "scale"), box(5.7, -0.9, 19.4, 7, 0, 22.4, dark, "scale")),
            *(box(-0.4, y, 21.4, 0.4, y + 1.5, 21.4 + h, dark, "scale") for y, h in ((-2, 1.2), (-0.2, 1.8), (1.4, 1.2)))]
    jaw = [box(-4.2, -5.3, 16, 4.2, 1.6, 17.7, belly, "skin"), box(-3.7, -4.9, 17.6, 3.7, 0, 17.9, "a8404a", "plain"),
           *both(box(3.2, -5.5, 17.2, 3.9, -4.8, 18.8, BONE, "bone"), box(1.4, -5.5, 17.2, 2, -4.9, 18.3, BONE, "bone"))]
    parts = [model("Spitter_Body", trunk, pivot=(0, 0.6, 9.4)), model("Spitter_Head", head, pivot=(0, 0, 17.8)), model("Spitter_Jaw", jaw, pivot=(0, 1, 17.6)),
             model("Spitter_Sack", [box(-2.5, -4.4, 12.6, 2.5, -2.2, 16.2, sack, "gem"), box(-1.8, -4.9, 13.3, 1.8, -4.2, 15.6, "ecff8a", "gem")], pivot=(0, -2, 15.4)),
             model("Spitter_Tail0", [box(-1.6, 2.4, 8.6, 1.6, 5.6, 11, skin, "skin"), box(-1.1, 5.4, 7.8, 1.1, 8.4, 9.6, skin, "skin"), box(-0.7, 8.2, 7.2, 0.7, 10.8, 8.6, dark)], pivot=(0, 2.4, 9.8))]
    parts += limbs("Spitter", "Leg", [box(0.8, -1.2, 4.8, 3.2, 1.6, 9.4, skin, "skin")], (2, 0.4, 9))
    parts += limbs("Spitter", "Shin", [box(1, -0.6, 1, 2.9, 1.4, 5.2, dark), box(0.7, -2.8, 0, 3.3, 1.6, 1.3, skin, "skin"), *(box(x, -3.7, 0, x + 0.7, -2.6, 0.8, dark) for x in (0.8, 1.7, 2.6))], (2, 0.2, 5))
    parts += limbs("Spitter", "Arm", [box(3.4, -1, 12.4, 5, 1, 16, skin, "skin")], (4.1, 0, 15.4), "BA")
    parts += limbs("Spitter", "Fore", [box(3.5, -0.9, 9, 4.9, 0.9, 12.6, dark), box(3.2, -1.2, 7.8, 5.2, 1.1, 9.4, skin, "skin"), *(box(x, -1.8, 7, x + 0.5, -0.9, 8.4, BONE, "bone") for x in (3.3, 4, 4.7))], (4.2, 0, 12.4), "BA")
    return parts


def brute():
    rock, light, moss = "6f6a66", "8c867f", "5f8238"
    core = (["..kkkkkk..", ".kkOOOOkk.", ".kOYYYYOk.", "kkOYWWYOkk", "kkOYWWYOkk", ".kOYYYYOk.", ".kkOOOOkk.", "..kkkkkk.."], {"k": "2e2a29", "O": "ff7a22*", "Y": "ffb63c*", "W": "fff0a8*"})
    trunk = [box(-4.2, -2.8, 11, 4.2, 2.8, 16, rock, "rock"), box(-7, -4, 15.4, 7, 4, 24.6, rock, "lava", front=(*core, None, 6)), box(-6, 3.8, 17, 6, 5.2, 25.4, light, "rock"),
             *both(box(5, -4.4, 22.2, 10.4, 4.4, 26, light, "rock")), box(-10.6, -3.4, 25.8, -5.4, 3.6, 26.7, moss, "fur"), box(-10.8, -4.6, 24.9, -8.6, -1, 26, moss, "fur"), box(6, -0.6, 25.8, 9.6, 4.6, 26.6, moss, "fur"),
             box(1, 2.6, 25.2, 4.6, 5.4, 26, moss, "fur")]
    look = (["............", "............", "kkkkk..kkkkk", ".kOYk..kYOk.", ".kkkk..kkkk.", ".....kk.....", ".....kk.....", "............"], {"k": "2e2a29", "O": "ff8a2a*", "Y": "ffd86a*"})
    head = [box(-3, -7.6, 22.8, 3, -2.4, 28.2, rock, "rock", front=look), box(-3.4, -8.2, 26.8, 3.4, -4.4, 28.4, light, "rock"),
            *both(box(2.8, -5.8, 26.6, 4.8, -4.2, 28.2, BONE, "bone"), box(3.8, -5.7, 28, 4.9, -4.3, 30, BONE, "bone"), box(3.9, -6.3, 29.8, 4.6, -5.1, 31, BONE, "bone"))]
    jaw = [box(-3.3, -8.2, 21.2, 3.3, -3, 23, light, "rock"), *both(box(1.8, -8.7, 22, 2.7, -7.9, 24.6, BONE, "bone"))]
    parts = [model("Brute_Body", trunk, pivot=(0, 0, 11.5)), model("Brute_Head", head, pivot=(0, -2.6, 24.6)), model("Brute_Jaw", jaw, pivot=(0, -3.4, 22.6))]
    parts += limbs("Brute", "Leg", [box(1, -2.4, 5.6, 5.4, 2.4, 11.8, rock, "rock")], (3.2, 0, 11.2))
    parts += limbs("Brute", "Shin", [box(1.2, -2.1, 1.6, 5.2, 2.2, 6, rock, "rock"), box(0.7, -3.6, 0, 5.7, 2.8, 2.4, light, "rock")], (3.2, 0, 5.8))
    parts += limbs("Brute", "Arm", [box(7.4, -2.2, 14, 11, 2.2, 23, rock, "rock")], (9, 0, 22), "BA")
    knuckles = [box(x, -4.2, 5.2, x + 1.5, -3, 7.6, rock, "rock") for x in (7, 8.7, 10.4)]
    parts += limbs("Brute", "Fore", [box(7.1, -2.5, 8.6, 11.3, 2.5, 14.4, light, "lava"), box(6.6, -3.3, 4, 11.9, 3, 9.4, light, "rock"), *knuckles], (9.2, 0, 14), "BA")
    return parts


def flyer():
    fur, dark, skin, light = "6a4a72", "3a2a44", "b8506e", "8f6a92"
    chest = (["..ll..", ".llll.", "llllll", "llllll", ".llll."], {"l": light})
    body = [box(-2.5, -2, 3, 2.5, 3.6, 7.6, fur, "fur", front=chest), box(-2.1, 3.4, 3.6, 2.1, 4.6, 7, fur, "fur"), *both(box(0.8, 0, 1.6, 1.7, 1, 3.2, dark, "skin"), box(0.6, -1, 1, 1.1, 0.8, 1.8, BONE, "bone"), box(1.4, -1, 1, 1.9, 0.8, 1.8, BONE, "bone"))]
    look = (["............", ".dd......dd.", ".Ydd....ddY.", ".YKKd..dKKY.", ".YKKY..YKKY.", "..YY....YY..", ".....pp.....", "....pppp....", "....KppK...."], {"d": dark, "Y": "ffd84a*", "K": "140d06", "p": skin})
    ear = (["....", ".pp.", ".pp.", ".pp.", ".pp.", ".pp.", "...."], {"p": skin})
    head = [box(-3, -6.6, 4.6, 3, -1.8, 9.2, fur, "fur", front=(*look, None, 0)), box(-0.9, -7.2, 5.4, 0.9, -6.4, 6.6, skin, "skin"), *both(box(1, -4.4, 9, 3, -3.4, 12.6, fur, "fur", front=ear), box(1.4, -4.3, 12.5, 2.6, -3.5, 13.6, dark, "fur"), box(0.7, -6.8, 3.6, 1.2, -6.3, 5, BONE, "bone"))]
    parts = [model("Flyer_Body", body, pivot=(0, 0, 5)), model("Flyer_Head", head, pivot=(0, -2, 6.6)), model("Flyer_Jaw", [box(-1.8, -6.2, 4, 1.8, -2.4, 4.8, dark, "fur")], pivot=(0, -2.6, 4.6)),
             model("Flyer_Tail0", [box(-0.5, 4.4, 4.8, 0.5, 9, 5.6, dark, "skin"), box(-1.3, 8.8, 4.9, 1.3, 10.4, 5.5, skin, "skin"), box(-0.6, 10.3, 4.9, 0.6, 11.4, 5.5, skin, "skin")], pivot=(0, 4.2, 5.2))]
    parts += limbs("Flyer", "Arm", [box(2.2, -2.8, 5.8, 8, -1.6, 6.8, dark, "fur"), box(2.3, -1.7, 6, 4.4, 4.4, 6.4, skin, "skin"), box(4.8, -1.7, 6, 7.4, 5.4, 6.4, skin, "skin"), box(4.3, -1.7, 5.9, 4.9, 6, 6.6, dark, "skin"), box(7.3, -1.8, 5.9, 8, 6.4, 6.6, dark, "skin"), box(7.2, -3.8, 6.1, 7.8, -2.7, 6.7, BONE, "bone")], (2.2, 0, 6.2))
    parts += limbs("Flyer", "Tip", [box(8, -2.7, 5.9, 13.4, -1.8, 6.6, dark, "fur"), box(8, -1.9, 6, 10.2, 4.8, 6.4, skin, "skin"), box(10.6, -1.9, 6, 12.6, 3.2, 6.4, skin, "skin"), box(10.1, -1.9, 5.9, 10.7, 5, 6.6, dark, "skin"), box(12.6, -1.9, 6, 14.2, 1, 6.4, skin, "skin"), box(13.3, -2.3, 5.9, 14.8, -1.5, 6.5, dark, "skin")], (7.8, 0, 6.2))
    return parts


def blaster():
    skin, dark, cloth, wood, hoop = "b0713f", "6b4022", "4f5a6e", "8f5f35", "565b66"
    vest = (["cccs..sccc", "cccs..sccc", "ccccsscccc", "cccccccccc", "cccccccccc", "cccccccccc"], {"c": cloth, "s": "39424f"})
    body = [box(-3, -2, 5.4, 3, 2, 11.6, skin, "skin", front=(*vest, None, 1), left=(["cccc"] * 7, {"c": cloth}), right=(["cccc"] * 7, {"c": cloth})), box(-3.3, -2.3, 5.2, 3.3, 2.3, 6.8, dark, "leather", front=(["yy", "yy"], {"y": "d2a63c"})),
            *both(box(1.6, -2.4, 6.6, 2.4, 2.4, 11.7, "5a3a22", "leather"))]
    look = (["..............", "dddd......dddd", ".ddddd..ddddd.", ".YYYYd..dYYYY.", ".YYKKY..YKKYY.", ".YYKKY..YKKYY.", "..............", "..............", ".MWMWMMWMMWMW.", ".MMMMMMMMMMMM."], {"d": dark, "Y": "ffd24a*", "K": "140d06", "M": "4a1c14", "W": BONE})
    inner = (["......", "pppppp", ".pppp."], {"p": "d88a5a"})
    head = [box(-3.6, -4.4, 11.8, 3.6, 2, 17.2, skin, "skin", front=(*look, None, 0)), box(-0.8, -6, 13.2, 0.8, -4.2, 14.8, "c97f4a", "skin"), box(-0.7, -5.4, 14.6, 0.7, -4.2, 15.4, "c97f4a", "skin"),
            *both(box(3.5, -1.2, 13.4, 6, -0.4, 16.2, skin, "skin", front=inner), box(5.8, -1, 14.6, 7.8, -0.2, 16.8, skin, "skin"), box(7.6, -0.8, 15.8, 8.8, -0.1, 17.4, skin, "skin")),
            box(-1.4, -2, 17, 1.4, 1, 18, dark, "hair"), box(-0.7, -1.2, 17.8, 0.7, 1.6, 19.2, dark, "hair")]
    skull = (["..rrrrrr..", ".rrrrrrrr.", "rrWWWWWWrr", "rWWWWWWWWr", "rWKKWWKKWr", "rWKKWWKKWr", "rrWWKKWWrr", ".rWWWWWWr.", "..rWKWKr..", "...rrrr..."], {"r": "b5301f", "W": "ece4d2", "K": "22100c"})
    keg = [box(-3.8, 2.4, 4.6, 3.8, 9.6, 15, wood, "wood", back=skull), *both(box(3.7, 3.2, 5.2, 4.4, 8.8, 14.4, wood, "wood")), box(-3, 9.5, 5.2, 3, 10.1, 14.4, wood, "wood", back=skull),
           *(box(-4.6, 2.2, z, 4.6, 10.3, z + 1, hoop, "metal") for z in (5.8, 12.8)), box(-1, 5, 15, 1, 7, 15.7, hoop, "metal"), box(-0.3, 5.7, 15.6, 0.3, 6.3, 17.6, "c9b48a", "plain")]
    parts = [model("Blaster_Body", body, pivot=(0, 0, 5.6)), model("Blaster_Head", head, pivot=(0, -0.8, 12)), model("Blaster_Tail0", keg, pivot=(0, 2, 9)),
             model("Blaster_Fuse", [box(-0.9, 5.1, 17.4, 0.9, 6.9, 19.2, "ff9a2e", "glow"), box(-0.5, 5.5, 19, 0.5, 6.5, 20.6, "fff0a8", "glow")], pivot=(0, 6, 17.4))]
    parts += limbs("Blaster", "Leg", [box(0.5, -1.4, 2.8, 2.9, 1.4, 5.8, cloth, "cloth")], (1.7, 0, 5.4))
    parts += limbs("Blaster", "Shin", [box(0.7, -1.2, 0.8, 2.7, 1.2, 3, skin, "skin"), box(0.4, -2.8, 0, 3, 1.5, 1.4, dark, "leather")], (1.7, 0, 2.9))
    parts += limbs("Blaster", "Arm", [box(3, -1.1, 8, 5, 1.1, 11.4, skin, "skin")], (4, 0, 10.8), "BA")
    parts += limbs("Blaster", "Fore", [box(3.1, -1, 5.6, 4.9, 1, 8.2, skin, "skin"), box(2.9, -1.3, 4.4, 5.1, 1.2, 6, dark, "leather")], (4, 0, 8.1), "BA")
    return parts


def shade():
    """Night itself: an empty hood, long claws, a torn robe for legs."""
    cloth, light, pale = "372d52", "4c3f70", "6a5a9a"
    robe = [box(-3.2, -2.1, 8, 3.2, 2.1, 17.6, cloth, "cloth"), box(-3.9, -2.7, 14.6, 3.9, 2.7, 18, light, "cloth"), box(-3.5, -2.4, 10.4, 3.5, 2.4, 11.4, pale, "cloth", front=(["vv", "vv"], {"v": "c08aff*"}))]
    parts = [model("Shade_Body", robe, pivot=(0, 0, 10))]
    for n, (x, y, long) in enumerate(((-2.4, -1.5, 5), (0, -1.6, 6.6), (2.4, -1.5, 4.4), (-2.4, 1.5, 6.2), (0, 1.6, 4.8), (2.4, 1.5, 6.6))):
        parts.append(model(f"Shade_Tail{n}", [box(x - 1.2, y - 0.5, 8.4 - long * 0.6, x + 1.2, y + 0.5, 8.6, cloth, "cloth"), box(x - 0.8, y - 0.35, 8.4 - long, x + 0.6, y + 0.35, 8.5 - long * 0.6, light, "cloth"), box(x - 0.4, y - 0.25, 8.4 - long * 1.25, x + 0.2, y + 0.25, 8.5 - long, pale, "cloth")], pivot=(x, y, 8.5)))
    void = (["..............", "...kkkkkkkk...", "..kkkkkkkkkk..", ".kkkkkkkkkkkk.", ".kVkkkkkkkkVk.", ".kVVkkkkkkVVk.", ".kkVWkkkkWVkk.", ".kkkVkkkkVkkk.", ".kkkkkkkkkkkk.", ".kkkkkkkkkkkk.", "..kkkkkkkkkk..", "..kkkkkkkkkk.."], {"k": "07060c", "V": "c98aff*", "W": "f6e0ff*"})
    hood = [box(-3.6, -3.4, 18, 3.6, 3.4, 24.6, cloth, "cloth", front=(*void, None, 1)), box(-4, -4, 23.6, 4, 3.6, 25.4, light, "cloth"), *both(box(3.2, -4, 18, 4, -1, 24, light, "cloth")),
            box(-2, 1, 25.2, 2, 4.4, 26.6, cloth, "cloth"), box(-1.1, 3.6, 24.6, 1.1, 6, 25.8, cloth, "cloth")]
    parts.append(model("Shade_Head", hood, pivot=(0, 0.4, 18)))
    parts += limbs("Shade", "Arm", [box(3.6, -1.3, 12, 6, 1.3, 17.6, cloth, "cloth")], (4.6, 0, 17), "BA")
    parts += limbs("Shade", "Fore", [box(3.4, -1.7, 8.6, 6.2, 1.7, 12.4, light, "cloth"), box(4, -0.8, 7.4, 5.6, 0.8, 8.8, "15101f", "skin"), *(box(x, -1.5, 4.4, x + 0.5, -0.7, 7.8, pale, "bone") for x in (3.7, 4.55, 5.4))], (4.8, 0, 12.2), "BA")
    return parts


def scout():
    """The eyes of the horde: a lean lizard in a hood the colour of leaves, with a spyglass and a satchel of maps."""
    skin, dark, cloth, light, strap, brass = "7d8f4e", "4e5c30", "3f5247", "566d5c", "5a3a22", "c9963c"
    patch = (["..l....l..", ".ll...lll.", "......ll..", "...l......", "..lll...l."], {"l": light})
    body = [box(-2.7, -1.8, 6.6, 2.7, 1.8, 13, cloth, "cloth", front=patch, back=patch), box(-3, -2.1, 6.2, 3, 2.1, 7.6, strap, "leather", front=(["yy", "yy"], {"y": brass})),
            box(-3.3, -2.3, 11.6, 3.3, 2.5, 13.6, light, "cloth"), box(-2.8, 1.8, 4.2, 2.8, 2.6, 12.6, cloth, "cloth", back=patch),
            box(2.6, -1.4, 5.4, 4.2, 1.6, 8.4, strap, "leather"), box(2.9, -0.8, 8.2, 3.6, 0.2, 10.2, "e6dcc0", "plain"), box(3.4, 0.2, 8.2, 4, 1, 9.6, "e6dcc0", "plain")]
    look = (["............", "............", ".dYYd..dYYd.", ".YYKY..YKYY.", ".YYKY..YKYY.", ".dYYd..dYYd.", "............", "............"], {"d": dark, "Y": "ffd84a*", "K": "140d06"})
    head = [box(-2.9, -3.4, 13.4, 2.9, 1.8, 17.6, skin, "skin", front=(*look, None, 1)), box(-1.7, -6.4, 13.4, 1.7, -3.2, 15.2, skin, "skin", front=(["......", "n....n", "......", "dddddd"], {"n": "24301a", "d": dark})),
            box(-3.5, -2.4, 17.2, 3.5, 2.6, 18.8, cloth, "cloth", top=patch), *both(box(2.8, -2.4, 13.2, 3.6, 2.6, 18, cloth, "cloth")), box(-3.2, 1.6, 13.2, 3.2, 2.8, 18, cloth, "cloth", back=patch),
            box(-1.6, 2.2, 16.6, 1.6, 4.6, 18.4, light, "cloth"), box(-0.8, 4.2, 15.8, 0.8, 6, 17.2, light, "cloth")]
    parts = [model("Scout_Body", body, pivot=(0, 0, 7)), model("Scout_Head", head, pivot=(0, 0, 13.4)),
             model("Scout_Jaw", [box(-1.5, -6, 12.6, 1.5, -2.8, 13.5, dark, "skin")], pivot=(0, -2.8, 13.4)),
             model("Scout_Tail0", [box(-1.2, 2, 5.8, 1.2, 5, 7.8, skin, "skin"), box(-0.8, 4.8, 5, 0.8, 8, 6.6, skin, "skin"), box(-0.5, 7.8, 4.6, 0.5, 11, 5.6, dark, "skin")], pivot=(0, 2, 6.8))]
    parts += limbs("Scout", "Leg", [box(0.4, -1.2, 3.6, 2.5, 1.3, 7, dark, "cloth")], (1.5, 0, 6.8))
    parts += limbs("Scout", "Shin", [box(0.6, -1, 0.8, 2.3, 1, 3.9, skin, "skin"), box(0.4, -3, 0, 2.6, 1.2, 1.1, strap, "leather")], (1.5, 0, 3.7))
    parts += limbs("Scout", "Arm", [box(2.6, -1, 9.2, 4.2, 1, 12.8, cloth, "cloth")], (3.4, 0, 12.4), "BA")
    left, right = [box(-4.1, -0.9, 5.8, -2.7, 0.9, 9.4, skin, "skin"), box(-4.3, -1.1, 5, -2.5, 1.1, 6.4, strap, "leather")], [box(2.7, -0.9, 5.8, 4.1, 0.9, 9.4, skin, "skin"), box(2.5, -1.1, 5, 4.3, 1.1, 6.4, strap, "leather")]
    # The spyglass lies along the forearm, so a raised arm brings it to the eye.
    right += [box(2.7, -2.4, 1.4, 4.1, -1, 5.6, brass, "metal"), box(2.5, -2.6, 1, 4.3, -0.8, 2, "e8c878", "metal"), box(2.9, -2.2, 5.4, 3.9, -1.2, 8, "8a5f2a", "metal")]
    parts += [model("Scout_ForeA", right, pivot=(3.4, 0, 9.2)), model("Scout_ForeB", left, pivot=(-3.4, 0, 9.2))]
    return parts


def shield():
    """Planks and shell bound with iron, with a painted eye. Stands before whoever carries it."""
    wood, dark, iron, bone = "6d4a2c", "4a2f1d", "5d626c", BONE
    eye = (["......rr......", "....rrrrrr....", "..rrWWWWWWrr..", ".rrWWWKKWWWrr.", ".rrWWWKKWWWrr.", "..rrWWWWWWrr..", "....rrrrrr....", "......rr......"], {"r": "b5301f", "W": "ece4d2", "K": "22100c"})
    return [model("Shield_Front", [box(-5.4, -0.8, 0.6, -1.9, 0.8, 9.6, wood, "wood"), box(-1.8, -1, 0, 1.8, 0.8, 10.6, wood, "wood"), box(1.9, -0.8, 0.6, 5.4, 0.8, 9.6, wood, "wood"),
                                   box(-5.8, -1.2, 7.8, 5.8, -0.6, 8.8, iron, "metal"), box(-5.8, -1.2, 1.4, 5.8, -0.6, 2.4, iron, "metal"), box(-3.6, -1.5, 3, 3.6, -0.9, 7.2, dark, "wood", front=eye),
                                   *both(box(3.8, -1.2, 9.4, 4.8, 0.2, 11.4, bone, "bone")), box(-0.6, -1.2, 10.4, 0.6, 0.2, 13, bone, "bone")])]


def keeper():
    rock, dark, light, gold = "6f6880", "4c465c", "958da4", "c9983a"
    heart = ([".....kkkkkk.....", "...kkkOOOOkkk...", "..kkOOYYYYOOkk..", ".kkOYYYWWYYYOkk.", ".kOYYWWWWWWYYOk.", "kkOYWWWWWWWWYOkk", "kOYYWWWWWWWWYYOk", "kOYYWWWWWWWWYYOk", "kkOYWWWWWWWWYOkk", ".kOYYWWWWWWYYOk.", ".kkOYYYWWYYYOkk.", "..kkOOYYYYOOkk..", "...kkkOOOOkkk...", ".....kkkkkk....."], {"k": "26222e", "O": "ff6a1c*", "Y": "ffae3a*", "W": "fff0b0*"})
    trunk = [box(-8, -5.4, 19, 8, 5.4, 27, dark, "rock"), box(-12.4, -7, 26, 12.4, 7, 41, rock, "lava", front=(*heart, None, 9)), box(-10.6, 6.8, 28, 10.6, 9.2, 42, light, "rock"), box(-8.6, -6, 18.4, 8.6, 6, 20.6, gold, "metal"),
             *both(box(9, -7.6, 37.6, 18.4, 7.6, 43.6, light, "rock"), box(10, -8, 40.4, 17.4, -7.4, 42, gold, "metal"), box(12, -2.4, 43.4, 16.6, 3, 46.6, light, "rock"), box(13.2, -1.4, 46.4, 15.6, 2, 50, light, "rock"), box(13.8, -0.6, 49.8, 15, 1, 52.6, light, "rock"))]
    look = (["....................", "....................", "kkkkkkkk....kkkkkkkk", ".kkkkkkkk..kkkkkkkk.", ".kOYYYkkk..kkkYYYOk.", ".kOYWYYkk..kkYYWYOk.", ".kkOYYYk....kYYYOkk.", "..kkkkk......kkkkk..", "........kkkk........", ".......kk..kk.......", "...................."], {"k": "26222e", "O": "ff6a1c*", "Y": "ffb63c*", "W": "fff6c8*"})
    head = [box(-5, -11, 41, 5, -2, 50, rock, "rock", front=(*look, None, 3)), box(-5.6, -11.8, 48, 5.6, -6, 50.6, light, "rock"), box(-5.4, -11.4, 50.4, 5.4, -1.8, 51.8, gold, "metal", front=(["r", "r"], {"r": "d8322e"})),
            *(box(x - 0.8, -11.3, 51.6, x + 0.8, -10, 53.4 + (x == 0), gold, "metal") for x in (-4.4, 0, 4.4)), box(-0.9, -12.2, 44.4, 0.9, -10.8, 47.6, light, "rock"),
            *both(box(4.8, -8, 46, 8.6, -4.8, 49.2, BONE, "bone"), box(7.4, -7.8, 48.8, 10, -5, 53, BONE, "bone"), box(8, -8.6, 52.8, 10, -6, 56, BONE, "bone"), box(8.2, -9.6, 55.6, 9.4, -7.6, 58, BONE, "bone"))]
    jaw = [box(-5.4, -11.8, 38.4, 5.4, -3, 41.4, light, "rock"), *both(box(3.2, -12.6, 39.8, 4.6, -11.2, 44.4, BONE, "bone"), box(0.8, -12.4, 40.4, 1.8, -11.4, 42.8, BONE, "bone")),
           *(box(x - 1.3, -11.6, z, x + 1.3, -9, 38.6, dark, "hair") for x, z in ((-3, 35.6), (0, 33.8), (3, 35.6)))]
    parts = [model("Keeper_Body", trunk, pivot=(0, 0, 20)), model("Keeper_Head", head, pivot=(0, -3, 42)), model("Keeper_Jaw", jaw, pivot=(0, -4, 41))]
    parts += limbs("Keeper", "Leg", [box(1.8, -4.2, 10, 9.4, 4.2, 20.4, dark, "rock")], (5.6, 0, 20))
    parts += limbs("Keeper", "Shin", [box(2.2, -3.8, 3, 9, 4, 10.6, rock, "lava"), box(1.4, -6, 0, 9.8, 5, 4, light, "rock"), box(1.9, -4.4, 8.6, 9.3, 4.4, 10.4, gold, "metal")], (5.6, 0, 10.4))
    parts += limbs("Keeper", "Arm", [box(12.8, -4, 25, 19.4, 4, 39.6, rock, "rock")], (16, 0, 38.6), "BA")
    knuckles = [box(x, -7.2, 11, x + 2.4, -5.2, 15, rock, "rock") for x in (12, 14.9, 17.8)]
    parts += limbs("Keeper", "Fore", [box(12.4, -4.4, 16, 19.8, 4.4, 26, light, "lava"), box(12, -4.9, 22.6, 20.2, 4.9, 24.6, gold, "metal"), box(11.4, -5.6, 8, 20.8, 5.4, 17, light, "rock"), *knuckles], (16.1, 0, 25.4), "BA")
    return parts


# ---- Gnomes

SKIN, NOSE, EYE = "dca27c", "cf8462", 14.6


def gnome(name, coat, trim, hat, beard, iris="4a78b8", grey=None, back=(), held=(), hand=(), top=(), helmet=False):
    """held goes into the right hand, hand into the left; back is on the body, top on the head."""
    brow = grey or beard
    buttons = (["c.tt.c", "..yt..", "..tt..", "..yt..", "..tt..", "..yt.."], {"t": trim, "y": "e6bc4a"})
    body = [box(-3.7, -2.5, 4.6, 3.7, 2.5, 11.4, coat, "cloth", front=(*buttons, None, 2)), box(-4, -2.8, 5.6, 4, 2.8, 7.2, "553823", "leather", front=(["yyyy", "yKKy", "yyyy"], {"y": "e6bc4a", "K": "553823"})),
            box(-4, -2.8, 4, 4, 2.8, 5, trim, "cloth"), box(-3.2, -2.9, 10.6, 3.2, 2.9, 11.8, trim, "cloth"), *back]
    face = (["............", ".bbbb..bbbb.", "..bbb..bbb..", ".WWIK..KIWW.", ".WWIK..KIWW.", "............", ".pp......pp.", ".pp......pp."], {"b": brow, "W": "e9e4da", "I": iris, "K": "17141c", "p": "e58a72"})
    ear = (["...", ".p.", ".p."], {"p": NOSE})
    head = [box(-3, -3, 11.6, 3, 2.8, 16.6, SKIN, "skin", front=(*face, None, 0)), box(-0.9, -4.3, 12.6, 0.9, -2.9, 14.2, NOSE, "skin"), *both(box(2.9, -0.8, 13, 3.9, 0.8, 14.8, SKIN, "skin", right=ear)),
            box(-3.2, 0.6, 11.2, 3.2, 3.1, 15.8, brow, "hair"), *both(box(2.7, -1.6, 12.4, 3.25, 0.8, 16, brow, "hair"))]
    if helmet:
        head += [box(-3.4, -3.4, 15.9, 3.4, 3.4, 18, hat, "metal"), box(-2.6, -2.6, 17.8, 2.6, 2.6, 19, hat, "metal"), box(-3.9, -4.2, 15.6, 3.9, 3.7, 16.3, trim, "metal"),
                 box(-1.2, -4.6, 16.4, 1.2, -3.2, 18.6, "5a4a34", "metal", front=(["YY", "YY"], {"Y": "ffe08a*"})), box(-0.7, -5, 16.9, 0.7, -4.5, 18.1, "ffe08a", "glow")]
    else:
        head += [box(-3.7, -3.7, 15.8, 3.7, 3.5, 17.2, trim, "fur"), box(-3, -3, 17, 3, 2.8, 19, hat, "cloth"), box(-2.1, -2, 18.8, 2.1, 2.5, 20.6, hat, "cloth"), box(-1.3, -0.6, 20.4, 1.3, 2.7, 21.8, hat, "cloth"), box(-0.8, 1.4, 20.2, 0.8, 3.9, 21.4, hat, "cloth"), box(-0.7, 3.4, 19, 0.7, 4.8, 20.4, trim, "fur")]
    whiskers = [box(-3.3, -3.8, 9.4, 3.3, -2.4, 12.6, beard, "hair"), box(-2.7, -4, 7.8, 2.7, -2.8, 9.8, beard, "hair"), box(-1.7, -4.1, 6.4, 1.7, -2.9, 8, beard, "hair"), box(-0.8, -4.3, 7, 0.8, -3.9, 7.7, "e6bc4a", "metal"),
                *both(box(0.1, -4.4, 11.6, 2.4, -3.2, 12.8, brow, "hair"), box(2.2, -4.1, 11, 3.5, -3, 12.2, brow, "hair"))]
    parts = [model(f"{name}_Body", body, pivot=(0, 0, 5)), model(f"{name}_Head", [*head, *top], pivot=(0, 0, 11.8)), model(f"{name}_Jaw", whiskers, pivot=(0, -2.4, 12.2)),
             model(f"{name}_Lid", both(box(0.45, -3.12, EYE - 0.55, 2.55, -2.8, EYE + 0.6, SKIN, "skin")), pivot=(0, -3, EYE))]
    parts += limbs(name, "Leg", [box(0.4, -1.5, 2.4, 3.2, 1.5, 5, "4d4438", "cloth")], (1.8, 0, 4.8))
    parts += limbs(name, "Shin", [box(0.3, -1.7, 0.6, 3.3, 1.7, 3, "5e3d25", "leather"), box(0.2, -2.9, 0, 3.4, 1.8, 1.5, "4a2f1d", "leather")], (1.8, 0, 2.7))
    right = [box(3.8, -1.3, 7.8, 5.9, 1.3, 11.2, coat, "cloth")]
    fore = [box(3.7, -1.4, 5.8, 6, 1.4, 8, trim, "cloth"), box(3.9, -1.2, 4.2, 5.8, 1.2, 6, SKIN, "skin")]
    parts += limbs(name, "Arm", right, (4.8, 0, 10.6), "BA")
    parts += [model(f"{name}_ForeB", [*(twin(b) for b in fore), *held], pivot=(-4.8, 0, 7.9)), model(f"{name}_ForeA", [*fore, *hand], pivot=(4.8, 0, 7.9))]
    return parts


def lantern(x, y, z):
    """Hangs from its ring at the given place."""
    iron = "4b4030"
    return [box(x - 0.3, y - 0.3, z - 1.4, x + 0.3, y + 0.3, z, iron, "metal"), box(x - 1.2, y - 1.2, z - 2.1, x + 1.2, y + 1.2, z - 1.3, iron, "metal"), box(x - 0.9, y - 0.9, z - 4.3, x + 0.9, y + 0.9, z - 2, "ffd27a", "glow"),
            box(x - 1.3, y - 1.3, z - 5, x + 1.3, y + 1.3, z - 4.2, iron, "metal"), *(box(x + a - 0.2, y + b - 0.2, z - 4.4, x + a + 0.2, y + b + 0.2, z - 1.9, iron, "metal") for a in (-0.95, 0.95) for b in (-0.95, 0.95))]


def crossbow():
    """Lies along the forearm, which the game raises to aim; the bolt points down here."""
    x, wood, iron = -4.8, "8a5f37", "9aa0a8"
    return [box(x - 0.6, -2.2, -2.6, x + 0.6, -1.1, 6.4, wood, "wood"), box(x - 0.8, -2.5, -3, x + 0.8, -0.9, -1.8, iron, "metal"), box(x - 2.6, -2.1, -2.4, x + 2.6, -1.3, -1.5, iron, "metal"),
            *(box(x + s * 2.5, -2.1, -1.8, x + s * 4, -1.3, -0.6, iron, "metal") for s in (-1, 1)), box(x - 3.9, -1.85, -0.1, x + 3.9, -1.6, 0.15, "e6dfd0", "plain"),
            box(x - 0.2, -2.6, -4.2, x + 0.2, -2.2, 0.6, "a3794e", "wood"), box(x - 0.45, -2.85, -5.2, x + 0.45, -1.95, -4.1, "d8dde4", "metal")]


def farmer():
    """Added after all others, see add() in voxel.py: models.py --add."""
    straw, dark = "d9b45a", "b08a3c"
    weave = ([".d.d.d.d.d.d", "d.d.d.d.d.d.", ".d.d.d.d.d.d", "d.d.d.d.d.d."], {"d": dark})
    hat = [box(-6.2, -6.2, 16.3, 6.2, 6.2, 17.1, straw, "cloth", top=weave), box(-5, -5, 17, 5, 5, 17.5, dark, "cloth"), box(-3.5, -3.5, 17.4, 3.5, 3.3, 19.4, straw, "cloth"), box(-3.7, -3.7, 17.4, 3.7, 3.5, 18.1, "8c3b2a", "cloth")]
    crate = [box(-3.8, 2.4, 5.4, 3.8, 6.6, 10.6, "8a5f37", "wood"), box(-4.1, 2.3, 10.2, 4.1, 6.9, 11.2, "b98532", "metal"),
             *(b for x, y in ((-3, 3), (-0.8, 4.4), (1.4, 3.2)) for b in (box(x, y, 10.6, x + 1.6, y + 1.6, 13, "e07a28", "cloth"), box(x + 0.4, y + 0.4, 12.8, x + 1.2, y + 1.2, 15, "4f9a3c", "hair"))),
             *both(box(2.2, -2.75, 6.8, 3, 2.7, 11.9, "553823", "leather"))]
    hoe = [box(-5.3, -9.6, 4.2, -4.3, 4, 5.2, "8a5f37", "wood"), box(-5.5, -9.8, 3.6, -4.1, -8.6, 5.6, "b98532", "metal"), box(-6.3, -9.7, 0.6, -3.3, -9, 4, "9aa0a8", "metal")]
    return gnome("GnomeFarmer", "4f7a3c", "7a5a34", straw, "c9762e", "4a78b8", back=crate, held=hoe, top=hat)


def gnomes():
    pack = [box(-4.4, 2.5, 5, 4.4, 7.4, 13, "8a5a34", "leather", back=(["yy", "KK", "yy"], {"y": "e6bc4a", "K": "553823"})), box(-4.7, 2.6, 10.6, 4.7, 7.8, 13.6, "6b4326", "leather"), box(-5.2, 3.2, 13.5, 5.2, 6.6, 16.4, "b8543c", "cloth"),
            *both(box(2.4, 3, 13.3, 3.2, 6.9, 16.7, "553823", "leather"), box(2.2, -2.7, 6.8, 3, 2.7, 11.9, "6b4326", "leather")), box(4.3, 3.6, 5.6, 5.8, 6.2, 9.2, "6b4326", "leather"), box(4.6, 4, 9, 5.5, 5.8, 10.8, "4fc4d8", "gem"),
            box(-6, 3.6, 6, -4.3, 6.2, 8.8, "aab0b8", "metal"), box(-5.6, 4.4, 8.7, -4.7, 5.4, 9.6, "5a4a34", "metal"), box(-2.6, 7.3, 6, 2.6, 8.4, 9.4, "7a4c2b", "leather")]
    trader = gnome("Trader", "6d4688", "e6d6b0", "7d4f9c", "e4dccb", "5a9a6a", back=pack, top=[box(-0.5, -4, 17, 0.5, -3.6, 18.2, "4fc4d8", "gem")], held=[box(-5.3, -1.6, 4.4, -4.3, 1.4, 5.2, "6b4326", "wood")])
    trader.append(model("Trader_Hang", lantern(-4.8, -1.4, 4.6), pivot=(-4.8, -1.4, 4.6)))
    soot = (["k..k.", ".kk..", "...k."], {"k": "3a3436"})
    buried = gnome("Gnome", "b5563c", "7a3a2c", "d2a63c", "c9762e", back=[box(-3.8, 2.3, 7.6, 3.8, 2.7, 10, "8f432f", "cloth", back=soot)], helmet=True)
    quiver = [box(0.2, 2.4, 6.6, 3, 4.6, 13, "7a4c2b", "leather"), *(box(x, y, 12.8, x + 0.3, y + 0.3, 15, "a3794e", "wood") for x, y in ((0.6, 2.8), (1.6, 3.8), (2.4, 2.9))), *(box(x - 0.2, y - 0.1, 14.4, x + 0.5, y + 0.4, 16, "e8e2d4", "plain") for x, y in ((0.6, 2.8), (1.6, 3.8), (2.4, 2.9))),
              box(-3.8, -2.75, 10, 3.8, 2.75, 10.8, "7a4c2b", "leather")]
    looks = (("GnomeArcher", "4f8a4a", "2f5a38", "3f7a44", "c9762e", "4a78b8", "e0503a"), ("GnomeArcherTwo", "3f6f96", "294a68", "35608a", "6a4a30", "7a5a34", "f0c040"), ("GnomeArcherThree", "8f7a3c", "5c4d26", "7a6832", "d8d0c4", "5a9a6a", "5ab0e0"))
    archers = [gnome(name, coat, trim, hat, beard, iris, back=quiver, held=crossbow(), top=[box(2.6, -1.4, 17, 3.2, -0.6, 21, feather, "hair"), box(2.7, -0.8, 20.6, 3.1, 0.4, 22, feather, "hair")]) for name, coat, trim, hat, beard, iris, feather in looks]
    pick = [box(-5.3, -8.6, 4.2, -4.3, 3, 5.2, "8a5f37", "wood"), box(-5.6, -8.8, 1.6, -4, -7.2, 7.8, "9aa0a8", "metal"), box(-5.4, -8.6, -0.4, -4.2, -7.4, 1.8, "c4cad2", "metal"), box(-5.4, -8.6, 7.6, -4.2, -7.4, 9.8, "c4cad2", "metal")]
    basket = [box(-3.6, 2.4, 5.4, 3.6, 6.6, 11.6, "8a5f37", "wood"), box(-3.9, 2.3, 11, 3.9, 6.9, 12.1, "6b4326", "wood"), box(-2.6, 3, 11.8, -0.4, 5, 13.4, "3a3638", "stone"), box(0, 3.4, 11.8, 2.4, 5.8, 13, "b5733c", "stone"),
              *both(box(2.2, -2.75, 6.8, 3, 2.7, 11.9, "553823", "leather"))]
    miner = gnome("GnomeMiner", "7a5a3c", "4a3626", "c8792c", "3e3a40", "5a9a6a", back=basket, held=pick, helmet=True)
    apron = [box(-3.1, -3.05, 4.4, 3.1, -2.4, 10.6, "efe8d8", "cloth"), box(-4.1, -2.85, 7.1, 4.1, 2.85, 7.8, "efe8d8", "cloth")]
    ladle = [box(-5.2, -8.4, 4.3, -4.4, 2.4, 5.1, "8a5f37", "wood"), box(-5.8, -10.4, 3.4, -3.8, -8.2, 5.6, "9aa0a8", "metal")]
    toque = [box(-3.5, -3.5, 17, 3.5, 3.3, 19, "f4efe4", "cloth"), box(-4.3, -4, 18.8, 4.3, 5.1, 22.2, "f4efe4", "cloth"), box(-2.8, -2.8, 22, 2.8, 2.6, 23, "e4ddcf", "cloth")]
    cook = gnome("GnomeCook", "a8443c", "efe8d8", "f4efe4", "8a4a2a", "6a4a30", back=apron, held=ladle, top=toque)
    bundle = [box(-3, 2.4, 5.6, 3, 5.4, 10.6, "6b4326", "leather"), *(b for x, y in ((-2, 3.2), (-0.4, 4.2), (1.3, 3.2)) for b in (box(x, y, 10.4, x + 0.9, y + 0.9, 14, "a3794e", "wood"), box(x - 0.2, y - 0.2, 13.8, x + 1.1, y + 1.1, 15.4, "4a3626", "cloth"))),
              *both(box(2.2, -2.75, 6.8, 3, 2.7, 11.9, "6b4326", "leather"))]
    lamp = gnome("GnomeLamplighter", "3c4a6e", "d8a840", "2f3a5a", "d8d0c4", "5ab0e0", back=bundle, held=[box(-5.3, -1.6, 4.4, -4.3, 1.4, 5.2, "6b4326", "wood")])
    lamp.append(model("GnomeLamplighter_Hang", lantern(-4.8, -1.4, 4.6), pivot=(-4.8, -1.4, 4.6)))
    iron = "4a4a52"
    pot = [model("Cauldron_Body", [*(box(x - 0.6, y - 0.6, 0, x + 0.6, y + 0.6, 3, iron, "metal") for x in (-3, 3) for y in (-3, 3)), box(-4, -4, 2.4, 4, 4, 8, iron, "metal"), box(-4.8, -4.8, 7.6, 4.8, 4.8, 9, "5c5c66", "metal"), box(-3.8, -3.8, 8.8, 3.8, 3.8, 9.3, "b5662c", "plain"),
                                   box(-2.4, -1.6, 9.2, -0.8, 0, 9.8, "5fb8a8", "plain"), box(0.6, 0.8, 9.2, 1.8, 2, 9.8, "d0453a", "plain"), box(1, -2.6, 9.2, 2.6, -1.2, 9.7, "e8c070", "plain"),
                                   box(-3.4, -0.7, 0, 3.4, 0.7, 1.2, "6b4326", "wood"), box(-0.7, -3.4, 0.2, 0.7, 3.4, 1.4, "6b4326", "wood"), box(-1.6, -1.6, 1.2, 1.6, 1.6, 2.3, "ff9a3c", "glow")])]
    return trader, buried, *archers, miner, cook, lamp, pot


ENEMIES = (crawler, spitter, brute, keeper, flyer, blaster, shade, scout)


# ---- Animals: they harm nobody. Moved by FaunaView.cs, by the same names of joints.

GAZE = {"K": "140d06", "W": "f4efe2"}


def hare():
    fur, light, dark = "a5845c", "d9c6a4", "7a5e3e"
    look = (["........", ".KW..WK.", ".KK..KK.", "...pp...", "..llll.."], {**GAZE, "p": "c97f7a", "l": light})
    ear = (["pp", "pp", "pp", "pp"], {"p": "d8a08c"})
    parts = [model("Hare_Body", [box(-2, -2.4, 1.8, 2, 3.4, 5.6, fur, "fur"), box(-2.2, 0.4, 1.6, 2.2, 3.8, 5.2, fur, "fur"), box(-1.6, -2.2, 1.4, 1.6, 3, 2, light, "fur")], pivot=(0, 0.6, 3)),
             model("Hare_Head", [box(-1.6, -5.4, 4.2, 1.6, -2, 7.2, fur, "fur", front=look), *both(box(0.4, -3.6, 7, 1.4, -2.9, 11, fur, "fur", front=ear))], pivot=(0, -2.2, 5)),
             model("Hare_Tail0", [box(-0.9, 3.6, 3.4, 0.9, 5, 5.2, "f2ebdc", "fur")], pivot=(0, 3.6, 4))]
    parts += limbs("Hare", "Leg", [box(1, 0.6, 0, 2.5, 3.4, 2.6, dark, "fur"), box(1.1, -1, 0, 2.3, 1, 0.8, dark, "fur")], (1.8, 2, 2.4))
    parts += limbs("Hare", "Arm", [box(0.6, -2.2, 0, 1.7, -1, 2.4, dark, "fur")], (1.2, -1.6, 2.2), "BA")
    return parts


def deer():
    fur, light, dark, horn = "9a6538", "d9bb8c", "5a3a22", "c9b48a"
    spots = (["..........", "..l...l...", ".....l...l", "..l......."], {"l": "e6d0a6"})
    look = (["..........", "..........", ".KW....WK.", ".KK....KK.", "..........", "...llll...", "...lkkl..."], {**GAZE, "l": light, "k": "2a1c14"})
    body = [box(-3, -5, 9.4, 3, 6, 15, fur, "fur", left=spots, right=spots), box(-2.6, -4.6, 8.8, 2.6, 5.4, 9.8, light, "fur"), box(-2.2, -7.2, 12, 2.2, -4, 17, fur, "fur"), box(-1.7, -8, 15.4, 1.7, -5, 20, fur, "fur")]
    antlers = both(box(0.9, -7, 23, 1.6, -6.3, 26.4, horn, "bone"), box(1.5, -7, 25.6, 4, -6.3, 26.4, horn, "bone"), box(3.4, -7, 26.2, 4.1, -6.3, 29.6, horn, "bone"), box(1.7, -7, 26.3, 2.4, -6.3, 28.4, horn, "bone"), box(4, -7, 27.4, 5.2, -6.3, 28.1, horn, "bone"))
    head = [box(-2.1, -9.6, 19, 2.1, -5.2, 23.2, fur, "fur", front=(*look, None, 0)), box(-1.4, -12, 19, 1.4, -9.4, 21.4, fur, "fur", front=(["......", ".kkkk.", "......"], {"k": "2a1c14"})), *both(box(2, -7, 21.6, 4.4, -6.2, 23, dark, "fur")), *antlers]
    parts = [model("Deer_Body", body, pivot=(0, 0, 12)), model("Deer_Head", head, pivot=(0, -6.4, 19)), model("Deer_Tail0", [box(-0.8, 5.8, 12.4, 0.8, 7, 15, light, "fur")], pivot=(0, 5.8, 14.8))]
    parts += limbs("Deer", "Leg", [box(1, 3.4, 0, 2.6, 5, 9.8, fur, "fur"), box(0.9, 3.3, 0, 2.7, 5.1, 1.4, dark, "leather")], (1.8, 4.2, 9.6))
    parts += limbs("Deer", "Arm", [box(1, -4.4, 0, 2.6, -2.8, 9.8, fur, "fur"), box(0.9, -4.5, 0, 2.7, -2.7, 1.4, dark, "leather")], (1.8, -3.6, 9.6), "BA")
    return parts


def goat():
    wool, light, dark, horn = "d9d4c6", "f0ece0", "5c5248", "8a7a62"
    look = (["........", ".KY..YK.", ".KK..KK.", "........", "..kkkk.."], {"K": "140d06", "Y": "e0b050", "k": "4a4038"})
    body = [box(-3.2, -4.6, 6.4, 3.2, 5, 12.6, wool, "fur"), box(-3.5, -4, 5.6, 3.5, 4.4, 8.4, light, "fur"), box(-2, -6.4, 9.6, 2, -4, 14, wool, "fur")]
    head = [box(-1.9, -9.6, 12.4, 1.9, -5.4, 16.2, wool, "fur", front=look), box(-0.7, -9.4, 10, 0.7, -8.4, 12.6, light, "fur"), *both(box(1.8, -6.8, 14, 3.6, -6, 15.2, dark, "fur")),
            *both(box(0.5, -7.4, 16, 1.7, -5.8, 18, horn, "bone"), box(0.6, -6.2, 17.6, 1.8, -3.8, 19, horn, "bone"), box(0.9, -4.2, 16, 2, -2.8, 18.2, horn, "bone"))]
    parts = [model("Goat_Body", body, pivot=(0, 0, 9)), model("Goat_Head", head, pivot=(0, -5.4, 13)), model("Goat_Tail0", [box(-0.7, 4.8, 10.6, 0.7, 6.4, 12.8, light, "fur")], pivot=(0, 4.8, 12))]
    parts += limbs("Goat", "Leg", [box(1, 2.6, 0, 2.7, 4.4, 6.8, dark, "fur")], (1.9, 3.5, 6.6))
    parts += limbs("Goat", "Arm", [box(1, -4, 0, 2.7, -2.2, 6.8, dark, "fur")], (1.9, -3.1, 6.6), "BA")
    return parts


def frog():
    skin, dark, belly = "5f9a3c", "3c6a28", "d8d08a"
    spots = (["..d...", "d...d.", "..d..d", ".d...."], {"d": dark})
    parts = [model("Frog_Body", [box(-2.3, -2.2, 0.8, 2.3, 2.6, 3.4, skin, "skin", top=spots), box(-2, -2.4, 0.6, 2, 2, 1.6, belly, "skin")], pivot=(0, 0.6, 1.4)),
             model("Frog_Head", [box(-2.2, -4, 1.4, 2.2, -1.8, 3.6, skin, "skin", front=(["........", "dddddddd", "bbbbbbbb"], {"d": dark, "b": belly})), *both(box(0.9, -3.4, 3.4, 2.3, -2, 4.8, skin, "skin", front=(["YY", "KK"], {"Y": "ffd24a", "K": "140d06"})))], pivot=(0, -1.8, 2.2))]
    parts += limbs("Frog", "Leg", [box(1.9, 0.4, 0, 3.4, 3, 2, dark, "skin"), box(2.2, -0.8, 0, 4, 1, 0.6, skin, "skin")], (2.2, 2, 1.6))
    parts += limbs("Frog", "Arm", [box(1.7, -2.6, 0, 2.7, -1.6, 1.6, dark, "skin"), box(1.7, -3.4, 0, 3, -2.2, 0.5, skin, "skin")], (2, -2, 1.5), "BA")
    return parts


def crawling(name, skin, stripe, belly, eye, glow=False):
    """Lizards and salamanders."""
    kind = "lava" if glow else "scale"
    back = (["..s..s..", "s..ss..s", "..s..s..", "s..ss..s", "..s..s.."], {"s": stripe})
    parts = [model(f"{name}_Body", [box(-2, -4, 1.2, 2, 4, 3.8, skin, kind, top=back), box(-1.7, -3.8, 0.9, 1.7, 3.8, 1.5, belly, "skin"), *(box(-0.4, y, 3.7, 0.4, y + 1.2, 4.8, stripe.rstrip("*"), "glow" if glow else "scale") for y in (-3, -0.8, 1.4))], pivot=(0, 0, 2)),
             model(f"{name}_Head", [box(-1.7, -7.6, 1.6, 1.7, -3.8, 4, skin, kind, front=(["......", "dddddd", "......"], {"d": belly})), *both(box(1, -6.2, 3.6, 1.9, -4.8, 4.6, skin, kind, right=(["Y"], {"Y": eye}), front=(["Y"], {"Y": eye})))], pivot=(0, -3.8, 2.6)),
             model(f"{name}_Tail0", [box(-1.2, 3.8, 1.3, 1.2, 7.4, 3.2, skin, kind), box(-0.8, 7.2, 1.2, 0.8, 10.6, 2.4, stripe.rstrip("*"), "glow" if glow else kind), box(-0.4, 10.4, 1.1, 0.4, 13.4, 1.8, skin, kind)], pivot=(0, 3.8, 2.2))]
    parts += limbs(name, "Leg", [box(1.8, 2, 0.6, 3.9, 3.4, 1.9, skin, kind), box(3, 1.6, 0, 4.4, 3.6, 0.9, belly, "skin")], (1.9, 2.7, 1.6))
    parts += limbs(name, "Arm", [box(1.8, -3.4, 0.6, 3.9, -2, 1.9, skin, kind), box(3, -3.8, 0, 4.4, -1.8, 0.9, belly, "skin")], (1.9, -2.7, 1.6), "BA")
    return parts


def lizard():
    return crawling("Lizard", "c98f48", "8a5426", "e8cf98", "1a1008")


def salamander():
    return crawling("Salamander", "2b2024", "ff8a2a*", "4a3230", "ffe07a*", True)


def snail():
    """A slow light: its shell shines through."""
    skin, dark, shell, light = "8d86a8", "655e80", "3f8fd0", "9af0ff"
    ring = (["LLLLLLLL", "L......L", "L.LLLL.L", "L.L..L.L", "L.LL.L.L", "L....L.L", "LLLLLL.L", "......LL"], {"L": light + "*"})
    parts = [model("Snail_Body", [box(-2.4, -5.6, 0, 2.4, 6, 1.8, skin, "skin"), box(-1.6, 5.8, 0, 1.6, 8, 1, dark, "skin")], pivot=(0, 0, 1)),
             model("Snail_Tail0", [box(-2.8, -2.6, 1.6, 2.8, 5, 8.6, shell, "gem", left=ring, right=ring), box(-3.4, -1.4, 2.8, 3.4, 3.8, 7.4, shell, "gem", left=ring, right=ring), box(-2, -1.8, 8.4, 2, 3.8, 9.6, light, "glow")], pivot=(0, 1.4, 1.8)),
             model("Snail_Head", [box(-1.9, -7.6, 0.6, 1.9, -5, 4, skin, "skin", front=(["......", "......", ".dddd."], {"d": dark})), *both(box(0.7, -7, 3.8, 1.3, -6.4, 7, dark, "skin"), box(0.5, -7.2, 6.8, 1.5, -6.2, 7.9, light, "glow"))], pivot=(0, -5.2, 2))]
    return parts


def moth():
    fur, wing, light = "cfc7a0", "6fae84", "d8ff8a"
    eyes = (["WWWWWW", "WWGGWW", "WGYYGW", "WGYYGW", "WWGGWW", "DDWWWW"], {"W": wing, "G": "3f7a5c", "Y": light + "*", "D": "3f7a5c"})
    parts = [model("Moth_Body", [box(-0.8, -1.6, 2, 0.8, 2.8, 3.6, fur, "fur"), box(-0.7, 2.6, 2.1, 0.7, 4.6, 3.4, light, "glow")], pivot=(0, 0, 2.8)),
             model("Moth_Head", [box(-0.9, -3, 2.2, 0.9, -1.4, 3.9, fur, "fur", front=(["K..K"], {"K": "140d06"})), *both(box(0.3, -4.6, 3.8, 0.7, -2.4, 4.3, "8a7a52", "fur"), box(0.6, -5.4, 3.9, 1.5, -4.2, 4.4, "8a7a52", "fur"))], pivot=(0, -1.5, 3))]
    parts += limbs("Moth", "Arm", [box(0.7, -2.6, 2.9, 5.8, 1, 3.3, wing, "plain", top=eyes, bottom=eyes), box(0.7, 0.8, 2.9, 4.4, 4.4, 3.2, wing, "plain", top=eyes, bottom=eyes)], (0.7, 0, 3.1), "BA")
    return parts


def crab():
    """Carries the crystals it has grown among."""
    shell, dark, gem, light = "4a5a7a", "303c56", "a05be6", "e0b8ff"
    parts = [model("Crab_Body", [box(-3.8, -2.8, 2.2, 3.8, 3, 5, shell, "scale"), box(-3, -3.2, 2.6, 3, -2.6, 4.2, dark, "scale"), box(-2.4, -1, 4.8, 0, 1.6, 9.4, gem, "gem"), box(0.4, -1.8, 4.8, 2.4, 0.4, 7.4, light, "glow"), box(0.6, 0.8, 4.8, 3, 2.8, 8.2, gem, "gem"), box(-3.4, 1, 4.8, -1.8, 2.8, 6.8, light, "glow")], pivot=(0, 0, 3)),
             model("Crab_Head", both(box(0.8, -3.4, 4.6, 1.4, -2.8, 6.4, dark, "scale"), box(0.6, -3.6, 6.2, 1.6, -2.6, 7.2, "ffe07a", "glow")), pivot=(0, -2.8, 4.6))]
    parts += limbs("Crab", "Arm", [box(3, -4.6, 2.4, 4.6, -2.4, 4, shell, "scale"), box(2.4, -7.4, 2, 5, -4.4, 4.6, gem, "gem"), box(2.6, -8.8, 3.4, 3.8, -7.2, 4.6, light, "gem")], (3.6, -2.4, 3.2), "BA")
    for n, y in enumerate((-1.6, 0.4, 2.2)):
        boxes = [box(3.6, y, 2.6, 6.4, y + 0.9, 3.8, dark, "scale"), box(5.8, y, 0, 6.8, y + 0.9, 3.4, shell, "scale")]
        for side in (-1, 1):
            parts.append(model(f"Crab_Leg{'AB'[(n + (side > 0)) % 2]}{n * 2 + (side > 0)}", boxes if side > 0 else [twin(b) for b in boxes], pivot=(side * 3.6, y + 0.4, 3.2)))
    return parts


def fish():
    skin, belly, fin = "4f8fb0", "d8e4e0", "e08a3c"
    side = (["..........", ".K..s..s..", "....s..s..", "bbbbbbbbbb"], {"K": "140d06", "s": "2f5f80", "b": belly})
    parts = [model("Fish_Body", [box(-0.9, -3.6, 1, 0.9, 2.4, 4, skin, "scale", left=side, right=side), box(-0.3, -1.6, 3.8, 0.3, 1.4, 5.2, fin, "skin"), *both(box(0.8, -1.4, 1.2, 2, 0, 1.6, fin, "skin"))], pivot=(0, 0, 2.4)),
             model("Fish_Tail0", [box(-0.5, 2.2, 1.6, 0.5, 3.8, 3.4, skin, "scale"), box(-0.3, 3.6, 0.8, 0.3, 5.8, 4.4, fin, "skin")], pivot=(0, 2.2, 2.4))]
    return parts


FAUNA = [hare, deer, goat, frog, lizard, snail, moth, crab, salamander, fish]
