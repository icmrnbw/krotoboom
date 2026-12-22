# Dark comic style: drawing sources

Python (numpy, opencv-python-headless, Pillow). These draw the approved sample; nothing here is used by the game yet.

- `eng.py`: ink outline, halftone shading, shapes. Style key: `comic`.
- `mole.py`: `mole(cv, team, kind, x, y, h, flip, weapon, aim)`; kinds `heavy`, `lean`, `small`. `python3 mole.py out.png` draws the line-up.
- `scene.py`: the whole sample frame. `python3 scene.py comic out.png`. `FP` is the path to the Rubik variable font.
- `reference/2-comic.png`: the frame Ernest chose.
