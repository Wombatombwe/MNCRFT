"""What flies: a pose tells the turns of every bone by its own name, and of a pair by the name without its side.
Turns of a pair are those of the left one; the right one does the same in a mirror, and what is told under "<name>_R" comes on top of that."""
from mathutils import Quaternion, Vector

from four_legs import SIDES, poses, wave  # noqa: F401
from voxel_character import turn


def solver(bones):
    def solve(p):
        turns, places = {"Root": Quaternion()}, {"Body": Vector(p["body"])}
        for bone, _, parent in bones:
            if parent is None or "Socket" in bone:
                continue
            stem, side = (bone[:-2], bone[-1]) if bone[-2:] in ("_L", "_R") else (bone, "L")
            x, y, z = p.get(stem, (0, 0, 0))
            if side == "R":
                more = p.get(bone, (0, 0, 0))
                x, y, z = x + more[0], -y + more[1], -z + more[2]
            turns[bone] = turns[parent] @ turn(x, y, z)
        return turns, places
    return solve


def ready(bones, **other):
    made = dict(body=(0, 0, 0), fall=(0, 0, 0), drop=(0, 0, 0), air=(0,))
    for bone, _, parent in bones:
        if parent and "Socket" not in bone:
            made[bone[:-2] if bone.endswith("_L") else bone] = (0, 0, 0)
    made.update(other)
    return made


def pair(name, place, parent):
    """A bone on each side. The parent is one of a pair too when its name ends with an underscore."""
    x, y, z = place
    return [(f"{name}_{side}", (s * x, y, z), parent + side if parent.endswith("_") else parent) for side, s in SIDES]
