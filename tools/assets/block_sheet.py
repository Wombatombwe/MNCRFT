"""Puts the pictures of all blocks together on two sheets, blocks.png and shapes.png.

First take the pictures, with -testFilter EverythingIsPictured added to the Unity call of tools/unity_tests.sh Game SHOTS_DIR.
Usage: block_sheet.py RESOURCES_DIR SHOTS_DIR OUT_DIR
"""
import html
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

# Blocks the player never carries have no name in the game.
NAMES = dict(Grass="Дёрн", Bedrock="Коренная порода", Chest="Сундук", Crate="Ящик с припасами", Mud="Грязь", Cactus="Кактус", Mycelium="Грибница", RedCap="Красная шляпка",
             BlueCap="Синяя шляпка", Magma="Магма", Ash="Пепел", Lightfruit="Светоплод", Timber="Дуб (корень)")
WOODS, FAR = "Oak Birch Spruce Cherry Charwood Stalk", "Maple Acacia Palm Redwood Bamboo"
PLANKS = dict(Oak="Дубовые доски", Birch="Берёзовые доски", Spruce="Еловые доски", Cherry="Вишнёвые доски", Charwood="Доски огнедрева", Stalk="Грибные доски", Maple="Кленовые доски", Acacia="Доски акации", Palm="Пальмовые доски", Redwood="Доски секвойи", Bamboo="Плетёный бамбук",
              Granite="Гранитная кладка", Marble="Мраморные плиты", RedSandstone="Красный кирпич с резьбой", Obsidian="Обсидиановые плиты", Jade="Резной нефрит", Silver="Серебряные листы", Ruby="Рубиновая стена", Emerald="Изумрудная стена")
CUBES = dict(Iron="Железные листы", Copper="Медные листы", Gold="Золотые листы", Crystal="Кристальная кладка", Amethyst="Аметистовая кладка")
CLEAR = dict(Crystal="Прозрачный кристалл", Amethyst="Прозрачный аметист", Ruby="Прозрачный рубин", Emerald="Прозрачный изумруд", Ice="Прозрачный лёд", Glass="Стекло")
MODELS = {15: ("Torch", "Факел"), 21: ("Spikes", "Шипы"), 22: ("Keg", "Бочка с порохом"), 23: ("Turret", "Самострел"), 31: ("Pump", "Насос"), 38: ("Lever", "Рычаг"), 40: ("Plate", "Нажимная плита"),
          42: ("CordCoil", "Шнур"), 43: ("Rail", "Рельсы"), 44: ("Cart", "Вагонетка"), 24: ("Bush", "Куст"), 25: ("BerryBush", "Ягодный куст"), 26: ("Mushroom", "Гриб")}
# Which stuff shows a shape best.
SHOWN = dict(Cube="Gold", Clear="Glass", Slab="SandBricks", Stairs="Slate", Panel="Plaster", Arch="Bricks", Pillar="Stone", Beam="Spruce", Fence="Oak", Wall="MossBricks", Gate="Copper", Door="Cherry",
             Hatch="Oak", Window="Birch", Bars="Iron", Ladder="Oak", Chain="Iron", Table="Birch", Chair="Oak", Bench="Cherry", Rack="Spruce", Bed="Oak", Barrel="Spruce", Carpet="Red", Lantern="Copper",
             Brazier="Iron", Planter="Bricks", Vase="Clay", Banner="Blue")

STYLE = """
@font-face { font-family: Strong; src: url(FONTS/Strong.ttf) } @font-face { font-family: Text; src: url(FONTS/Text.ttf) }
* { box-sizing: border-box; margin: 0 }
body { width: 2400px; padding: 22px; background: #0b0c11; color: #f3efe6; font: 19px/1.12 Text; display: flex; flex-direction: column; gap: 20px }
.row { display: flex; gap: 20px }
.panel { flex: 1 1 auto; border: 4px solid #f0a21d; background: linear-gradient(#1b1d27, #13141b); clip-path: polygon(14px 0, calc(100% - 14px) 0, 100% 14px, 100% calc(100% - 14px), calc(100% - 14px) 100%, 14px 100%, 0 calc(100% - 14px), 0 14px); padding: 0 12px 14px }
h2 { display: inline-block; margin-left: -12px; background: #f0a21d; color: #15120b; font: 28px/1 Strong; padding: 9px 44px 9px 22px; clip-path: polygon(0 0, 100% 0, calc(100% - 26px) 100%, 0 100%) }
.line { display: flex; justify-content: space-around; margin-top: 12px }
figure { flex: 1 1 0; text-align: center; min-width: 0; padding: 0 7px }
figure img { width: 118px; height: 118px; display: block; margin: 0 -7px 7px; position: relative; left: 50%; transform: translateX(calc(7px - 50%)) }
.trees figure img { width: 216px; height: 216px }
small { display: block; color: #f0b64a; font-size: 17px; margin-top: 3px }
.sum { flex: 0 0 860px } .sum p { font-size: 23px; line-height: 1.42; margin: 12px 10px 0 } .sum b { color: #ffc14d; font-family: Strong }
table { border-collapse: collapse; margin: 14px auto 0 } td, th { width: 78px; height: 78px; border: 1px solid #2c2f3d; text-align: center; padding: 0 } td img { width: 72px; height: 72px; display: block; margin: auto }
th { font: 15px/1.1 Text; color: #ffd890; height: 62px } th.name { width: 146px; font: 19px/1.1 Strong; text-align: right; padding-right: 10px } td.no { color: #3c4052 } th.sum2 { color: #f0b64a; font: 19px Strong }
"""


