"""Three fish for the lettering that the user picked. Only straight cuts, like its letters. Run it the way draw.py is run."""
import sys
from draw import CORAL, NIGHT, PAPER, TEAL, capital, fill, line, place, save, write

def cut(points, color): return fill("M" + "L".join(f"{x} {y}" for x, y in points) + "Z", color)
def letters(word, x, y, scale=1): return place(write(word, lambda c: capital(c, NIGHT), 11), x, y, scale, 0, .2)

def whole_s():
    """The S itself is the fish, and it jumps over the other letters."""
    return [cut([(36, -44), (8, -74), (40, -66), (36, -92), (66, -72), (70, -92), (100, -46)], CORAL),
            line("M96 -34H34L15 -15V14L34 33H56L75 52V68L56 85H14", NIGHT, 30), cut([(24, 70), (-22, 50), (-8, 85), (-22, 120), (24, 100)], NIGHT),
            cut([(92, -49), (126, -47), (152, -31), (122, -25), (143, -14), (120, -13), (92, -19)], NIGHT),
            cut([(103, -43), (123, -37), (114, -30), (104, -33)], PAPER), line("M89 -49L82 -34L89 -19", TEAL, 4.500)]
def sailfish():
    """The fastest fish there is."""
    return [cut([(152, 50), (160, 16), (150, -12), (128, -22), (118, -6), (106, -18), (96, 2), (82, -8), (74, 16), (58, 8), (50, 60)], CORAL),
            line("M132 44L130 -2", TEAL, 3.600), line("M110 48L104 4", TEAL, 3.600), line("M88 52L80 14", TEAL, 3.600),
            cut([(240, 54), (174, 49), (152, 41), (112, 45), (58, 58), (36, 62), (8, 20), (17, 62), (0, 114), (38, 80), (62, 84), (50, 102), (80, 88), (112, 92), (84, 128), (130, 92), (154, 82), (176, 64)], NIGHT),
            cut([(150, 49), (168, 54), (159, 63), (149, 60)], PAPER), line("M138 48L130 64L138 84", TEAL, 4.500)]
def piranha():
    """Only the head, with its mouth open."""
    return [cut([(60, 16), (46, -16), (38, 0), (20, -18), (18, 6), (-6, -2), (6, 46), (30, 40)], CORAL),
            cut([(6, 40), (36, 12), (82, 8), (112, 26), (128, 52), (58, 72), (122, 98), (104, 120), (56, 126), (18, 106), (0, 76)], NIGHT),
            cut([(122, 54), (58, 72), (116, 95), (108, 76)], CORAL),
            cut([(127, 52), (117, 74), (107, 58)], PAPER), cut([(106, 58), (97, 76), (88, 63.500)], PAPER), cut([(87, 63.500), (80, 75), (73, 67.700)], PAPER),
            cut([(121, 97), (116, 78), (103, 90)], PAPER), cut([(102, 89.700), (96, 78), (85, 83)], PAPER),
            cut([(70, 22), (106, 38), (94, 47), (74, 44)], PAPER), cut([(86, 29), (100, 35.300), (94, 43), (85, 40)], NIGHT), line("M42 32L30 64L44 98", TEAL, 5.500)]

LOGOS = {"fish-s": ((228, 228), TEAL, place(whole_s(), 46, 100, 1, 0, .1)), "fish-s-name": ((572, 238), TEAL, place(whole_s(), 50, 104, 1, 0, .2) + letters("KIPPR", 162, 104)),
         "fish-sail": ((166, 166), TEAL, place(sailfish(), -74, 118, 1.1, -32)), "fish-sail-name": ((784, 206), TEAL, place(sailfish(), 6, 56, 1.12, -6) + letters("SKIPPR", 306, 72)),
         "fish-bite": ((148, 148), TEAL, place(piranha(), 11, 21)), "fish-bite-name": ((650, 180), TEAL, place(piranha(), 12, 32, 1.05) + letters("SKIPPR", 186, 46))}
TEXT = {"fish-s": ("1  The S is the fish", "It jumps over the other letters."), "fish-sail": ("2  Sailfish", "The fastest fish in the sea."),
        "fish-bite": ("3  Piranha", "Only the head, with its mouth open.")}
if __name__ == "__main__": save(LOGOS, sys.argv[1])
