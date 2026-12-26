<p align="center">
  <img src="https://raw.githubusercontent.com/Sokenzane/REPO-BouncyCastle/main/icon.png" alt="" width="160">
</p>

# Bouncy Castle

**Adds a bouncy castle small enough to carry and big enough to jump in. Your friends bounce inside while you run from the monsters.**

The castle is sold in the shop. Hold **E** on it and you are inside a 16-metre room with a bouncing floor, a slide and two mushrooms.

Every player needs the mod, in the same version. The host's settings are used.

## How to use it

1. Buy it in the shop ($8K). You can try it there for free.
2. Aim at it from within 2 m and **hold E** for 0.8 seconds to go in. What you are holding stays outside.
3. Hold **Jump**, or press it just before you land, to bounce higher. Landing hard next to a friend sends them flying.
4. To leave, walk through **EXIT / SORTIE** or hold E on the door. You come out beside the castle, wherever it is now.

## Carrying your friends

The room moves with the castle. Walk, brake or turn, and the floor leans. Turn the castle over with the game's rotate control, and everyone inside falls onto the canopy.

On a steep slope players fall over; press Jump to get up once the room settles. Put the castle down and the room levels itself. The exit is closed while the room is tipped, but holding E on the door still works.

## Air, monsters and repairs

The air bar shows what is left and hides while the castle is full. A full castle lasts two minutes with people inside. Aim at it from outside and **tap E** to pump, 5% per tap. An empty castle also refills by itself in a minute.

Monsters within 12 m hear an occupied castle, and one that stays beside it for 2 seconds claws a hole in it. Shots, explosions, melee hits and hard throws can puncture it too. **Hold E for 4 seconds** from outside to patch the hole.

<details>
<summary>Punctures and patches in detail</summary>

- A punctured castle hisses, its lights turn red and it is flat 12 seconds later. At zero air, everyone inside tumbles out.
- For 8 seconds after a puncture, nothing can puncture it again. After that, a second hole during the leak bursts it.
- Nothing can puncture it while someone is patching it.
- After a patch it inflates in 8 seconds. Each patch leaves a tape cross on the castle.
- You get two patches per castle and per level. The next puncture destroys the castle.
- One throw or one explosion counts once, even if the castle then hits a wall.

</details>

<details>
<summary>What happens to players and items</summary>

- Bouncing, landing and tumbling inside do no damage. Shaking or throwing the castle also gives the players inside a small hop.
- An empty castle fits in the inventory. With someone inside, it has to be carried.
- Starting an extraction leaves everyone inside. If the extraction point takes the castle, they come out first.
- When the last player leaves, items left inside come out too, beside the castle, at its last safe spot or in the truck.
- If a player dies inside, their head is moved outside.
- In the shop, the castle never runs out of air and cannot be punctured.

</details>

## Installation

Use a mod manager (r2modman, Thunderstore Mod Manager): it also installs BepInEx and REPOLib. By hand, copy `BouncyCastle.dll` into `BepInEx/plugins/`.

## Configuration

All settings are in the BepInEx config (REPOConfig shows them in game).

<details>
<summary>All settings</summary>

| Section | Settings |
|---|---|
| General | Enabled, Language (English), Volume (65%) |
| Shop | PriceK (8), MaxInShop (1), MaxOwned (1) |
| Bounce | Strength (1), MaxHeight (5 m), Shaking, MaxTilt (180°: 25 only leans, 0 keeps the floor level) |
| Air | DrainSeconds (120), RefillSeconds (60), Patches (2), PunctureGraceSeconds (8), ImpactSpeed (15 m/s) |
| Monsters | Radius (12 m), Interval (10 s) |
| Developer | DevMenuEnabled, DevMenuKey (Delete) |

The Shop settings take effect after a game restart.

</details>

<details>
<summary>Language: English and French</summary>

Set `Language` in the "1. General" section to `English` (default), `French` or `Auto`. `Auto` follows the game's own language setting. Each player picks their own, and it applies right away.

</details>

<details>
<summary>Host test menu (off by default)</summary>

Turn on `DevMenuEnabled` and press Delete, or use the optional [Sokenzane Mods Dev Menu](https://thunderstore.io/c/repo/p/Sokenzane/Sokenzane_Mods_Dev_Menu/) (**F9**). It can spawn a castle, change its air, puncture, burst, patch, shake or tip it, and change the bounce strength.

</details>

## AI disclosure

This mod was made with generative AI. The code, texts and 3D were made by OpenAI GPT-6.3 Astra, with later fixes and changes by Anthropic's Claude, who also did the design document, icon and review. Sokenzane designed, directed and tested the mod.

## Source and license

Source code: [github.com/Sokenzane/REPO-BouncyCastle](https://github.com/Sokenzane/REPO-BouncyCastle). MIT license. Made by Sokenzane.