def main(resources, shots, out):
    out.mkdir(parents=True, exist_ok=True)
    work = out / "parts"
    work.mkdir(exist_ok=True)
    titles = dict(line.split("\t") for line in (shots / "names.tsv").read_text().splitlines())
    for name in titles:
        # What differs on black and on white is seen through.
        black, white = (np.asarray(Image.open(shots / f"{name}_{on}.png").convert("RGB")).astype(float) for on in ("black", "white"))
        alpha = np.clip(1 - (white - black).mean(2, keepdims=True) / 255, 0, 1)
        Image.fromarray(np.dstack([np.clip(black / np.maximum(alpha, 0.004), 0, 255), alpha * 255]).astype("uint8")).save(work / f"{name}.png")
    if not all((work / f"model_{name}.png").exists() for name, _ in MODELS.values()):
        import icons
        icons.SIZE = 320
        # Bushes and mushrooms have their pictures from tools/BlenderScripts/wild.py.
        wild = Image.open(resources / "Textures" / "wild_items.png")
        for number, (name, _) in MODELS.items():
            if name in ("Bush", "BerryBush", "Mushroom"):
                at = ("Bush", "BerryBush", "Mushroom").index(name) * 160
                wild.crop((at, 0, at + 160, 160)).resize((320, 320), Image.NEAREST).save(work / f"model_{name}.png")
                continue
            icons.MODELS[number] = name
            icons.render(resources, number, "", work / f"model_{name}.png")

    shapes, stuffs = [], {}
    for name, title in titles.items():
        if name.startswith("shape_"):
            _, shape, stuff = name.split("_")
            if shape not in shapes:
                shapes.append(shape)
            stuffs[stuff] = title.split("|")[1]
    has = lambda shape, stuff: f"shape_{shape}_{stuff}" in titles

    def figure(picture, title, more=""):
        return f'<figure><img src="parts/{picture}.png">{html.escape(title)}{f"<small>{more}</small>" if more else ""}</figure>'

    shown = set()

    def blocks(names):
        shown.update(names.split())
        return "".join(figure(f"block_{n}", NAMES.get(n) or titles[f"block_{n}"]) for n in names.split())

    def cubes(names, called, shape="Cube"):
        return "".join(figure(f"shape_{shape}_{n}", called.get(n) or stuffs[n]) for n in names.split())

    def models(*numbers):
        return "".join(figure(f"model_{MODELS[n][0]}", MODELS[n][1]) for n in numbers)

    def panel(title, *lines, kind=""):
        return f'<section class="panel {kind}" style="flex-grow:{max(l.count("<figure") for l in lines)};flex-basis:0"><h2>{title}</h2>' + "".join(f'<div class="line">{l}</div>' for l in lines) + "</section>"

    def row(*panels):
        return '<div class="row">' + "".join(panels) + "</div>"

    kinds = [figure(f"shape_{s}_{SHOWN[s]}", titles[f"shape_{s}_{SHOWN[s]}"].split("|")[0], f"материалов: {sum(has(s, m) for m in stuffs)}") for s in shapes]
    trees = [figure(n, t) for n, t in titles.items() if n.startswith("tree_")]
    body = [
        row(panel("Руды и кристаллы", blocks("Coal Iron CopperOre GoldOre Crystal Amethyst Frost")), panel("Особые блоки", blocks("Hearth Heart Chest Crate Support Lamp Shelf")), panel("Металл", cubes("Iron Copper Gold", CUBES))),
        row(panel("Камень и породы", blocks("Stone MossStone Slate Basalt Sandstone Clay PaleClay Gravel Rubble Bedrock")), panel("Листва, грибы и плоды", blocks("Leaves GoldLeaves Needles Blossom RedLeaves AcaciaLeaves PalmLeaves RedCap BlueCap Lightfruit"))),
        row(panel("Мастерская: кирпич, плитка и металл", blocks("RedBricks Tiles Mosaic Patina RustPlates Stripes Grate SteelLamp"), blocks("Gears Pipes Fan Coils Gauges Boiler Engine"))),
        row(panel("Дальние земли: деревья и их доски", blocks(FAR), cubes(FAR, PLANKS)),
            panel("Дальние земли: камень и самоцветы", blocks("Granite Marble RedSandstone Obsidian Jade SilverOre RubyOre EmeraldOre"), cubes("Granite Marble RedSandstone Obsidian Jade Silver Ruby Emerald", PLANKS))),
        row(panel("Земля и природа", blocks("Grass Dirt Mud Sand Snow Ice Moss Mycelium Ash Magma Growth Cactus RedSand")), panel("Растения", models(24, 25, 26) + cubes("Hedge", {}))),
        row(panel("Древесина (стволы и доски)", blocks("Timber Birch Spruce Cherry Charwood Stalk"), cubes(WOODS, PLANKS)),
            panel("Кладка и отделка", cubes("Stone", {}) + blocks("Bricks MossBricks DarkBricks SandBricks Shingles"), blocks("Plaster Thatch Carved Vault") + cubes("Crystal Amethyst", CUBES)),
            panel("Ткань и стекло", blocks("Cloth") + cubes("Blue Green White", {}), cubes("Crystal Amethyst Ice Glass Ruby Emerald", CLEAR, "Clear")))]
    shown.add("Planks")
    missing = {n[6:] for n in titles if n.startswith("block_")} - shown
    if missing:
        sys.exit(f"Not on the sheet yet: {missing}")

    plain, variants = len(shown), sum(n.startswith("shape_") for n in titles)
    # Whole cubes of these stuffs are plain blocks already.
    same = sum(has("Cube", s) for s in "Oak Bricks MossBricks DarkBricks SandBricks Slate Basalt Clay Plaster Thatch Ice Red".split())
    placed = len(MODELS) - 1
    total = plain + placed + variants - same
    body += [
        row(panel("Механизмы и ловушки", models(15, 21, 22, 23, 31, 38, 40, 42, 43, 44)),
            f'<section class="panel sum"><h2>Сколько всего</h2><p><b>{plain}</b> цельных блоков, <b>{placed}</b> механизмов и растений<br><b>{len(shapes)}</b> форм из <b>{len(stuffs)}</b> материалов: <b>{variants}</b> вариантов<br>Всего разных блоков: <b>{total}</b></p></section>'),
        row(panel("Формы для строительства и мебель", "".join(kinds[:15]), "".join(kinds[15:]))),
        row(panel("Деревья и большие растения", "".join(trees[:12]), "".join(trees[12:]), kind="trees"))]
    page(out, resources, "blocks", "".join(body))

    head = '<tr><th></th>' + "".join(f"<th>{html.escape(t)}</th>" for t in stuffs.values()) + '<th class="sum2">Всего</th></tr>'
    lines = ""
    for shape in shapes:
        title = next(t for n, t in titles.items() if n.startswith(f"shape_{shape}_")).split("|")[0]
        lines += f'<tr><th class="name">{title}</th>' + "".join(f'<td><img src="parts/shape_{shape}_{s}.png"></td>' if has(shape, s) else '<td class="no">·</td>' for s in stuffs) + f'<th class="sum2">{sum(has(shape, s) for s in stuffs)}</th></tr>'
    page(out, resources, "shapes", f'<section class="panel"><h2>Все формы из всех материалов: {variants}</h2><table>{head}{lines}</table></section>', 260 + 73 * len(stuffs))
    print(plain, placed, len(shapes), len(stuffs), variants, total)


def page(out, resources, name, body, width=2650):
    fonts = (resources / "Fonts").resolve().as_uri()
    (out / f"{name}.html").write_text(f'<!DOCTYPE html><meta charset="utf-8"><style>{STYLE.replace("FONTS", fonts)} body {{ width: {width}px }}</style><body>{body}</body>')
    script = f"""const {{ chromium }} = require('playwright'); (async () => {{ const b = await chromium.launch(); const p = await b.newPage({{ viewport: {{ width: {width}, height: 1200 }} }});
    await p.goto({(out / f'{name}.html').resolve().as_uri()!r}); await p.evaluate(() => document.fonts.ready); await p.screenshot({{ path: {str(out / (name + '.png'))!r}, fullPage: true }}); await b.close(); }})();"""
    subprocess.run(["node", "-e", script], check=True)


if __name__ == "__main__":
    main(*(Path(a).resolve() for a in sys.argv[1:4]))
