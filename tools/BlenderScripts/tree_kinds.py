"""Every kind of tree, described by its proportions. The rule in tree_maker.py is the same for all of them.

A new kind is one more entry here (or `like(...)` another one), then `trees.py <Name>`, and a line in Trees.cs that says where it grows.
Lengths are in metres, angles in degrees, and (low, high) is the range in which every single tree draws its own number.
"""
from dataclasses import dataclass, replace

KINDS = {}


@dataclass(frozen=True)
class Kind:
    name: str
    title: str
    # ---- The frame: a tree outside of it is thrown away and drawn anew.
    tall: tuple            # from the ground to the topmost leaf
    wide: tuple            # across the crown, its wider side
    # ---- Trunk
    trunk: tuple           # height of the trunk itself
    thick: tuple           # radius at the cut
    tip: float = 0.35      # the radius at the top as a part of it
    bend: float = 0.25     # how far the trunk wanders from a straight line
    lean: tuple = (0.0, 0.1)
    sides: int = 8
    flare: float = 1.55    # how much wider it is in the ground
    roots: tuple = (4, 6)
    root: tuple = (0.45, 0.8)
    # ---- Boughs
    boughs: tuple = (4, 6)
    along: tuple = (0.45, 0.95)   # from where to where on the trunk they grow
    reach: tuple = (1.1, 1.5)     # length of a bough
    shape: tuple = (1.0, 1.0, 0.6)  # how the length changes from the lowest bough to the topmost
    rise: tuple = (25, 55)        # angle over the horizon of the lowest and of the topmost
    curl: float = 15              # how much a bough turns up (or down) on its way
    twigs: tuple = (0, 0)         # bare side twigs on every bough
    # ---- Crown
    crown: str = "balls"          # balls, skirts, fronds, canes, bare, arms
    ball: tuple = (0.75, 1.0)
    flat: float = 0.75            # height of a ball as a part of its width
    top: tuple = (2, 3)           # balls around the top of the trunk
    core: int = 1                 # balls on the trunk, so that nobody looks through
    middle: float = 0.4           # chance of one more ball halfway along a bough
    sprays: float = 1.0           # loose sprigs that break the outline, for a square metre
    skirts: tuple = (6, 8)
    strands: tuple = (0, 0)       # hanging strands for a ball
    fruit: tuple = (0, 0)         # glowing fruit below the crown
    # ---- Looks
    bark: str = "furrows"
    barks: tuple = ("#1f140e", "#3a2518", "#553821", "#73502f", "#8f6a42")
    wood: tuple = ("#8a5a30", "#b98549", "#d9ab6b")
    leaf: str = "round"
    leaves: tuple = ("#16300f", "#2a5518", "#427a21", "#639f2e", "#8fc647")
    accent: tuple = ()
    moss: float = 0.5
    hoops: float = 0.6            # chance of brass hoops, and of glowing resin
    resin: float = 0.6
    ember: float = 0.0
    # ---- Age, see `aged`
    stage: str = ""
    part: float = 1.0             # how far it has grown

    @property
    def hangs(self):
        """Has strands that hang down."""
        return self.strands[1] > 0 or self.crown == "canes"


def kind(name, title, **more):
    KINDS[name] = Kind(name, title, **more)


# How old a tree is, from the seed on. The last one is the kind itself as it is described below.
STAGES = ("Sapling", "Young", "Middle", "")
# Trees that are small for ever: they are the young ones of another kind, and have no ages of their own.
SMALL = {"YoungOak": "Oak", "YoungCherry": "Cherry"}


