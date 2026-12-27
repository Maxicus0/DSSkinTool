# SkinTool
Run build.bat. It builds the plugin and copies it to
D:\SteamLibrary\steamapps\common\DUNGEON SLASHER\BepInEx\plugins\SkinTool.
For another game folder: build.bat "E:\path\to\DUNGEON SLASHER"

## Making a skin
1. Play as the character in the skin you want to edit, use its transformation and skills once, and press F2.
   You get BepInEx\plugins\SkinTool\Export\<Character> <skin number> with:
   - skin.txt   already filled in
   - textures\  the sheets to edit
2. Copy that folder into BepInEx\plugins\SkinTool\Skins and rename it, for example "redcoat".
3. Edit the PNGs in textures (keep their names and size) and the name in skin.txt. Delete PNGs you did not change.
4. Pick the new cell on the preset screen. No restart or key press is needed.

The skin's ID is the id= line in skin.txt. It must be filled in, unique, without spaces and not 0.
New, edited and removed skin folders and PNGs are picked up within about a second (the game is told by the
system about changes, so nothing is polled).
The portrait is cut from your sheets automatically. Each skin also gets an entry in the codex's skin tab, after that character's last unlocked skin.
The preset screen's skin list is ordered the same way.

## Kill counts
Kills made while wearing a skin are counted for it in BepInEx\plugins\SkinTool\kills.txt.
The game still counts them for the base skin too, so its save data is unchanged.
The count goes by the skin's ID: changing the ID starts it from 0.

## Detailed art (optional)
Put illustration.png (transparent background, any size) next to skin.txt. The skin's codex popup then has
the game's buttons to switch to it and to view it full size. The popup shows it from the head to the thighs;
if the automatic framing is off, add illustration_crop=x,y,width,height (pixels from the top left) to skin.txt. This is for skins only, not pets.

## base and id
base = which game skin (0 is the default) or which game pet your pack is drawn over.
id = what tells your packs apart. Dumps leave it empty: fill it in with a unique name without spaces, for
example id=FrostWolf. The pack is not loaded until you do.

## Pets
Take the pet out and press F3. You get Export\Pet <number> with pet.txt (character=pet) and textures.
Copy it into Skins and edit it like a skin. It gets its own cell on the preset screen's pet list and an
entry in the codex's pet tab. In both places it comes after the last unlocked pet (at the very end while its
base pet is still locked). Picking the game's own cell takes the custom pet off.

## Source layout
- Core: plugin entry, per-frame loop, logging
- Packs: pack loading, folder watcher, kill counts
- Art: sheet replacing and exporting, portraits, illustrations
- Ui: preset screen (skins, pets) and codex patches

The int offsets in Ui are private game fields read from a dump; check them after a game update.
