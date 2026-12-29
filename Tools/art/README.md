# Art pipeline: dark comic

All pictures of the game are drawn by these scripts (numpy + OpenCV + Pillow + fontTools). No third-party art.

    pip install numpy scipy opencv-python-headless Pillow fonttools
    python3 build.py            # renders everything into Assets/Resources/Comic
    python3 sheet.py moles out.png   # contact sheet: moles | rigs | props | fx | gear

- `eng.py`   the drawing engine: ink outline of uneven width, flat colour -> halftone -> solid black, light from the upper left
- `mole.py`  the soldiers (three builds, nine poses), arms with weapons as a separate layer, graves
- `gear.py`  weapons, shells and tools
- `props.py` sandbags, wire, trees, furniture, flags
- `fx.py`    explosions, smoke, fire, water, comic words
- `bg.py`    ruined city, front line, airship
- `tiles.py` material sheets for blocks and ground; the game adds edge light, halftone and outline itself
- `cast.py`  the six moles with their faces, limbs and idle props, cut into parts for the skeleton of the game
- `hats.py`  hats from the shop of the gang: one drawing for all three heroes, hung on the joint of the head; how each head shifts them is in `Core/Gang.cs` (`Hats.Fit`)
- `ui.py`    plates, icons, stars and the title lettering
- `panels.py` cuts the pictures of the campaign page out of screenshots of the game (PictureTest, scene `postcards`)
- `icon.py`  the icon of the game (background, foreground and one-colour layers, a square for the store) and the splash picture, into `Assets/Icon`
- `reference/` the approved sample frame

Colour rules: ink `#0d0b0c`, sky `#c9563a`/`#7a221c`, bone `#ecd9ae`; red `#d2342a` and blue `#2b74c4` belong to the teams only.
