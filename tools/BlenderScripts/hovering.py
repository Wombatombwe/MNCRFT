"""What hovers has strips of cloth or ice in place of legs: six of them, each in two pieces."""
from two_legs import plus
from winged import pair, wave


def hem(top=21, knee=11, parent="Body"):
    """The bones of the strips."""
    made = pair("Front", (4, top, 4), parent) + pair("Side", (7, top, 0), parent) + pair("Back", (4, top, -4), parent)
    return made + pair("FrontEnd", (4, knee, 5), "Front_") + pair("SideEnd", (8, knee, 0), "Side_") + pair("BackEnd", (4, knee, -5), "Back_")


# How they hang at rest.
HEM = dict(Front=(-4, 0, 3), Side=(0, 0, 8), Back=(10, 0, 3), FrontEnd=(8, 0, 0), SideEnd=(4, 0, 4), BackEnd=(10, 0, 0))


def flutter(p, t, much=1.0, times=1):
    """The hem waves, each strip a little later than the one before."""
    more = {}
    for i, (stem, late) in enumerate((("Front", 0.0), ("Side", 0.17), ("Back", 0.34))):
        more[stem] = (7 * much * wave(times * t, late=late), 0, 3 * much * wave(times * t, late=late + 0.2))
        more[stem + "End"] = (13 * much * wave(times * t, late=late + 0.2), 0, 5 * much * wave(times * t, late=late + 0.4))
        more[stem + "_R"] = (6 * much * wave(times * t, late=late + 0.5), 0, 0)
    return plus(p, **more)