def aged(kind, stage):
    """The same kind at an earlier age: its proportions, bark and leaves, but shorter, slimmer, with fewer boughs, and without brass at first."""
    if not stage:
        return kind
    middle = sum(kind.tall) / 2
    part = {"Sapling": min(0.15, 0.95 / middle), "Young": max(min(0.42, 4.6 / middle), 1.75 / middle), "Middle": max(0.66, 2.3 / middle)}[stage]

    def size(pair, by=part, least=0.0):
        return tuple(max(least, v * by) for v in pair)

    def count(pair, by, least=0):
        return tuple(max(least, round(v * by)) if v else 0 for v in pair)
    young = stage != "Middle"
    few = 0.6 if young else 0.85
    # What is small looks lumpier and a little wider for its height, as young trees do.
    full = part ** 0.8
    return replace(
        kind, name=f"{kind.name}_{stage}", stage=stage, part=part,
        tall=(0.35, 1.45) if stage == "Sapling" else (kind.tall[0] * part * 0.85, kind.tall[1] * part * 1.2),
        wide=(0.2, 1.35) if stage == "Sapling" else (kind.wide[0] * part * 0.8, kind.wide[1] * full * 1.2),
        trunk=size(kind.trunk, part, 1.05), thick=size(kind.thick, part ** 0.85, 0.07), bend=kind.bend * part, lean=size(kind.lean), sides=min(kind.sides, 6 if young and kind.crown != "arms" else kind.sides),
        roots=count(kind.roots, few, 3) if kind.roots[1] else (0, 0), root=size(kind.root, full),
        boughs=((0, 0) if young else (0, 2)) if kind.crown == "arms" else count(kind.boughs, few, 3 if kind.crown != "skirts" else 1), reach=size(kind.reach, full),
        twigs=(0, 1) if young and kind.twigs[1] else kind.twigs, ball=size(kind.ball, part ** 0.62, 0.3), top=(1, 1) if young else (1, max(1, kind.top[1] - 1)), core=min(kind.core, 1 if young else 2),
        middle=0.0 if young else kind.middle * 0.6, skirts=count(kind.skirts, few), strands=count(kind.strands, few, 1), fruit=(0, 0),
        hoops=0.0 if young else kind.hoops * 0.6, resin=0.0 if young else kind.resin * 0.5)


def like(old, name, title, **more):
    KINDS[name] = replace(KINDS[old], name=name, title=title, **more)


# ---------------------------------------------------------------------------------------------- broad leaves
kind("Oak", "Дуб", tall=(5.0, 7.0), wide=(3.9, 5.8), trunk=(3.1, 5.1), thick=(0.27, 0.36), bend=0.28, boughs=(5, 7), along=(0.42, 0.95), reach=(1.1, 1.6),
     rise=(18, 55), ball=(0.8, 1.1), flat=0.74, top=(2, 3), middle=0.35)
like("Oak", "GoldOak", "Золотой дуб", leaves=("#4a2608", "#85480c", "#bd7413", "#e3a024", "#f8cd55"))
like("Oak", "GreatOak", "Дуб-великан", tall=(7.8, 11.0), wide=(6.2, 8.8), trunk=(5.4, 8.2), thick=(0.48, 0.6), bend=0.4, boughs=(7, 9), along=(0.36, 0.95), reach=(2.0, 2.8),
     rise=(12, 58), ball=(1.1, 1.45), flat=0.68, top=(2, 3), core=2, middle=0.5, sprays=0.5, roots=(6, 8), root=(0.8, 1.25), moss=0.8)
like("Oak", "YoungOak", "Молодой дуб", tall=(2.9, 4.4), wide=(2.0, 3.1), trunk=(2.0, 3.0), thick=(0.15, 0.2), bend=0.16, roots=(3, 4), root=(0.25, 0.45), boughs=(4, 6), reach=(0.5, 0.8), ball=(0.55, 0.75), flat=0.9, top=(1, 2), middle=0.1,
     moss=0.2, hoops=0.5, resin=0.3)
kind("Birch", "Берёза", tall=(6.0, 8.6), wide=(2.3, 3.7), trunk=(4.6, 7.0), thick=(0.15, 0.2), tip=0.3, bend=0.16, flare=1.35, roots=(3, 4), root=(0.25, 0.45), boughs=(7, 10), along=(0.38, 0.97),
     reach=(0.75, 1.05), shape=(0.8, 1.0, 0.45), rise=(35, 62), curl=-22, ball=(0.5, 0.7), flat=1.0, top=(1, 2), core=3, middle=0.1, strands=(1, 2), bark="birch",
     barks=("#1c1a1a", "#8d8a84", "#c9c5bc", "#e2dfd6", "#f4f2ec"), wood=("#b98f5c", "#dfbd86", "#f2dcae"), leaf="small",
     leaves=("#1f3a12", "#39611b", "#5a8a28", "#85b23a", "#b4d65c"), moss=0.15)
like("Birch", "GoldBirch", "Золотая берёза", leaves=("#5a3408", "#99630f", "#d09a1c", "#f0c437", "#ffe67c"))
kind("Maple", "Клён", tall=(5.6, 8.0), wide=(4.0, 5.9), trunk=(3.8, 6.3), thick=(0.22, 0.3), bend=0.2, boughs=(6, 8), along=(0.34, 0.95), reach=(1.15, 1.6), shape=(1.0, 0.95, 0.45), rise=(30, 65),
     ball=(0.75, 1.0), flat=0.86, top=(2, 3), middle=0.3, bark="plates", barks=("#241a18", "#40302b", "#5f4a42", "#7d675c", "#9c867a"), wood=("#a2522a", "#cf8048", "#e9a970"), leaf="star",
     leaves=("#3d0a08", "#771510", "#b02a17", "#dd5526", "#f8944a"), moss=0.3, resin=0.8)
