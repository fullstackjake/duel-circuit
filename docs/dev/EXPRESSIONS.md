# Duelist expressions

The opponent and tag partner react beside their LP with a speech bubble, a flash and a change of face.
The 21 characters below each have three expressions in addition to their normal portrait. Others keep
their normal portrait during reactions.

| Expression | When it shows | Look for |
|---|---|---|
| **smug** | A big summon or a hard hit on you | Confident grin or a raised eyebrow |
| **hurt** | They take 1,500 or more damage | A wince or startled eyes |
| **desperate** | They stay at 1,000 LP or less | Sweat, gritted teeth or an intense stare |

## Adding expressions

Start each expression from the current `art/portraits/<id>.png`. Keep the normal file. Edit the face alone,
keeping the head in place and preserving the original pose, outfit, props, lighting and ink. Export three
separate full-size transparent PNGs with exactly the original dimensions and crop. The game fits each
file when it loads. Keep the original resolution and transparency.

Use `<id>_smug.png`, `<id>_hurt.png` and `<id>_desperate.png` in `art/portraits/` for shipped art or
`mods/portraits/` for local overrides. Overlay each on the original to check the eyes, jaw and silhouette
for drift. Verify the files in a fresh build with `-portraitcheck <absolute screenshot folder>`.
The `-matcheck` duel captures include all three reactions for Tink and Hollis.

## Characters with expressions

| Id | Who | Look |
|---|---|---|
| `vera` | Vera, the Vanguard | Athletic young warrior-type in a red jacket with rolled sleeves, a ponytail, and a sword-shaped keychain on her deck box. |
| `old-gus` | Old Gus, the Fortress | Grizzled shop owner in a cardigan with elbow patches, reading glasses on a cord, and a deck box older than most customers. |
| `rookie-ryo` | Ryo, the Rookie | Eager teen in a school uniform with untied shoelaces, a brand-new deck box, and a notebook full of combos. |
| `tink` | Tink, the Tinkerer | Young inventor in a tool belt and oversized goggles, with red, green and yellow wind-up robots peeking from her pockets. |
| `hollis` | Professor Hollis, the Patient | Tweed-jacketed professor with round spectacles, a neat grey beard, and a stack of annotated rulebooks. |
| `burning-abyss` | Nerio Malebranche, of the Ninth Circle | Gaunt poet in a long charcoal coat with ember-red lining, ink-stained fingers, and a battered book of verse under one arm. |
| `altergeist` | Ione Wraith, the Trap Haunter | Pale, hooded figure with a glitching holographic visor and cables trailing from her sleeves like ghostly ribbons. |
| `yummy` | Chef Praline, of the Yummy Way | Bubbly pastry chef in a frilly apron and a tall chef's hat, carrying a tray of tiny desserts. |
| `infernity` | Ash Hollow, the Empty Hand | Hollow-eyed drifter in a torn dark coat with empty pockets turned out, holding nothing at all, on purpose. |
| `gouki` | Coach Gouki, of the Link Ring | Burly wrestling coach in a tracksuit and a championship belt, whistle around his neck, knuckles taped. |
| `maliss` | White Rabbit Maliss, of the Cyberse Wonderland | Girl in a cyber-punk Alice dress, white rabbit ears on a headset, and neon-pink circuit lines on her stockings. |
| `dragon-ruler` | Ignatia Blaze, of the Four Rulers | Fiery-haired adventurer in a four-colored elemental jacket (red, blue, green, brown) with dragon-tooth earrings. |
| `true-draco` | King Barrund, of the True Draco | Massive, bearded king in dragon-scale armor and a crown of horns, who never seems to leave his seat. |
| `unchained` | Abomination Rex, the Unchained | Hulking duelist bound in broken chains, wearing a cracked iron collar and a grin that says he snapped them himself. |
| `danger-dark-world` | Dottie Larkin, of the Dark World | Bright-eyed cryptid hunter in a rain-soaked parka covered in patches, binoculars around her neck and a blurry photo in her pocket. |
| `tenpai-dragon` | Kenta Mizorogi, the Tenpai Rush | Hot-blooded street duelist in a dragon-print bomber jacket with a mahjong tile hanging from a chain. |
| `elfnote` | Linden, the Elfnote Conductor | Slender conductor in a midnight-blue tailcoat, holding a slim baton, with tiny pointed ears and a perfect posture. |
| `spright` | Zia Sparks, of the Level Two | Hyperactive kid in a hoodie with electric-blue streaks, two tiny spark-charms clipped to her bag. |
| `k9-vanquish-soul` | Rafael Lezcano, of the K9 Unit | Sharp detective in a long trench coat with a canine-unit badge and a scarred hound-head emblem on his gloves. |
| `branded-despia` | Corin Vasse, of the Branded | Pale young man with a tattered dragon-scale cloak and one gold-burned arm, carrying himself like a fallen knight. |
| `ishizu-tearlaments` | Kelda Amin, the Archivist | Dark-skinned archivist in her forties: a charcoal blazer over a rust turtleneck, reading glasses pushed up into her braids, a tablet of old tournament records under one arm. |