kind("Cherry", "Вишня", tall=(4.2, 6.0), wide=(4.6, 6.8), trunk=(2.5, 3.4), thick=(0.2, 0.28), bend=0.45, lean=(0.1, 0.35), boughs=(5, 6), along=(0.5, 1.0), reach=(1.5, 2.1), shape=(1.0, 1.0, 0.8), rise=(22, 50),
     curl=8, ball=(0.8, 1.1), flat=0.5, top=(1, 2), middle=0.6, bark="bands", barks=("#1e1113", "#3b2226", "#57343a", "#7a4d52", "#a0717a"), wood=("#a0504e", "#cc7c74", "#e6a698"), leaf="bloom",
     leaves=("#7d2f54", "#b8577f", "#de86a8", "#f5b7cd", "#ffe6ef"), moss=0.3)
like("Cherry", "YoungCherry", "Молодая вишня", tall=(2.8, 4.2), wide=(2.2, 3.3), trunk=(1.8, 2.6), thick=(0.13, 0.18), bend=0.22, lean=(0.05, 0.15), roots=(3, 4), root=(0.25, 0.4), boughs=(4, 5), reach=(0.65, 0.95), ball=(0.55, 0.75), flat=0.7,
     top=(1, 2), middle=0.2, moss=0.1, hoops=0.5, resin=0.3)
kind("Acacia", "Акация", tall=(4.0, 6.2), wide=(5.2, 7.8), trunk=(1.9, 3.3), thick=(0.18, 0.25), tip=0.6, bend=0.4, lean=(0.2, 0.5), roots=(3, 5), boughs=(4, 5), along=(0.62, 1.0), reach=(1.9, 2.7), shape=(1.0, 1.0, 1.0),
     rise=(34, 52), curl=-14, ball=(1.05, 1.5), flat=0.28, top=(1, 1), core=0, middle=0.0, sprays=1.2, bark="furrows", barks=("#2a1710", "#4a2c1d", "#6c462e", "#8f6444", "#b28860"),
     wood=("#973a14", "#c95c25", "#e58243"), leaf="small", leaves=("#2b330d", "#4b5a17", "#6f8224", "#99ab38", "#c5cf62"), moss=0.0)
kind("Willow", "Ива", tall=(4.8, 6.8), wide=(4.6, 6.8), trunk=(3.1, 4.7), thick=(0.3, 0.4), bend=0.35, roots=(6, 8), root=(0.6, 1.0), boughs=(6, 7), along=(0.55, 1.0), reach=(1.9, 2.6), shape=(1.0, 1.0, 0.7), rise=(38, 62),
     curl=-55, ball=(0.8, 1.05), flat=0.62, top=(2, 2), middle=0.2, sprays=0.7, strands=(6, 8), bark="furrows", barks=("#171611", "#2c2a1e", "#45422e", "#625d42", "#837c5b"),
     wood=("#5a3c20", "#80592f", "#a67c48"), leaf="long", leaves=("#1b3011", "#34561e", "#527c2c", "#789f3e", "#a8c660"), moss=1.0)

# ---------------------------------------------------------------------------------------------- needles
kind("Spruce", "Ель", tall=(7.0, 12.0), wide=(3.2, 5.0), trunk=(6.2, 10.8), thick=(0.2, 0.3), tip=0.2, bend=0.08, lean=(0.0, 0.06), roots=(4, 6), boughs=(2, 4), along=(0.1, 0.17), reach=(0.35, 0.6), rise=(-5, 5), curl=-8, crown="skirts", skirts=(7, 9),
     sprays=1.0, bark="plates", barks=("#170f0b", "#2e1e15", "#493123", "#664835", "#86654d"), wood=("#5a3c20", "#80592f", "#a67c48"), leaf="needles",
     leaves=("#0d2219", "#183c27", "#285936", "#3f7a47", "#67a05c"), moss=0.5)
like("Spruce", "SnowSpruce", "Заснеженная ель", accent=("#a9bfd6", "#d5e2ef", "#f6fafd"), moss=0.0)
kind("Redwood", "Секвойя", tall=(17.0, 26.0), wide=(5.0, 7.4), trunk=(16.0, 24.0), thick=(0.72, 0.9), tip=0.18, bend=0.15, lean=(0.0, 0.1), sides=12, flare=1.5, roots=(7, 9), root=(0.9, 1.4), boughs=(3, 5), along=(0.24, 0.4), reach=(1.0, 1.9),
     rise=(-8, 12), curl=10, crown="skirts", skirts=(9, 11), sprays=0.7, bark="strips", barks=("#26100b", "#4a2016", "#703325", "#964c38", "#ba6e54"), wood=("#6b2217", "#953c29", "#b75e45"), leaf="needles",
     leaves=("#0c1f12", "#16371c", "#265328", "#3e7436", "#669c4c"), moss=0.9)

# ---------------------------------------------------------------------------------------------- hot and dry
kind("Palm", "Пальма", tall=(5.2, 9.2), wide=(3.2, 4.6), trunk=(4.6, 8.2), thick=(0.16, 0.22), tip=0.62, bend=0.35, lean=(0.5, 1.5), roots=(5, 7), root=(0.2, 0.32), flare=1.7, boughs=(8, 11), crown="fronds", fruit=(2, 4), sprays=0,
     bark="rings", barks=("#3b2614", "#62431f", "#8a6433", "#b08a50", "#d3b27a"), wood=("#a17a3f", "#cfa766", "#e8ca90"), leaf="frond", leaves=("#16330f", "#285719", "#447f25", "#6ba937", "#a3d35c"),
     accent=("#3a2110", "#5f3a1c", "#8d5f33"), moss=0.0, resin=0.35)
kind("Cactus", "Кактус", tall=(2.0, 4.6), wide=(0.6, 2.9), trunk=(1.9, 4.4), thick=(0.24, 0.34), tip=0.8, bend=0.06, lean=(0.0, 0.08), sides=12, flare=0.95, roots=(0, 0), boughs=(0, 3), along=(0.25, 0.6), reach=(0.5, 0.75), crown="arms",
     bark="ribs", barks=("#0f2a16", "#1c4a22", "#2f6e30", "#4c9241", "#7cb95f"), wood=("#8fae5a", "#b9d07e", "#dcebaa"), leaf="bloom", leaves=("#6d1440", "#b02a62", "#e25a8c", "#f79ab8", "#ffe08a"), moss=0.0, hoops=0.45, resin=0.3)
kind("DeadTree", "Сухое дерево", tall=(3.0, 5.4), wide=(1.8, 4.2), trunk=(2.6, 4.2), thick=(0.17, 0.26), tip=0.3, bend=0.45, lean=(0.05, 0.4), roots=(4, 6), boughs=(4, 6), along=(0.4, 0.97), reach=(1.1, 1.8), shape=(1.0, 0.9, 0.6), rise=(20, 60), curl=25,
     twigs=(1, 3), crown="bare", bark="furrows", barks=("#3a332c", "#5c5248", "#81756a", "#a5998b", "#c8bcae"), wood=("#8a7a66", "#b3a28a", "#d4c6ae"), moss=0.0, hoops=0.5, resin=0.4)
like("DeadTree", "BurntTree", "Обгоревшее дерево", tall=(4.0, 9.0), trunk=(3.6, 7.6), wide=(1.9, 5.2), thick=(0.2, 0.32), boughs=(5, 7), reach=(1.2, 2.1), barks=("#0a0808", "#171312", "#282220", "#3d3532", "#5a504b"), wood=("#1e1917", "#3b302a", "#5c4a3e"),
     ember=1.0, hoops=0.3, resin=0.0)
kind("Bamboo", "Бамбук", tall=(6.0, 11.5), wide=(1.9, 4.6), trunk=(5.6, 9.6), thick=(0.07, 0.1), tip=0.6, bend=0.25, lean=(0.1, 0.5), sides=6, flare=1.1, roots=(0, 0), boughs=(5, 9), crown="canes", bark="cane",
     barks=("#24400f", "#436e1b", "#689a2b", "#90bf45", "#c3e07c"), wood=("#a5cd58", "#dcf0a0", "#f2fad0"), leaf="long", leaves=("#1d3a10", "#345f1a", "#548728", "#7db03c", "#afd85f"), moss=0.0, hoops=0.0, resin=0.0)

# ---------------------------------------------------------------------------------------------- trees of the deep
kind("LanternTree", "Фонарное дерево", tall=(3.8, 7.0), wide=(4.0, 6.8), trunk=(2.8, 5.0), thick=(0.2, 0.3), tip=0.6, bend=0.35, roots=(5, 7), root=(0.5, 0.9), boughs=(5, 6), along=(0.7, 1.0), reach=(1.3, 2.0), shape=(1.0, 1.0, 1.0), rise=(25, 45), curl=-20,
     ball=(0.95, 1.35), flat=0.36, top=(1, 2), core=0, middle=0.2, fruit=(3, 6), leaf="round", leaves=("#0c2420", "#144238", "#1f6650", "#348f68", "#63bd86"), barks=("#15120f", "#2a241d", "#44392c", "#62533f", "#827055"), moss=1.0, hoops=0.5, resin=0.7)
