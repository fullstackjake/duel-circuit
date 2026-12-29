# Playing Duel Circuit

This guide covers duels, the deck editor, controls and settings. For the campaign, the shop and the post-game, see
[CAMPAIGN.md](CAMPAIGN.md). Back to the [README](../README.md).

- [The main menu](#the-main-menu)
- [Playing a duel](#playing-a-duel)
- [Chains](#chains)
- [Reading the board](#reading-the-board)
- [Tag duels](#tag-duels)
- [Free Duel](#free-duel)
- [Choosing a deck from a list](#choosing-a-deck-from-a-list)
- [The deck editor](#the-deck-editor)
- [Searching for cards](#searching-for-cards)
- [Gus's Time Capsule](#guss-time-capsule)
- [Controls](#controls)
- [Settings](#settings)
- [Animations](#animations)
- [Rarity and foils](#rarity-and-foils)
- [Replays](#replays)
- [Known issues (full list)](#known-issues-full-list)

## The main menu

| Menu item | What it does |
|---|---|
| **Campaign** | Your story mode. It shows where you are, for example "Continue: Rookie Cup (1/3 won)". With a save, **New game** sits on its right. |
| **Free Duel** | Any deck against any duelist you've unlocked, or watch two CPU duelists duel. |
| **Tag Duel** | Two against two, with any decks. |
| **Deck Editor** | Build decks with every card. |
| **Replays** | Watch, keep and share your past duels. |
| **Settings** | Sound, speed, motion, foils, how the board looks, colors, window and resolution, card pictures, and the controller's style and buttons. |
| **Import Cards** | Add your own card pictures from a zip or picture files ([CARD-PICTURES.md](CARD-PICTURES.md#import-from-the-game)). Shut during a campaign duel. |
| **About** | Licenses, credits and where to get the source code. |
| **Quit** | Close the game. |

Use the mouse, the arrow keys and **Enter**, or a controller's d-pad and **A**.

**The title screen and the menu's showcase.** Behind the title, rows of cards drift past, about a third of them in foil. With
fewer than 12 card pictures installed, the game fills the wall with plain cards (the card it draws itself when it has
no picture; see [CARD-PICTURES.md](CARD-PICTURES.md)). The big card on the right of the menu is your best card once you
have a campaign. Before that it is one of the starter decks' cards: a card with a picture if you have one, else a plain
card. It tilts as you move the mouse.

In this guide, **CPU duelists** are the computer players. Every CPU duelist, partner included, plays at full strength:
an early opponent is easy because of the deck they bring, not because they play badly.

## Playing a duel

### Who goes first

Every duel starts with a coin toss.

- **Win the toss:** choose **Go first** or **Go second**.
- **Lose the toss:** your opponent chooses.
- The toss screen gives you a tip when your deck usually does better going second. If the game has tested that match,
  it shows the result, for example "going second won 87% of test games; going first won 37%".

### Doing things with your cards

Duel Circuit plays like Master Duel: **click a card to act with it.**

1. Click a card in your hand or on the field.
2. A small menu opens beside it with what it can do now: **Summon**, **Set**, **Activate**, **Attack**, **To Defense**...
3. Click the action you want.
4. If the game needs a target or material, the cards you can pick glow and wear a small "Pick" tag. Click one. A card
   you picked reads "✓ Picked".
5. When you place a card, the zones it can go to light up ("Place here"). Click one. This matters for decks that care
   about columns, like Mekk-Knights.

**Cards revealed from your Deck** (Cyber Jar, for one) are shown in a tray on the board. A tag under each card says
what happens to it: Special Summoned, Set, added to your hand or sent to the Graveyard. When an effect Special Summons
several of your monsters, you do not answer one prompt per monster. One screen shows each monster with its position
switch and its zone. Pick the positions and zones for all of them, then press **Confirm** once. On a controller, **A**
flips a position switch or picks a monster up and puts it down on a zone, **X** confirms, **B** cancels a
move you started, and **Y** reads the card the frame is on.

**More tips:**
- Cards you can use right now have a gold border. For a word above them too (CAN PLAY, or TARGET when you are
  choosing cards), turn on **Action tags** in [Board display](#board-display).
- Click a Graveyard, your banished cards or your Extra Deck to look through them.
- Point at any card to read it in the side column. Click its picture for a bigger view.
- A card's detail shows its Attribute as a symbol on a coloured disc (Earth, Water, Fire, Wind, Light, Dark and Divine
  each have their own), or a Spell or Trap mark. Your opponent's plain cards read upright, not turned upside down.

**Changing phase:**
1. Click the **turn ring** on the center line, right of the board.
2. A **Change phase** panel opens. Click the phase you want.

Keys: **B** goes to the Battle Phase. **M** goes from the Battle Phase to Main Phase 2. **E** ends your turn.
On a controller, **B** with nothing open opens the same panel (see "The duel board in the Highlight style").

**On your opponent's turn,** a **Skip to my turn »** button shows on the board (key: **S**). It plays their turn at
full speed with no animations. It still stops when you can respond. When your turn comes, a list shows what they did.
(Not in tag duels.) On a controller, hold **B** for 1.5 seconds instead.

## Chains

When you can respond to something, a **Chain?** dialog opens over the field:

- Its title says what was just activated, for example "Your opponent activated ... Chain another card or effect?"
- It shows your cards that can respond. Click one to chain it.
- Click **Don't chain** to let it go.

While a chain builds, the top right shows each effect being activated, with its chain link number. Each card in the
chain gets a numbered badge. The chain then resolves from the last link back to the first.
Each of these fades half a second after its chain ends, and as soon as a new turn starts. They never draw over each
other.

### When the game asks "Chain?"

The **Chain** pill sets how often the game stops to ask. It sits beside your Deck, at the bottom right of the field,
and reads "Chain: AUTO" (or ON, or OFF). Click it to change it, or change **Chain prompts** in Settings.

| Setting | The game asks you... |
|---|---|
| **Auto** (default) | when your opponent activates, summons or attacks, or when one of your effects suits the moment |
| **On** | at every chance |
| **Off** | only for your own cards' effects right after your plays |

**Want to respond at a moment the game skips?** Hold **Shift** (or **LT** on a controller). The game asks you at the
next chance, whatever the setting.

New to chains? In the campaign, **Gus's Lessons** teach them in three short duels (see [CAMPAIGN.md](CAMPAIGN.md#guss-lessons)).

## Reading the board

**Your panel and your opponent's.** Each duelist has a panel at the left edge: yours at the bottom (blue), theirs at
the top (red). It shows the duelist, their name, their Life Points (LP) and their Deck.

**Life Points.**
- The LP bar has 8 segments of 1,000 LP. A white trail shows what was just lost.
- Each hit shows one number. It pops up big on the panel, beside the LP, then shrinks into a small chip there.
- The chip has a symbol: a sword for battle damage, a burst for effect damage, a coin for a cost, a heart for LP gained.
- A new hit or a new attack clears the old number. When the number appears, the attack arrow's damage preview goes.
- The bar warns you without relying on color: amber at half, red with stripes at a quarter, and at 1,000 or less it
  pulses and reads "! Low".

**Turns and phases.**
- A turn shows two banners at most. The first names whose turn it is and the turn number ("YOUR TURN · TURN 7", "MIKA'S TURN · TURN 6"). The second reads "BATTLE" when the Battle Phase starts. Banners are blue for your side and red for the opponent's.
- Standby, Main Phase 2 and End have no banner. The turn ring pulses briefly instead, and only when something happens in that phase.
- The turn ring on the center line shows the turn and phase: blue on your turn, red on theirs.
- The panel of the player whose turn it is reads "Your turn" or "Their turn"; the other one dims.
- The ring, the header at the top of the board and the lit panel change together, as the turn's banner appears.
- With **Reduced motion** on, a banner fades in and out in place, and the ring's pulse doesn't grow.

**Monsters.** ATK or DEF higher than the printed value shows in blue. Lower than the printed value shows in red.

**Field Spells.** While one is face-up, its artwork fades in over its owner's half of the field (if you've added card
pictures). The art is dimmed under a dark shade, so the zones and cards on top stay easy to see.

**Hints on the mat.** The waiting line ("Opponent is playing...", "Resolving...", "Paused") and the pile labels sit on a
dark plate, so they read on any mat.

**Your set cards** carry a small name tag, and you can still read them by pointing at them.

**Look at the whole field.** Hold **Space** (or **RT**) to hide whatever covers the board (a question, a menu, a card
list). Let go to bring it back.

**The icons over the mat:**

| Icon | Where | What it does |
|---|---|---|
| **Menu** | top left | Back to the main menu |
| **History** | top right | The duel log: everything that happened, in words |
| **Gear icon** | top right | Duel speed, Chain prompts, the text log, **Save replay** and Settings |

**Duel speed.** The **+** and **−** buttons change how fast the duel plays.

**The duel log names cards.** An attack reads like "Mika's Cyber Dragon attacks your face-down Man-Eater Bug". Your
own face-down cards are named to you; your opponent's never are. When you watch a duel or a replay, no face-down card
is named. Places are said in words, as you see the board: "your Monster Zone, leftmost", "opponent's Spell & Trap
Zone, 2nd from right", never a zone number. In a list of choices, a card's label gives its place in the row only when
two choices would otherwise read the same.

## Tag duels

Two against two, the Tag Force way. Choose **Tag Duel** in the main menu, or play the Tag Cups in the campaign.

**The rules:**
- Each team shares **one field, one Graveyard and 8,000 LP**.
- Each duelist has their **own Deck, hand and Extra Deck**.
- Turns go in this order: you, one opponent, your partner, the other opponent. Then it starts again.
- Only the duelist whose turn it is can play or respond. Their hand is the one in play.
- You play your turns; your partner (a CPU) plays theirs.
- The duelist in play is named on the board and in the log.

**Setting one up:** the Tag Duel screen has four seats (you, your partner and two opponents). Each seat has two boxes:
the duelist and their deck. Click a box to open its list (see
[Choosing a deck from a list](#choosing-a-deck-from-a-list)). Only the first seat can be **You**. The same duelist may sit in two seats.

## Free Duel

Play any deck against any duelist you've unlocked. Some duelists are open from the start. The rest join as you beat
them in the campaign. The No Limits duelists never appear in Free Duel. You can also make two CPU duelists duel each
other and watch.

Each side has a duelist box (**Change ▾**) and a deck box. The duelist list is titled **CHOOSE A DUELIST**. It shows
**MET** (duelists your save holds a win or a loss against), then **EVERYONE ELSE**, each A to Z. On the left side, **You**
is the first row. Picking a duelist also picks their first deck. The deck list is titled **CHOOSE THEIR DECK**: that
duelist's own decks first, then every deck A to Z. With no campaign save, everyone is under **EVERYONE ELSE**.

## Choosing a deck from a list

Long lists open as a list panel instead of stepping with `<` `>` arrows. In the campaign, two places pick a deck this
way: the **YOUR DECK** box on the campaign page, and the deck line ("Deck: ... Change ▾") on the screen before each
duel. The `<` `>` arrows beside those two boxes still work. They step through the same list in the same order, so use
them for a quick swap and the list when you have many decks.

These places have no arrows, only a box that opens the list:

| Where | List title |
|---|---|
| Free Duel, each side's duelist and deck | **CHOOSE A DUELIST**, **CHOOSE THEIR DECK** |
| Tag Duel, each seat's duelist and deck | the same two lists |
| Tag Cup page, your partner | **CHOOSE A PARTNER** |
| Orvel's Table, your stake | **CHOOSE YOUR STAKE** |
| Deck editor, **TEST AGAINST A BOT**: the bot and its deck | the same two lists, with the whole roster |
| Deck editor, the **Seen in duels** duel chip | **CARDS SEEN IN A DUEL** |
| Deck editor, **Recipe** | **BUILD FROM A RECIPE** |

Click the box to open the list. With the keyboard, move to the box and press **Enter**. Short lists of a few values
(settings, chips) stay as they were.

- **Partner.** Your Tag Cup partners are listed A to Z, each with the deck they bring and the first part of your bond
  with them. Their deck is still a `<` `>` stepper under the partner box.
- **Stake.** Your spare cards, cheapest first, each with its rarity and value in DP. Picking one stakes it.
- **Seen in duels.** **All n duels** comes first, then your duels newest first ("Last duel", "The duel before", "3 duels
  back"), each with its opponent and date.

**What the list shows.** Decks under headings, the deck you have now ticked and in view, and a panel that describes the
row under the cursor. The groups, the rows and the loaner rule (a win with a loaner pays half DP) are in
[CAMPAIGN.md](CAMPAIGN.md#your-decks-in-the-campaign) and
[CAMPAIGN.md](CAMPAIGN.md#stuck-scouting-advice-and-loaner-decks).

- Before a duel, the **Sort** chip above the list switches between **Newest first**, **Strongest first** and **A-Z**.
  The game keeps your choice. The campaign page's list has no sort chip. The recipe list in the editor has its own
  chip (see [Building from a recipe](#building-from-a-recipe)).
- Press **Esc** (or **B**, or click the **×** or anywhere outside the list) to close it with no change.

**Searching.** A list of more than 12 decks has a search line at the top. Just type: the list keeps the rows whose name,
owner or recipe contains what you typed. **Backspace** edits it, and **Esc** clears it before it closes the list.

**Keys and buttons:**

| Action | Keyboard | Mouse | Controller |
|---|---|---|---|
| Move one row | **Up** / **Down** (hold to repeat) | Wheel (one row a notch), or hover | D-pad up / down (hold to repeat) |
| Next / previous group | **Tab** / **Shift+Tab**, or **Ctrl+Down** / **Ctrl+Up** (**Cmd** on a Mac) | | **RB** / **LB** |
| Move one page (15 rows) | **Page Down** / **Page Up** | | **RT** / **LT** |
| First / last row | **Home** / **End** | | |
| Choose the row | **Enter** | Click it, or click **Choose** | **A** |
| Next sort (where there is a chip) | **F2** (**Shift+F2** goes back) | Click the chip (right-click goes back) | **View** |
| Second button (the recipe list: **Build as a new deck**) | **Shift+Enter** | Click the button | **Y** |
| Close with no change | **Esc** | Click outside, or the **×** | **B** |

The list stops at its first and last row; it doesn't wrap. While it is open, nothing under it acts. The left stick does
not step the list. On a controller, use the d-pad.

### The Recipe Book's order

The **Recipe Book** (campaign screen) lists recipes in one of three orders. Pick one with the **Newest**, **Strongest**
and **Circuit** buttons above the list, press **O** or **F2** to step to the next, or press **View** on a controller.
The game keeps your choice. The orders and their groups are in [CAMPAIGN.md](CAMPAIGN.md#the-recipe-book).

Switching the order regroups the list at once, with the same recipe still selected.

## The deck editor

Open **Deck Editor** from the main menu to build with every card. In the campaign, **New deck** and **Edit deck** open
it with only the cards you own (see [CAMPAIGN.md](CAMPAIGN.md#your-decks-in-the-campaign)).

The screen has three parts:

| Part | Where | What's in it |
|---|---|---|
| **Search** | right | Find cards (see [Searching for cards](#searching-for-cards)) |
| **Deck** | center | Your Main, Extra and Side Deck, with counts |
| **Tools** | left | The selected card, opening-hand odds, and test games |

Click a card to see it on the left: a white ring shows which card that is. Pointing at a card only lifts it a little,
so the left side stays on the card you clicked while you move to its buttons. The editor opens with the first search
result shown. In the campaign the card on the left shows how many copies you
own; in free play you have no collection, so it shows no ownership line.

### Reading your deck

**The tiles.** A Main Deck of up to 48 cards shows 12 large tiles to a row. From 49 cards it shows 15 smaller ones to a
row. Extra and Side are always one row of 15 small tiles. Press **Down** from the Main Deck and you land on the nearest
tile in the Extra Deck, because the rows differ in width.

**The Main header.** On the right of "Main 40" sits a label that says where the deck stands:

| Label | Colour | A click |
|---|---|---|
| "40 of 40 to 60 · Legal" | Green | Nothing |
| "40 of 40 to 60 · No ban list ▼" | Amber | Opens the ban list menu (free play, with **No limits** picked and no problems) |
| "37 of 40 to 60 · 2 problems ▼" | Red | Scrolls the block under the charts to the top and shows the first problem that names a card |

The block under the charts lists the problems first, then the text-shortfall notes, the Ban Passes, the analysis and the
deck's story. It scrolls: use the mouse wheel, the controller's right stick, or the scrollbar. The right stick scrolls it
when the controller's frame is on a problem or on the label.

**Marks on a tile.** A letter at the top right says what the card is: **M** (Main Deck monster), **S** (Spell),
**T** (Trap), **E** (Extra Deck monster). At the top left, a badge shows a limit or a problem:

| Badge | Means |
|---|---|
| Amber square with a dark digit | Limited to that many (1 or 2) |
| Red circle with ✕ | Forbidden |
| Red square | A problem: a card that wasn't out yet, one you don't own, or too many of a limited card |
| Blue **P** | A Ban Pass lets this card in |

A star at the bottom left marks a starter (see [Planning your opening](#planning-your-opening)). A starter has no gold
frame any more: gold now belongs to the controller's marker and to DP amounts.

**The left panel.** The card takes all the room it can. Its text scrolls only when it is longer than the box, and a
"▼ more" at the bottom says so. The **OPENING HAND** block shows only while a starter is marked. In the card's detail
the printings box ends "+28 versions · 29 copies" when a card has many. The **TEST AGAINST A BOT** block shows **Cancel**
only while games run, with "You've won 12 so far (60%)" under it. When the games end it shows your wins, your win rate
going first and second, and the average game length.

**Text sizes.** Nothing on this screen is smaller than 18 at the 1080 canvas (12 px in a 1280x720 window). **Settings**,
**Card text size** makes these larger: the card's text, the detail block, the opening-hand odds, the bot test's result,
the status line, the block under the charts, the three help lines and the keys line. The captions under results stay at
18 at every setting, because the grid leaves no room. Button and chip labels do not scale.

**The search column.** The chips and pickers are bigger. Each picker ends in a **▼**. A picker label that is too long is
cut, and its tooltip says it whole. The **Sort** picker shows its value alone ("Best match ▼"). The role chips are grey
until you turn one on. Under each result in the campaign, a caption says "own 2" or "not owned"; the condition of your
best copy is on the left, in the card's own-copies line. The three help lines under the results read: "Click a card to
see it. Click it again to add it." "In your deck, click it again to take it out. Drag works too." "Right-click: Side
Deck. Shift+click: at once."

**Hints for the last input.** After the mouse or keyboard, the editor shows the three help lines and, under the deck, a
keys line ("Enter add · Del remove · Ctrl+S save · Ctrl+Z undo · Ctrl+F or / search · Esc back"; **Cmd** on a Mac). After
you press a controller button, it shows only the controller's hint line. Move the mouse and the help comes back.

**The charts.** The Monster Levels chart has a key: "■ Lv 1-4  ■ Lv 5-6  ■ Lv 7+". Point at it for the tribute rule.

### Adding and removing cards

| To do this | Do this |
|---|---|
| See a card on the left | Click it (in the search results, your deck or a test hand) |
| Add a card | Click it in the search results, then click it again. **Shift+click** adds it at once. |
| Add a card to the Side Deck | Right-click it in the search results |
| Take a card out | Click it in your deck, then click it again. **Shift+click** takes it out at once. |
| Move a card between Main/Extra and Side | Right-click it in your deck |
| Move a card anywhere | Drag it. Drag it back onto the search results to take it out. |

Extra Deck monsters always go to the Extra Deck. After you take a card out, the ring moves to another copy of it (or
to its search result), never to the card that slides into the gap.

"Click it again" only works on a card you clicked yourself, while it stays where it was. When the editor moved the ring
for you (when it opens, after a card comes out, after the test hand closes), or the card has moved since (a card before
it came out, a search put it elsewhere), the next click only picks it, and the click after that adds or takes it out.
So one click too many never adds or takes out a card you didn't mean. If something changes by mistake, the message
beside that part of the deck has an **Undo** button.

Every change to the deck shows at once: the section's count shows **(+1)** or **(−1)**, and a message appears at the
right of the section's title with an **Undo** button. An add reads "+ Pot of Greed (2 of 3)": the copies in the deck,
then how many it may hold. Over a ban list's allowance it reads "+ Pot of Greed (2, 1 allowed)". Other messages: "− Pot
of Greed", "Pot of Greed → Side", "Undone: + Pot of Greed", and for bigger changes "Sorted", "Cleared 40 cards", "Built
from Stall Burn", "Imported my-deck.ydk", "Starter: Sangan". A new change replaces the message; quick adds of the same
card to the same section become one ("+ Pot of Greed ×2 (2 of 3)"), and its Undo takes them all back. A change shows
only its message: the status line under the bar is for lasting words (a refusal, a search note, "Saved my-deck."), and
the next change clears a refusal's line. Point at the message to keep it open. When one card goes in, out or moves, it also flashes (green when it goes
in, white when it moves; the gap closes when one comes out). A change the editor can't make (a fourth copy, a full Main
Deck, a card you don't own yet) shakes the card and says why in red (**Clear deck** on an empty deck says "The deck is already empty."). The message hides while the test hand, More,
the deck list or the bigger card view is open.

**Keys** (the ring keys below do nothing while you're typing in a box, and while the test hand or More filters is
open: close it first). **Enter** in the search box shows the first result; **Enter** again adds it. The shortcuts
further down work in more places.

| Key | In the search results | In your deck |
|---|---|---|
| **Enter** | Add the card with the ring | Add one more copy, to the section that copy is in (a Side Deck copy adds to the Side Deck) |
| **Shift+Enter** | Add it to the Side Deck | Move that copy between Main and Side |
| **Delete** or **Backspace** | Nothing | Take that copy out |
| Arrow keys | Move the ring | Move the ring |
| **Page Up** / **Page Down** | Turn the results page | Turn the results page |

**Shortcuts.** **Ctrl** and **Cmd** work the same on every computer. The help lines under the search results list them.

| Key | What it does | While you're typing in a box |
|---|---|---|
| **Ctrl+S** | Save | Works |
| **Ctrl+Z** | Undo | Does nothing (the box keeps the key) |
| **Ctrl+Y** or **Ctrl+Shift+Z** | Redo | Does nothing |
| **Ctrl+F** or **/** | Put the cursor in the search box, with its text selected | **Ctrl+F** works; **/** types a slash |
| **L** | Open the ban list menu | Types an L |
| **R** | Open the recipe list (campaign only; see [Building from a recipe](#building-from-a-recipe)). **R** closes it again, unless it has a search line: then **R** is typed into the search | Types an R |
| **Ctrl+Shift+S** | Save as... (a new name) | Works |
| **F2** | Rename... | Works |
| **P** | Find in packs for the selected card (campaign only) | Types a P |
| **T** | In the Find in packs panel: trade Card Tokens for the card (see below) | Types a T |
| **A** | Open the selected card, or the card in the bigger view, in the Album (campaign, your own collection, a card you own). **Esc** brings you back to the editor as you left it | Types an A |
| **C** | Open the **Your copies** tab for the selected card (campaign, your own collection); in the bigger card view it switches between **Card text** and **Your copies** | Types a C |
| **Esc** | Close the top thing, then leave (see below) | Only leaves the box |

- **Esc** closes one thing at a time, in this order (an open list (recipe, bot, Seen in duels), the Delete deck or Clear
  deck question, the name box, the label box, the name menu, the Import / Export menu, the ban list menu and the Find in
  packs panel close first, when open; the Card Trader's question closes before the panel): the "Save changes?" question,
  the bar that asks how to save, the bigger card view, the deck list, the test hand, the More filters. With none of them
  open, it goes Back.
- While the Album is open over the editor, the editor's keys wait. **Esc** or **B** closes the Album and returns you to the
  editor. See [Open in Album](CAMPAIGN.md#open-in-album-from-the-deck-editor).
- Undo and Redo do nothing while the bigger card view, the deck list, the bar that asks how to save, or the test hand
  covers the deck. Save and search do nothing under the bigger card view, the deck list and that bar.
- Nothing here works while you drag a card, and nothing but **Enter** (Save) and **Esc** (Cancel) works while the
  "Save changes?" question is open. The Delete deck and Clear deck questions take **Left**, **Right**, **Enter** and
  **Esc** and nothing else.
- The search box isn't selected when the editor opens, so the arrows and **Enter** work on the first result at once.
  Press **Ctrl+F** or **/** to type a search.

**The mouse wheel** scrolls the text of the card on the left from anywhere on the screen, except over the More filters
panel, the row of active filters and the bigger view you get by clicking the card's picture. While the text runs on, it
fades out with "▼ more" at the bottom.

**With a controller in the Cursor style** (the Highlight style has its own buttons: see "The deck editor in the
Highlight style"): **A** shows a card on the left; **A** again on the same card adds it (or takes that copy out).
**X** sends a result to the Side Deck, or moves a deck card between Main and Side, at once. Hold **A** and move to
drag. The right stick scrolls the card's text. **B** does what **Esc** does: it closes the top thing, then goes Back.
**Y**, **LB** / **RB**, **View** and the d-pad work as everywhere.

### The main buttons

The bar across the top has two rows. Each group has its own colour and every button has a small icon. Point at a button
to read what it does.

| Row | Buttons, left to right |
|---|---|
| Top | The deck's name, its **▼** menu, **Save** (blue), **New**, **Decks…** and **Copy**, **Import / Export ▼**, **Back** |
| Second | **Undo**, **Redo**, **Sort**, **Test hand**, **Recipe**, **Build around card**, **Auto-fix**, **Clear deck** (red outline) |

Under the bar, the status line sits on the left and the ban list box on the right (see [Ban lists](#ban-lists)).

| Button | Key | What it does |
|---|---|---|
| **Save** | **Ctrl+S** | Saves the deck. **● Unsaved** appears beside it while the deck has changes you haven't saved |
| **New** | | Starts an empty deck. Asks first if this one has unsaved changes |
| **Decks…** | | Opens one of your decks, grouped by label |
| **Copy** | | Saves a copy of this deck and keeps you working on the copy. The original stays as it was |
| **Import / Export ▼** | | Opens a menu (below) |
| **Back** | **Esc** | Leaves the editor. Asks first if there are unsaved changes |
| **Undo** / **Redo** | **Ctrl+Z** / **Ctrl+Y** | Takes back a change, or does it again |
| **Sort** | | Sorts Main, Extra and Side: monsters, then Spells, then Traps |
| **Test hand** | | Draws a test opening hand (5 or 6 cards) |
| **Recipe** | **R** | Campaign only (see below) |
| **Build around card** | | Campaign only: builds a deck from the cards you own, around the card on the left |
| **Auto-fix** | | Campaign only: makes the deck legal under the picked ban list with cards you own |
| **Clear deck** | | Takes every card out of Main, Extra and Side. From 10 cards it asks first (below). **Undo** brings them back |

In free play, **Recipe**, **Build around card** and **Auto-fix** stay in their places but are greyed out. Their tooltips
say "Campaign only". The campaign shows them all lit (see
[CAMPAIGN.md](CAMPAIGN.md#your-decks-in-the-campaign)).

**Import / Export ▼** opens three rows. **Up**, **Down** and **Enter** work in it, and **Esc** closes it.

| Row | Free play | Campaign |
|---|---|---|
| **Import from clipboard** | Reads a deck you've copied: a YDKE link or a `.ydk` file's text | Greyed out: "Free play only" |
| **Import a .ydk file…** | Opens a `.ydk` file | Opens a `.ydk` file; it becomes one of your recipes |
| **Export to clipboard** | Copies the deck as a YDKE link, to paste anywhere | Greyed out: "Free play only" |

A **YDKE link** is the deck-sharing link that EDOPro and deck websites make. A **`.ydk` file** is a deck file in the
format EDOPro uses.

**The deck's name menu.** The **▼** button at the end of the name field opens four rows:

| Row | Key | What it does |
|---|---|---|
| **Save as…** | **Ctrl+Shift+S** | Asks for a name and saves the deck under it (see "Names" below) |
| **Rename…** | **F2** | Asks for a new name and renames the deck |
| **Label / folder…** | | Asks for a label. Decks with the same label sit together in **Decks…**. Leave it empty for none. **Set label** (or **Enter**) sets it and marks the deck as changed: **Save** keeps the label. **Cancel**, **Esc** or a click outside changes nothing |
| **Delete deck…** | | Asks first, then deletes the deck's file (see below) |

A row that can't act on this deck is greyed out, and its tooltip says why.

**Delete deck…** opens a question: "Delete <deck file>?" It names the file and says "Its file is deleted for good. Undo
can't bring it back." **Delete deck** deletes it, along with the editor's recovery copy of its unsaved changes, and opens a new empty deck.
(A recovery bar that offers another deck stays.) **Cancel** keeps it. It deletes only the
file the deck was opened from or last saved to, never the name typed in the name field. It refuses, with the reason on
the row's tooltip, when there is nothing to delete or it must not go:

| The deck | The game says |
|---|---|
| Has no file yet (never saved) | "This deck has no file yet, so there is nothing to delete." |
| Is a built-in deck | "Built-in decks can't be deleted (only your own decks in mods/decks)." |
| Is a campaign deck, in free play | "Campaign decks are deleted from the campaign (Campaign > Edit deck)." |
| Is the deck you play in the campaign | "<deck> is the deck you play in the campaign. Choose another deck on the campaign page first, then delete this one." |
| Is locked in the Weekend Cup | "<deck> is in the Weekend Cup until you're out: it can't be saved over or deleted. Save as new keeps your changes." |

**Clear deck** with 10 cards or more in all asks "Clear all <n> cards from <deck>?" and says "Main, Extra and Side empty
out. Undo brings them back." **Clear deck** empties it. With fewer than 10 cards, it empties the deck at once.

**The questions** (Delete deck, Clear deck): the highlight starts on **Cancel**, so a stray **Enter** keeps your deck.
**Left** and **Right** move it, **Enter** presses the highlighted button. **Cancel**, **Esc**, a controller's **B** and a
click outside the question all cancel. A click on the question's own words does not.

#### Building from a recipe

In the campaign, click **Recipe** (or press **R**) to open **BUILD FROM A RECIPE**. It has three groups:

- **YOUR RECIPES**: the `.ydk` decks you imported.
- **UNLOCKED RECIPES**: decks you've unlocked in the Recipe Book and own at least a quarter of.
- **NEED MORE CARDS**: unlocked decks you own less than a quarter of. You can see them but not build them. The panel on
  the right says why.

Each row shows the deck's name, who plays it and "{n}% owned". The panel describes the deck under the cursor. A list of
more than 12 rows has a search line: type to search. The **Sort** chip switches between **Newest first**,
**Strongest first**, **A-Z** and **Most owned**, within each group. The game keeps your choice. The keys are the ones
in [Choosing a deck from a list](#choosing-a-deck-from-a-list).

- **Choose** builds the recipe over the deck you have open, filling the gaps from your collection. **Undo** takes it back.
- **Build as a new deck** (**Shift+Enter**, or **Y** on a controller) builds the recipe as a deck of its own and keeps
  the open one. If the open deck has unsaved changes, the editor asks "Save changes?" first. Then it builds and opens
  **Save as** with the recipe's name filled in ("Title (2)" if you already have a deck with that name). **Save** makes
  the new deck the open one. The old deck's file is not touched.
- **Cancel** in **Save as** (the button, **Esc**, **B** or a click outside) puts the editor back as it was before the
  build: the same cards, name and unsaved changes, and **Undo** as it was.
- A recipe's missing cards go on your wishlist when you build it. Cancelling **Save as** does not take them off.

**Bringing in an EDOPro deck:**
1. In the deck editor, click **Import / Export ▼**, then **Import a .ydk file…**.
2. Pick the `.ydk` file in the window that opens.

Or copy the file's text instead:
1. Open the `.ydk` file in a text editor (Notepad on Windows, TextEdit on a Mac).
2. Select all the text and copy it.
3. In the deck editor, click **Import / Export ▼**, then **Import from clipboard** (free play).

A YDKE link works the same way: copy it, then click **Import from clipboard**. Decks you save are `.ydk` files, so EDOPro can open
them too.

**Leaving with unsaved changes.** While **● Unsaved** shows, **Back**, **New**, picking a deck in **Decks…**, **Esc** and
the controller's **B** ask "Save changes to <deck>?" first:

| Choice | What happens |
|---|---|
| **Save** (or **Enter**) | Saves the deck, then does what you asked |
| **Don't save** | Throws the changes away, along with the editor's recovery copy of them, then does what you asked |
| **Cancel** (or **Esc**, **B**, or a click outside the question) | Closes the question; nothing else changes |

If the deck needs the "how to save" question below, the question closes and your action is dropped: choose there, then
press **Back** again. With no unsaved changes, these buttons act at once. **Delete deck…** keeps its own question (see
"The main buttons").

**Saving over a deck:** if your changes would replace a saved deck with a very different one, the editor asks:
**Overwrite it**, or **Save as new**. This question, the rename question and the "Unsaved changes ... were kept" recovery
bar sit across the top, over the status line and the ban list box. A deck you've never saved, or one you import, that has another deck's name asks
the same way.

**Names.** A deck's name holds up to 64 characters.
- **Save as...** asks for a name and saves the deck under it. The deck you started from stays as it was saved.
- **Rename...** asks for a name and renames the deck. No copy is left behind. In the campaign, your current deck, your
  partners' decks, wishlists, Library decks and a bracket in progress follow the new name.
- Change the name in the name field and press **Save**, and the editor asks **Rename**, **Save as new** or **Cancel**.
- A name another deck already has, in any capital letters, is refused: the editor says so and writes nothing. That
  includes the built-in decks. Changing only the capital letters of a name renames the deck.

**Built-in decks** can't be changed or renamed. Saving one makes your own copy under a new name.

### Find in packs

In the campaign, click **Find in packs** (left side, or in the bigger card view) or press **P** to see where the selected
card comes from, owned or not. The panel lists the packs on sale that hold it, each with its rarities, your odds of
pulling it, its price and a **Buy** button. Packs that arrive later come below, greyed out. **Buy** asks you to confirm,
then opens the pack over the editor as the shop does; **Done** brings you back with your collection updated. It isn't
offered in free play or on a borrowed (loaner) collection.

The Album's **Find in packs** (key **P** there) is the same panel: the same rows, keys and Card Trader row. One
difference: the Album names no pack from a set the shop hasn't reached. It shows one line, "Also in a pack that arrives
later.", where the editor lists those packs greyed out. A trade that finishes a set says so in the panel.

**Card Trader row.** While you have at least one Card Token, a **Card Trader** row sits above the packs. It trades your
tokens for one copy of the card, with the same rules as the [Card Trader](CAMPAIGN.md#the-card-trader):

- You get the card's least rare printing. The game picks the printing, and you can't choose it. The copy's condition is
  rolled like any copy from the shop.
- The button reads "Trade 2 Card Tokens for it", with "You have 5." beside it. When the Trader won't trade, the button is
  greyed and says why, in the Trader's words ("Can't trade: it costs 3 Card Tokens and you have 1", "Can't trade: enough
  for a deck", "Can't trade: first printed in 2008; the shop's era is up to 2004").
- It stops at 3 copies, and copies at the Grading Desk count. Under Historic Rules it takes only cards from the shop's
  era. When you edit a Library cup's deck, the cup's cards are the pool, as at the Library's Card Trader.
- It costs tokens only. No DP move. With no tokens, the row isn't there.
- Click the button, press **T**, or press **Enter** on the row. A question asks "Trade 2 Card Tokens for Dark Magician?":
  **Enter** trades, **Esc** or **Cancel** cancels. After a trade the panel updates in place, and you can put the new
  copy in your deck at once.
- On the keyboard or a controller, press **Up** from the first pack to reach the row; **A** presses it.
- The panel's "You own" line counts desk copies too: "You own 3 (1 at the Grading Desk): enough for a deck, so the
  Trader won't trade more."

### Ban lists

The editor checks your deck as you build: 40 to 60 cards in the Main Deck, up to 15 in the Extra and 15 in the Side,
and no more than 3 copies of a card. Choose a ban list and it checks that too: click its name (or press **L**) to open the list of ban lists, then click one,
or use the arrow keys and **Enter**.
The ban list box sits under the bar, at the right.

You can pick today's lists, or dozens of historic TCG lists from 2004 to 2026. A historic deck switches to its own era's list
when you open it.

**Which list a deck opens under** (Deck Editor from the main menu; the campaign picks its own list, as before):
- The editor opens on the newest TCG list.
- A deck with a list of its own opens under it: a historic deck, or a deck you saved after picking a list for it.
- A deck with none opens under the last list you picked by hand since you opened the editor, or else the newest TCG list.
- **New** keeps the list that's showing.
- **Save** remembers a list only if you picked it while that deck was open. For a new deck, a list you picked before
  starting it counts if it was still showing. A deck you never picked a list for keeps the list it had.

In free play, picking a list yourself counts as an unsaved change: **● Unsaved** shows, and **Back**, **New** and **Decks…**
ask first. In the campaign it changes nothing, because the circuit picks the list.

**"No limits"** checks only the deck size and 3 copies. If a free-play deck has no problems under it, the Main header's
label reads amber "No ban list ▼" instead of green "Legal". Click it to pick a list. The ban list menu lists the
current list once.

**When a deck isn't legal**, every card a problem names wears a red badge on its tile: **✕** (a red circle) when the card
is Forbidden, and a red square for any other problem (a card that wasn't out yet in that format, one you don't own, or
too many of a card limited to 1 or 2). A card within its limit keeps its amber square with a number, and a Ban Pass
card keeps its blue **P** unless a problem names it. Click a problem line that names a card to show that card's first
copy in your deck. Lines about the deck as a whole, like its size, can't be clicked. Only the first seven problems get
a line.

### Card versions

Some cards have more than one look or wording:

- **Alternate artworks:** arrows like `< 3 of 16 >` beside the picture switch between them.
- **Original text:** cards that were changed later (errata, or the Goat-format versions) have a switch between
  **Current text** and the original.

Your choice applies to every copy of that card in the deck, and to the copies you add after. All versions count as
the same card for limits and for your collection. In the campaign you can own copies of several versions at once (see
[Your copies](#your-copies) below and [CAMPAIGN.md](CAMPAIGN.md#a-4th-copy)). In the card's detail, the list of your
copies is grouped by version, with a line like "and 2 more versions" (in the editor, "+2 versions · 3 copies").

### Your copies

In the campaign, on your own collection, you choose which copies of a card a deck plays. Select a card and click
**Copies** (left side) or press **C**. The bigger card view opens on **Your copies**, with one row per version you own:
its rarity, printing, text and condition word, how many you have, and how many this deck plays.

- **+** picks the best copy of that version that isn't picked yet. **−** takes the last pick off. A deck holds at most 3 of a card, so you can't pick more than the deck has slots for.
- A copy at the Grading Desk is listed apart and can't be picked.
- **Clear picks** puts every slot of that card back on your best copies.
- Picks are saved with the deck. A pick counts as a deck change: **● Unsaved** shows, and **Undo** takes it back.
- The picked copies play in your duels. They don't play when you lend the deck to a tag partner.
- A pick is a preference, not a lock. You can still sell, grade or stake a picked copy. If a pick is away at the Grading
  Desk, gone, or doesn't fit the deck's text (for example, an original-text copy in a deck that plays the current
  text), its slot plays your next best copy. A card with such a pick wears an amber **!** chip, and its row says why.
- The **Copies** button and **C** are hidden on a loaner collection and in free play.

### Planning your opening

- **Opening hand odds** (left): select a card and click **Mark starter**. Do this for each card that can start your
  combo. A marked card wears a star on its tile. The **OPENING HAND** block then shows the exact chance to open at least
  one, going first and going second. It is not there until you mark a starter. Point at **Mark starter** for the same
  explanation.
- **TEST AGAINST A BOT** (left): click the duelist box and the deck box to choose a CPU duelist (any duelist in the
  game) and their deck, then click **Play 100 games**. Your deck plays
  100 quick games against them, and the editor shows your win rate going first and going second. While the games run,
  **Cancel** appears beside the button and the button counts the games ("Playing… 40 of 100").

## Searching for cards

Type in the search box at the top of the search panel. Everything you type must match.

### What you can type

| Type this | To find |
|---|---|
| `destroy` | Cards with "destroy" in the name or text |
| `"destroy all"` | That exact phrase |
| `-token` | Leaves out cards with that word. A `-` in front works on anything below too: `-ritual` leaves out Ritual cards. |
| `lv8`, `rank4`, `link2`, `scale5` | Monsters with that Level, Rank, Link rating or Scale |
| `atk>2500`, `def<=1000` | Monsters by ATK or DEF |
| `monster`, `spell`, `trap`, `tuner`, `synchro`, `xyz`, `link`, `quickplay`... | Card kinds |
| `dark`, `dragon`, `spellcaster`... | Monsters with that Attribute or Type, or cards with that word in the name |
| `handtrap`, `searcher`, `draw`, `removal`, `negate`, `wipe`, `revive` | Cards by their role |
| `does:banish`, `does:search`... | Cards by what they do (see below) |
| `@"burning abyss"` or `@burningabyss` | Every card in an archetype |
| `name:dark` or `$dark` | The word in the **name** only |
| `text:dragon` | The word in the **card text** only |
| `pend:destroy` | The word in a **Pendulum Effect** only |
| `dragon or spellcaster` | Either one. `lv4 dragon or spellcaster` means Level 4, and Dragon or Spellcaster. |
| `legal` | Cards legal under the chosen ban list |
| `limit:0`, `limit:1`, `limit:2`, `limit:3` | Forbidden, Limited, Semi-Limited, Unlimited |

**Spelling doesn't have to be perfect.** `blueeyes`, `blue eyes` and even `bleu eyes` find Blue-Eyes White Dragon. When
no card has your words in its name, the game says "showing close names".

**Which cards come first.** Cards whose name matches come first. After them, cards whose text has your words together, as
you typed them, come before the rest, the earliest in the text first: `destroy all` lists Dark Hole and Raigeki ahead
of cards that only have "destroy" and "all" somewhere. This works when the words are next to each other. A keyword at
the edge doesn't stop it (`spell destroy all` still ranks "destroy all"), but another term between the words does
(`destroy lv4 all`, `destroy limit:1 all`). **Name** only isn't ranked this way. Quotes still mean an exact phrase.

**Looks in:** the switch at the right of the box chooses where plain words look: **Name + text**, **Name** or **Text**.

### Quick filters

Under the box:
- **Chips:** Hand trap, Searcher, Draw, Sp. Summon, Revive, Removal, S/T removal, Negate, Banish, Board wipe. Click to
  turn one on or off.
- **Pickers:** card kind, Attribute, Type, Level, and **Sort**. Click for the next choice; right-click for the one before.

Every filter that's on shows in a row above the results. Click its **×** to remove it. The box's chip shows what you
typed.

**How many cards:** the count above the results is the real number ("14,415 cards"). Only the first 2,000 fit on the
pages, and past that the page label says "first 2,000".

**No results.** The grid says "No cards match", lists what's on ("On: ..."), and says where it's looking when that isn't
All cards. **Clear all** turns off the box, the chips, the four pickers, the More filters and More like this, and keeps
the scope and the sort.

### More filters

Click **More** (at the end of the pickers row) to open a bigger panel:

- **Archetype:** type two letters or more and pick from the list.
- **Limit:** Forbidden, Limited, Semi-Limited, Unlimited, On the list, or **Legal here**.
- **Look** (campaign): cards you own as a Foil, Slabbed, Gem Mint or Worn copy, or cards with an Alternate art.
- **What it does:** 30 chips in groups (Removal, Cards and resources, Summoning, Battle, Life Points, Other). Point at
  one to see what it means.
- **Match all / Match any:** cards must do all the things you picked, or any one of them.

**Clear these** turns off everything in the panel. Close it with **Close** or **Esc**.

**More like this:** in the card detail, click a card's "what it does" chip or archetype chip to search for it.

### Which cards to search

The scope button switches between:

| Scope | Shows |
|---|---|
| **All cards** | Every card |
| **Owned only** (campaign) | Cards you own |
| **Favorites** | Cards you've starred |
| **Seen in duels** | Cards your opponents played in your last 20 duels, newest first. Click the duel chip to open **CARDS SEEN IN A DUEL** and pick one duel, or all. |
| **Recently viewed** | The last 40 cards you looked at in the editor |

An empty **Favorites** says how to fill it: "Cards you mark ☆ Favorite show here."

"Seen in duels" answers the question "what was that card the boss just played?"

## Gus's Time Capsule

Gus's back room holds sealed boxes of old packs. You open a box at his table, build a deck from the cards its packs
gave you, and play five duels with that deck.

### Getting in

On the campaign screen, the **Back room** tab sits after the district tabs (Circuits, Library, Back Alley). It says
"(new)" until you open it once. It stays shut until the Library is open. The first time it opens, Gus's unlock scene plays.

### A capsule

1. **Pay the seat and the deposit.** The seat costs 700 DP on Tape 0, plus 200 DP for each tape up: 1,500 DP on
   Tape 4. Gus also holds a deposit beside the seat (see [The pay](#the-pay)). Both are taken when you open the
   capsule. The seat is kept. The deposit comes back when round 5 is done. If you have less than 1,450 DP, the Tape 0
   seat is free (see [The free seat](#the-free-seat)).
2. **Open the packs.** The box gives 12 packs, in a fixed order.
3. **Build the deck.** Use **Auto-build**, or build by hand. The deck needs 40 to 60 cards in the Main Deck, at most
   15 in the Extra Deck, and no Side Deck. Use only cards from the pile, at most three copies of one card. Auto-build
   is not offered on Tape 4.
4. **Play five rounds** against regulars from the table. Every round is played. On Tapes 3 and 4, Gus sits for round 5.
   On Tapes 0 and 1 the coin toss is random. On Tapes 2 to 4 the seat calls it.

### Your cards

Nothing from the pile is kept. The cards go back in the box when the capsule ends or you leave it. They never reach
your binder. A capsule pays DP, but no cards, no tokens and no EXP.

### The pay

Each round pays as it lands:

- A win pays the tape's win pay.
- A loss you play out pays a little.
- A loss you concede pays nothing. So does a duel you leave, or one still open when the game closes.
- A draw pays nothing and replays the same seat.

When round 5 is done, Gus pays the rest:

- **The finish bonus.** You get a fifth of it for each round you played out. A conceded round loses its fifth. Five
  rounds played out get the whole bonus.
- **The prize.** Four or more wins pay a prize. A 5-0 pays an extra prize on top. The prizes count only your wins, so
  a 4-1 with a conceded loss still gets the prize.
- **Your deposit back.**

All in DP. The finish bonus shown is the whole bonus, for all five rounds played out.

| Tape | Seat (kept) | Deposit (comes back) | Each win | Each loss played out | Finish bonus | 4+ wins prize | 5-0 extra |
|---|---|---|---|---|---|---|---|
| 0 | 700 | 750 | 600 | 50 | 400 | 900 | 2,000 |
| 1 | 900 | 1,250 | 650 | 50 | 550 | 1,700 | 3,000 |
| 2 | 1,100 | 2,250 | 700 | 75 | 650 | 3,000 | 4,500 |
| 3 | 1,300 | 3,000 | 750 | 75 | 800 | 4,500 | 6,000 |
| 4 | 1,500 | 3,500 | 800 | 100 | 900 | 6,500 | 6,700 |

For example, a 3-2 on Tape 0 with every round played out pays 3 × 600 + 2 × 50 + 400 = 2,300 DP, and the 750 DP
deposit comes back. Take away the 700 DP seat and you are 1,600 DP up. No sitting pays more than 18,100 DP, a 5-0 on
Tape 4.

The shelf shows the tape's table before you pay, under **WHAT TAPE n PAYS**. The confirm shows it again on one line.

### The free seat

If you have less than 1,450 DP (the Tape 0 seat plus its deposit), the Tape 0 seat is free. The label says "Free seat
tonight: no deposit". It is not offered while a duel's stakes are on the table in the alley. At 1,450 DP or more you
can pay for the Tape 0 seat, so there is always a capsule you can play.

- The free seat holds no deposit.
- Nothing pays as the rounds land.
- At the finish it pays the whole table less the 700 DP seat, never below 0.

With every round played out, that is:

| Record | 5-0 | 4-1 | 3-2 | 2-3 | 1-4 | 0-5 |
|---|---|---|---|---|---|---|
| Pays at the finish | 5,600 DP | 3,050 DP | 1,600 DP | 1,050 DP | 500 DP | 0 DP |

The shelf shows this under **THE FREE SEAT PAYS AT THE FINISH**.

### Tapes and wins

Each box has five tapes, Tape 0 to Tape 4 (the screen says "Tape n"). Four or more wins in the five rounds open the
next tape.

### Pins, frames and the cover

A 5-0 pins its deck list on Gus's wall. A new 5-0 on the same box and tape replaces the older pin, unless that pin is
framed. A **frame** costs 2,500 DP and hangs a box's best pin for good. Each box gets one frame. You can frame it
again only for a higher tape. The pinned cards show as plain cards, read only.

The album cover **Gus's Back Room** is a premium cover. It costs 5,000 DP and is sold once Tape 4 is open. The wall
says where to find it.

### Leaving or quitting

**Leave the capsule** asks twice: click it again to leave. It puts the capsule back on the shelf, as it was, and the
same capsule waits there next time.

- On a paid seat, you lose the seat and the deposit, and get no finish bonus or prize. The round pay you won is yours
  to keep.
- On the free seat, leaving pays nothing.

A duel still open when you leave, quit or the game closes counts as a loss you conceded, so it pays nothing. If it was
round 5, it finishes the capsule: Gus pays the finish bonus for the rounds you played out, any prize, and your
deposit back. On the free seat he pays the table less the seat.

### A table nobody can sit at

Once in a while an update or a mod leaves a box with no seat to fill. The round then says "Nobody can sit at this
table now: the box has no seat left." Leave the capsule. On a paid seat, your deposit comes back. The seat isn't
refunded, and the round pay you won is kept.

### Controller

On a pad, **A** presses the focused button, **B** steps back, and **Y** opens every pack on the pack replay. A round's
result waits for its **Continue**.

## Controls

### Mouse and keyboard

| Do this | How |
|---|---|
| Act with a card, pick a choice | Left-click |
| Second action (for example, add a card to the Side Deck) | Right-click |
| Move a card in the deck editor | Drag it |
| Battle Phase / Main Phase 2 / end your turn | **B** / **M** / **E** |
| Skip to my turn (on your opponent's turn) | **S** |
| Be asked "Chain?" at the next chance | Hold **Shift** |
| Look at the whole field | Hold **Space** |
| Close a window, go back | **Esc** (in the deck editor it closes one thing at a time, then goes Back) |
| Save, undo, redo, search in the deck editor | **Ctrl+S**, **Ctrl+Z**, **Ctrl+Y**, **Ctrl+F** or **/** (**Cmd** on a Mac) |
| Save as, rename, ban lists, find in packs, your copies in the deck editor | **Ctrl+Shift+S**, **F2**, **L**, **P**, **C** |
| Open the Album (campaign screen) | **B** (see [The Album](#the-album)) |
| Open the Card Trader (campaign screen) | **T**, or the **Trader** button |
| Finish a results count-up, a pack's tear or Reveal all | Any key or click |
| Reveal all (a pack opening) | **R** |
| Next unlock card / skip them all | **Enter** / **Esc** |
| Sell spares (Grading Desk Sell tab, Moth's van) | **S** |
| All copies / Spares only (Sell tab) | **F** |
| Move through menus and the shop | Arrow keys, then **Enter** (or **Space**) |
| Next line in a story scene | Click, **Space** or **Enter** |

### Controller

Xbox, PlayStation and Switch Pro controllers work. Plug one in and press a button or move the left stick: a line of
button hints appears along the bottom. Move the mouse and the controller's pointer or frame hides again.

**Two styles.** A controller can drive the game in one of two ways.

| Style | How it works |
|---|---|
| **Cursor** | The left stick moves a pointer and **A** clicks. The D-pad jumps the pointer to the nearest button or card in that direction. It works on every screen. If you chose it before, you keep it. |
| **Highlight** | A white double frame sits on one item at a time. The D-pad or the left stick moves it from item to item, and **A** chooses. There is no pointer. It covers every screen except two (see "Not with a pad alone" below). This is the style you have if you never chose one. |

**To choose a style:** open **Settings**, scroll to **CONTROLLER** and press **Controller style**. Each press switches
between Cursor and Highlight. The choice is saved.

**To switch at any time:** hold the left stick in (**L3**) for about half a second. It works on every screen, and the hint
line shows it ("hold L3 highlight style" or "hold L3 cursor style"). A click does nothing, so you cannot switch by accident. A
"Controller style: Cursor" or "Controller style: Highlight" message shows for 2 seconds. It shows when you change the style in
Settings too. **L3** is a button like any other, so you can move it to another button (see "To change a button" below).

A saved choice is never changed. If you chose Cursor, you stay on Cursor. If you never chose, you start on Highlight.

**White and gold.** In the Highlight style the white frame means "you are here". Gold means "you can act": a card you
can play, a zone that says "Place here". The frame stays white on every screen, so you can tell it from a gold cue. With
**Reduced motion** on, the frame's lines hold still instead of pulsing.

#### The Cursor style's buttons

| Button (Xbox names) | What it does |
|---|---|
| Left stick | Move the cursor (faster the further you push) |
| D-pad | Jump to the nearest button or card in that direction |
| **A** | Click. Hold **A** and move to drag a card. |
| **B** | Back: say no, cancel or close |
| **X** | Right-click. In the Album: Every copy, or wishlist in the detail panel. |
| **Y** | The screen's extra action. In a duel: the full card details for the card you are on (as **R3**). In the deck editor: favorite a card. In the Album: sort and filters. |
| **LB** / **RB** | Previous / next page. In the Album: turn the pages. |
| **LT** (hold) | Be asked "Chain?" at the next chance. In the Album: previous tab. |
| **RT** (hold) | Look at the whole field. In the Album: next tab. |
| **View** (the small button with two squares) | In a duel: explain the next blue term in the card text. In the deck editor: open **More** filters. In the Album: pages or grid. |
| **Start** | Pause a duel you're watching |

#### The Highlight style

| Button (Xbox names) | What it does |
|---|---|
| D-pad or left stick | Move the frame to the next item in that direction. Hold to repeat. |
| **A** (the bottom button) | Choose the framed item, as a click does |
| **B** | Back: say no, cancel or close one level. On the campaign screen it opens the menu. In a duel on your turn with nothing open, it opens the **Change phase** bar (see the board table below). Where a choice is needed (the coin toss, the first-duel offer, the results) it does nothing. |
| **X** | The item's second action, as a right click does |
| **LB** / **RB** | Previous / next page. On the campaign screen: the district tabs (Circuits, Library, Back Alley). On Kit's bus and the Weekend Cup: the tabs. On Replays: the pages. |
| Right stick | Scroll the list or text the frame is in |
| **Y** | On Free Duel and Tag Duel setup: Random opponent(s). On the board and in the deck editor: as in the Cursor style (on the board, the card details). |
| **Start**, **View** | What they do in the Cursor style, where the screen has them. In the Album, **Start** opens the Album menu. |
| **R3** (the right stick in) | In a duel: open the card reader for the card you are on. In the deck editor: open the reading view. Again closes it. |
| **L3** (hold) | Switch to the Cursor style. A click does nothing. |

- **Hold to repeat.** After a short pause the frame steps about 10 times a second. In a list of 40 items or more it steps
  about 20 times a second after the first second.
- **The stick.** Push it clearly along one axis. A push near a diagonal does nothing.
- **Edges.** A held direction stops at the edge of a group of items. Let go and press again to cross to the next group.
- **Settings.** Press **Left** or **Right** on a row to change its value. **A** steps it forward. A volume moves 5% a step.
- **Shop, Recipe Book and the other lists.** The list keeps its own highlight, the same white double frame drawn over the row
  or card, and the stick and a held D-pad step it.
  At the top or bottom of the list, the frame goes out to the buttons around it (Back, Buy, Build...). Move toward the
  list and the highlight goes back in.
- **The hints along the bottom** name the buttons for the screen you are on.

**Where Highlight is used.**

| Screen | How |
|---|---|
| Title, main menu, the menu over a duel (**B** goes back to the duel), Settings | The frame |
| Campaign map and its detail panels (circuits, Library, Champion's Ladder, Back Alley, Tag Cup partner's deck), versus page, results and unlock cards, Special Guests list, brackets | The frame |
| Shop, Recipe Book, Moth's van, Grading Desk, Card Trader, Scorebook, About, Import Cards | The list's highlight, then the frame on the buttons around it |
| Every Picker (the lists that open from a select box) | The Picker's own highlight. The stick steps it too. |
| Story scenes | **A** shows the next line and **B** skips |
| The duel board | The white frame, with a gold diamond at its lower right corner. See "The duel board in the Highlight style" below. |
| The deck editor | The white frame, with a gold diamond on the focused card. See "The deck editor in the Highlight style" below. |
| The coin toss, Free Duel and Tag Duel setup, the lessons list, the first-duel offer, a lesson's result, the scout report, Replays, "Preparing the lesson" | The frame. See "The other screens in the Highlight style" below. |
| New game, the Locker, Gus's bounty board, a bond trade, Kit's bus (the Road page), the Weekend Cup | The frame. See "The other screens in the Highlight style" below. |
| The Album (also when you open it from the deck editor) | The Album's own highlight, plus the Album menu on **Start**. See "The Album in the Highlight style" below. |
| Find in packs in the deck editor, the shop's buy question and pack opening over it | The frame (or the list's highlight, for the shop). |
| The Grading Desk's and Moth's van's own panels (Sell spares, the special order, the slab reveal) | The frame, over the list's screen. |

**Not with a pad alone.** Two things still need a mouse or a keyboard: the system's open-file dialog (importing a file) and
the developer panel (**F12**). Every other screen works in the Highlight style. If a screen ever shows "Pointer used here" in
the hint line, the stick moves a pointer and **A** clicks, as in the Cursor style, and holding **L3** still switches style.

#### The other screens in the Highlight style

On these screens the frame starts on the screen's main item: the red button, the newest replay's **Watch**, or on the Locker the poster, mat or title you have on. The hint line along the bottom names the buttons.

| Screen | What the buttons do |
|---|---|
| The coin toss | **A** chooses. **B** does nothing, because you need to choose. When you lost the toss, **A** continues. |
| Free Duel and Tag Duel setup | **A** opens a select box's list or presses a button. **B** goes back. **Y** picks Random opponent (Random opponents on Tag setup). |
| The lessons list | **B** goes back to the campaign page. |
| The first-duel offer | **A** chooses. **B** does nothing. |
| A lesson's result | **B** goes to the lessons list. |
| The scout report | **B** closes it. |
| Replays | **LB** / **RB** page the list. **B** closes it. **A** on the code field opens the on-screen keyboard. |
| "Preparing the lesson" | **B** cancels. Nothing else on the screen works. |
| The campaign screen | **B** opens the menu. **LB** / **RB** switch the district tabs, as before. The top row of buttons is a group of its own: **Left** and **Right** walk it. **Down** from it goes to the next-up Duel in the duelist panel. Further **Down** presses walk that panel to YOUR DECK, then on to the day strip at the bottom (Overtime, Close up...). **Up** walks back the same way to the top row. |
| New game, the Locker, Gus's bounty board, a bond trade | The frame stays inside the panel. **B** closes it, and the frame goes back to the button that opened it. |
| Kit's bus (the Road page) | **LB** / **RB** switch its tabs. **B** goes back one step. **A** on the route code box opens the on-screen keyboard. A road result waits for its **Continue**: **B** does nothing there. |
| The Weekend Cup | **LB** / **RB** switch its tabs. **B** goes back. |
| Find in packs in the deck editor | **A** selects a row or presses **Buy**. **B** closes it. The Card Trader's question and the shop's buy question over it take the frame, and **B** cancels them. |
| The Grading Desk's Sell spares and special order, Moth's van's Sell spares | The frame stays in the panel. **B** closes it. **A** on the special order's search box opens the on-screen keyboard. |
| The slab reveal at the Grading Desk | **B** leaves it up. **A** finishes it. |
| The results | **B** does nothing. **A** finishes the count-up, then presses the main button. |

Buttons a screen does not use do nothing. For example **LB**, **RB**, **Y** and **View** on the coin toss never reach a duel
that may be waiting behind it.

**Things you can only read.** Some small things have a tooltip but nothing to click: the calendar chip, a few lines on the
campaign screen (the day's wait line, the Back Alley's late gate), the Weekend Cup's "new face" and **OPP. WINS**, a cut-off
line, and the badges on the results. Move the frame onto one and its tip shows. **A** does nothing there.

**The on-screen keyboard** opens when you press **A** on these fields: the Album's search, shelf search, theme and set
fields, the Replays code field, the Road's route code box and the Grading Desk's special-order search (it already opened on
the deck editor's fields, a Picker's search and the Card Trader's search). The keys are the ones in "The deck editor in the
Highlight style".

#### The Album in the Highlight style

The Album keeps its own highlight, a double frame on the pocket you are on. Holding **L3** still switches style. In the Highlight
style:

- **The D-pad or the left stick** moves the cursor. A held stick repeats.
- **Start** opens the **ALBUM MENU**. It lists everything that has a letter key on a keyboard, for where the cursor is:
  Search, Theme, Set, Sort, Reverse order, Filters, Every copy, Pages or grid, First page, Last page, and for the card under
  the cursor Put on front page, Put on a stand, Make hero, Move, Take off, Choose plate, Find in packs, Related cards and
  Wishlist. On a shelf it has Incomplete only and Started only. A row that cannot act now is greyed, with the reason (for
  example "Pick a stand."). **A** runs a row, **B** closes the menu.
- **B** goes back one level (to the deck editor, if you came from it).
- **Search, Theme and Set** open the on-screen keyboard. In the filters panel, **A** on the theme or set box opens it too.
  When you finish with **Start**, one match is picked at once. With several, the cursor goes to the first match and **A** picks it.
- The Album's hint line names "Start menu" (it drops entries from the right when it is long).

The Album over the deck editor works the same. **B** closes it and the frame comes back to the editor.

#### The duel board in the Highlight style

In the Highlight style you play a duel without the pointer. A white double frame, with a gold diamond at its lower right
corner, sits on one card, zone, pile or button. The card you frame fills the detail panel on the right, as if you had pointed at it.
Empty zones are outlined in grey on every mat, and the Extra Monster Zones in violet. Only a zone that says "Place here"
turns gold.

**Where the frame goes.** The D-pad or the left stick moves it between your hand, your two rows of the field, the
opponent's two rows, the piles (Deck, Extra Deck, Graveyard and banished cards, yours and theirs) and the decision list with
the turn controls. **Up** and **Down** change rows, **Left** and **Right** walk along a row and on to the piles at its ends.
A held direction stops where your hand meets your field and where your field meets the opponent's. Press again to cross.

| Button (Xbox names) | What it does on the board |
|---|---|
| **A** | The same as a left click on the framed item: play the card, open its actions, pick it as a target, press the button |
| **X** | The card's right-click menu (it pins the card's actions) |
| **B** | Back: close the menu, the phase picker or a pile you opened, cancel or finish a selection, as in the Cursor style. On your turn with nothing open, it opens the **Change phase** bar with the focus on the current phase (**A** there does nothing). **B** again closes it. On your opponent's turn, hold it for 1.5 seconds to skip to your turn (see below). |
| **Y** | Open the full card details for the card you are on, anywhere: hand, field, the Graveyard and other pile viewers, pickers. **Y** or **B** closes it. |
| **LB** / **RB** | Jump between your hand, your field, the opponent's field, the piles and the decision list. In a decision list of several pages, they turn the page while the frame is in the list. In the "Use which effect?" window, they change tab. |
| **LT** (hold) | Be asked "Chain?" at the next chance |
| **RT** (hold) | Look at the whole field |
| **R3** | The same as **Y**: open the card reader for the framed card (for a pile, its top card). Again closes it. A card you may not read does nothing. |
| **Start** | Pause a duel you are watching |

**What the frame can reach.**

- **Your turn.** The frame starts on the first card in your hand you can play. With none, it starts on the turn disc.
- **A selection** (cards to pick, targets, tributes, a zone). The frame reaches only the legal cards or zones, plus the
  decision's **Finish** and **Cancel**. **A** picks or drops a card. A card you cannot pick is skipped. On the field, each
  card you can pick wears a "Pick" tag, and a picked one reads "✓ Picked". In a decision list a picked row starts with
  "✓ ". The tags show in mouse and keyboard play too.
- **A question that needs your answer** (Yes or No, Chain, position, "Use which effect?", a card list) takes the frame. When you
  have answered, the frame goes back to the card it was on. The frame is trapped in the window until you answer. The "Use which effect?" window starts on **OK**, and **LB** / **RB** change its tab.
  Concede starts on **Keep playing**.
- **Menus over the board** (a card's actions, a pile's list, the phase picker). The frame stays inside, and **B** puts it
  back on the card or button that opened it.
- **Their turn, a replay, a CPU duel.** The frame roams over every card and pile, so you can read them. If something
  needs your answer meanwhile (a chain prompt), it takes the frame. Anything else leaves the frame where it is.

**Skipping the opponent's turn.** On your opponent's turn, hold **B** for 1.5 seconds. A "Hold B to skip turn" panel with a
filling bar shows, and the turn is skipped when the bar is full. Let go early and nothing happens. A tap does nothing. The
**Skip to my turn** button on the board and the **S** key work as before.

**Checking the field.** While you hold **RT**, or after you press **▼ Check Field** in a window, the windows hide and the frame
roams the whole board to read. **A** and **X** click nothing then, except **▲ Back**. **B** ends a check you opened with
**▼ Check Field**. Let go of **RT** to end that check.

**Good to know.**

- **A or X held.** While you hold **A** or **X**, the D-pad does not move the frame. The controller never drags a card.
- **Big hands.** The framed hand card lifts above its neighbours, so you can see it and **A** reaches it.
- **Still needs the pointer.** The History strip's hover tiles. The detail panel's **Pin** and **Details** buttons and its
  recent-actions strip: press **X** to pin and **R3** to read instead. The opponent's hidden hand, in your own duels.
- **The hint line** along the bottom sits beside your hand on the board. It drops its last entries when it does not fit.
- **Cursor style.** The duel board's buttons are as in the Highlight style, with one difference: the pointer, not a frame,
  shows where you are. **Y** and **R3** open the details of the card the detail panel shows. When **A** opens a card's or pile's
  options, the pointer jumps onto the first option, and **B** closes them and puts the pointer back on the card. (The
  Highlight style's frame does the same.) **B** with nothing open, and holding **B** on your opponent's turn, work as above.

#### The deck editor in the Highlight style

In the Highlight style you build a deck without the pointer. A white double frame sits on one item at a time. On a card it has a
gold diamond at its lower right corner, and the white ring the mouse and keys show is hidden while the frame is up. The
card you frame fills the card panel on the left, as if you had pointed at it.

**Where the frame goes.** The D-pad or the left stick moves it between these parts of the screen:

- the top bar (the deck's name, Save, Decks…, Recipe, the ban list box and the rest);
- the search box and the filters on the right (the search box, the chips, **More**, the active filters, the pager);
- **Results**, the grid of cards that match;
- your **Deck**: Main, Extra and Side;
- the buttons of the card panel on the left.

Inside Results and the Deck the frame steps from card to card. At the edge of a grid, press again to cross to the nearest
thing in that direction. A held direction stops at the edge. Let go and press again to cross.

| Button (Xbox names) | In Results | In the Deck |
|---|---|---|
| **A** | Add the card (to Main or Extra, as it belongs) | Take that copy out |
| **X** | Add the card to the Side Deck | Move that copy between Main and Side |
| **Y** | Mark or unmark as a favorite | Mark or unmark as a favorite |
| **LT** | Jump to Results | Jump to Results |
| **RT** | Jump to the Deck | Jump to the Deck |
| **LB** / **RB** | Previous / next page of results | Previous / next page of results |

- **The same rules as the mouse and keys.** The copy limit, the ban list, the cards you own and the full sections work as
  they always do, and you see the same messages. The change messages offer Undo. There is no drag.
- **LT and RT** put the frame on the card you were last on in that grid, or on its first card. If the grid is empty, the
  status line says so.
- **After a copy comes out,** the frame goes to the next copy of that card, else to the card now in its place, else to a
  neighbour. It is never left nowhere.
- **Anywhere else** (the top bar, the chips, the card panel's buttons), **A** presses the framed button and **X** is its
  right click.
- **Start** opens the **Deck menu**: Undo, Redo, Sort, Clear deck, Test hand, Save and Save as. A row that cannot act now is
  greyed with its reason (for example "Nothing to undo."). The cursor starts on the first row that can act. **B** closes
  the menu, and the frame goes back to where it was.
- **The card panel** follows the frame. The right stick scrolls the card's text. **R3** opens the reading view for the
  framed card, and **R3** or **B** closes it.
- **A text field** (search, the deck's name, label, Archetype) opens the on-screen keyboard when you press **A** on it:
  the D-pad moves between keys, **A** types, **X** deletes, **Y** is a space, **LB** and **RB** move the caret, **Start**
  keeps the text and **B** puts back what the field had. A physical keyboard still types. In a list with a search
  (a Picker) press **X** for the same keyboard.
- **B** always goes back: it closes the top panel, then leaves the editor. While you type in a field, the first **B** only
  lets go of the field.
- **Leaving with unsaved changes** asks "Save changes to <deck>?" and the frame starts on **Cancel**, so a stray **A**
  keeps you in the editor. The Delete deck and Clear deck questions start on **Cancel** too.
- **On the top bar**, **Left** and **Right** walk the row the frame is on. The bar has three rows: the name field to
  **Back**, **Undo** to **Clear deck**, and the ban list box. The greyed-out buttons of free play are skipped, so
  **Test hand**'s **Right** is **Clear deck**. A held direction stops at the end of the row. Let go and press again to
  leave the bar that way: to the search column on the right, or to the deck or the card panel on the left. It never
  jumps to another bar row.
- **The other new places.** **Down** from a Main tile lands on the nearest tile in Extra (the rows differ in width).
  After you pick a list from the Main header's "No ban list ▼" label, the frame goes to the ban list box. While the bot
  test runs, **Cancel** can be framed; when it hides, the frame moves to **Play 100 games**. The right stick scrolls
  the block under the charts while the frame is on a problem or on the Main header's label, and the card's text
  otherwise.

**Panels over the editor.** A panel takes the frame and holds it: the D-pad cannot leave it. **Y**, **LB**, **RB** and
**View** do nothing to the editor underneath. **B** closes the panel, and the frame goes back to the button or card that
opened it. A panel opened from another panel returns to that one first.

| Panel | How the pad uses it |
|---|---|
| The unsaved-changes question, the Delete deck and Clear deck questions, Save's bar, Save as (the name dialog), the label dialog, the name menu, the Import / Export menu, the ban list menu, the reading view, the Decks list, Test hand, the **More** filters panel | The frame is held inside the panel. **B** closes it. |
| Recipe, the bot test's duelist and deck, Seen in duels, the Deck menu | A list that opens from the editor. It has its own highlight, as every Picker does. **B** closes it. |
| Find in packs, the Card Trader's question, the shop's buy question over Find in packs | The frame (the shop's question has its own highlight). **B** closes Find in packs, or cancels the question. |
| The Album | Its own highlight and the Album menu on **Start**. **B** closes it. See "The Album in the Highlight style". |

**What does not change.** The Cursor style, the mouse and the keyboard work in the editor exactly as before. Move the
mouse or press a key and the frame hides and the ring shows (not while you type in a field). Press the D-pad and the frame
comes back on the card it was on. If the mouse opened a panel and then you pick up the pad, the frame starts at the panel's
first button, not under the mouse.

#### Mouse, keyboard and button names

**Mouse and keyboard.** They always work. Move the mouse a few pixels, or press a key, and the frame hides and the
pointer shows. Unplug the controller and the same happens. Press the D-pad, move the stick or press **A**, and the frame comes
back on the item it was on. That press only brings the frame back: it does not move or choose. Any other button (**B**,
**Y**, **LB**, **RB**, **Start**, **View**) brings the frame back and does its job at once.

**Button names.** In **Settings**, **CONTROLLER**, **Button names** takes Auto, Xbox, PlayStation or Nintendo. It changes
the names the hints use. It never changes what a button does: the bottom button always chooses, whatever it is called.
Auto uses the controller's own names, and Xbox names when it can't tell. If the game picks the wrong ones for your
controller, choose them yourself.

| Place on the pad | Xbox | PlayStation | Nintendo |
|---|---|---|---|
| Bottom / right / left / top | A / B / X / Y | Cross / Circle / Square / Triangle | B / A / Y / X |
| Shoulders | LB / RB | L1 / R1 | L / R |
| Triggers | LT / RT | L2 / R2 | ZL / ZR |
| Small buttons | View / Start | Create / Options | Minus / Plus |
| Stick presses | L3 / R3 | L3 / R3 | L3 / R3 |

**To change a button:** open **Settings**, scroll to **CONTROLLER**, click an action (or choose it with **A**), then press
the button you want within 8 seconds. The actions are Select / choose, Right-click / second action, Back / cancel, Extra
action, Previous page, Next page, Pause, Ask to chain, Check field, Card terms, **Switch style** and **Read card**. A button another action
has swaps with this one, so every action keeps a button. **Reset buttons** puts them all back.

### Results, unlock cards and packs

These screens never make you wait. Every button works from the first frame.

| Screen | Input | What it does |
|---|---|---|
| Results | Any key, click or pad button | Finishes the whole count-up at once. No button is highlighted until it ends, so **Enter** or **A** does nothing else. |
| Results | **Enter**, **Space**, **A** | After the count-up: the main button. It is **Continue** for a win, **Rematch** for a loss. |
| Unlock card | **Enter**, **Space**, **A** | **Next** (**Continue** on the last card) |
| Unlock card | **Left**, **Right**, D-pad | Moves between the card's buttons. **Down** reaches **Skip all**. |
| Unlock card | **Y** on a pad | The card's own button (Spend token, Open Recipe Book...) |
| Unlock card | **Esc**, **B** | Skip all |
| Pack opening | Any key, click or pad button | Tears the wrapper now, or finishes Reveal all |
| Pack opening | **Enter**, a click | Turns a card |
| Pack opening | **R**, **Y** on a pad | Reveal all |
| Campaign screen | **T** | The Card Trader |

There is no speed setting. See [The results screen](CAMPAIGN.md#the-results-screen),
[Unlock cards](CAMPAIGN.md#unlock-cards) and [Opening a pack](CAMPAIGN.md#opening-a-pack).

**The day chip.** The bottom bar of the campaign screen shows the day of the week and its time as four pips, with a
**Close up** button beside it. A duel that ends by itself takes time; conceding or leaving takes none. In the shop, the top
shows Gus's Pick of the day. Point at the chip to see today's challenge. A challenge pays from your 2nd counted duel that day, and Close up warns you when it would lose one. See [The week at Gus's](CAMPAIGN.md#the-week-at-guss) and [Daily and weekly challenges](CAMPAIGN.md#daily-and-weekly-challenges).

**The parts of the day.** Under the day's name the chip shows the part of the day: **Morning**, **Afternoon**,
**Evening** or **Late**. The part follows your time. Morning is a full day, Afternoon is after 1 time spent, Evening
after 2, Late after 3. It moves only when a duel that counts spends time, never while you browse, build or shop, and
never in the middle of a duel. Your first day, before the Beginner Circuit is cleared, has no parts: the chip shows no
part and nothing below happens. Point at the chip to see the four parts and who is in now. See
[The parts of the day](CAMPAIGN.md#the-parts-of-the-day).

- **The light changes.** The map is pale in the Morning, plain in the Afternoon, warm in the Evening and deep blue Late.
  The map fades to the new light when you come back to it. Gus says a line when the screen first shows a new part, and
  the shop's header names it: `GUS'S CARDS · FRIDAY · LATE`.
- **Regulars keep hours.** Hollis and Inka come in the Morning, Shepherd Wren and Ines in the Afternoon, Kit and Mika in
  the Evening, Rue Late, and Moth on Friday Evening and Late. Gus is there all day. Hours decide who is around and what
  they say, never what you can do: you can duel, take a partner or use a counter at any hour.
- **First Light.** Your first single duel of the day, started in the Morning, skips the coin. The toss screen says
  `FIRST LIGHT` and you pick who goes first. It counts for circuit matches (the Champion's Circuit too), guest
  duels (one on one and tag), Champion's Ladder seats, and a rematch of a Tag Cup, Library cup or Every Era match you
  already won. It does not count for the Back Alley tables, brackets (Locals, the Alley Brawl, the Midnight Open, the
  No Limits Invitational), event duels, the Road or free play. You get it once a day. It is taken when the toss screen
  opens, so conceding or quitting does not give it back. A later game of a best of three keeps its own rule: the last
  game's loser chooses. First Light pays no DP and changes nothing else about the duel. If you play your first duel after
  the Morning, the toss screen tells you once that First Light is a morning thing.
- **The Midnight Open is a Late event.** Baz takes new entries only Late, and it takes **1 time** (not 3). Before then
  his chalkboard says how long you wait: "Late only · in 2 time", or "Late only · after this duel". Once you have
  entered, you finish the Open at any hour, on any day, at 1 time a day. Closing up, a new day or a reload changes nothing.
- **The Midnight Open pays for a night played out.** The entry is 2,500 DP. Your place pays: 3,050 DP for the title,
  1,350 for the final, 700 for the semi-finals, 300 for the quarter-finals and 0 for the round of 16. Play every game
  out and you also get a **2,400 DP finish bonus** when you are knocked out or crowned. Conceding or leaving any game
  loses the bonus. A conceded or left loss earns no EXP either. Once you have given up a game, it stays given up: it
  survives saving and reloading, and the Open shows "Finish bonus lost". Played out, the night nets +2,950 for the
  title, +1,250 for the final, +600 for the semi-finals, +200 for the quarter-finals and -100 for the round of 16. The
  packs and the first-title Card Token are unchanged.

**Last call and Overtime.** In the Late part Gus sells two things for DP. Neither is on your first day, and both need
the parts of the day to be on. See [Last call](CAMPAIGN.md#last-call) and [Overtime](CAMPAIGN.md#overtime).

- **Last call.** Once a day Gus offers one deal in the shop's `TODAY AT GUS'S` section. He picks it when the day starts
  and it is saved, so reloading never changes it. It goes when the day turns. It shows only once you are Late. Before
  that the section ends with "Gus does a last call before closing." The row has a `LAST CALL` tag, the deal, Gus's
  price with the shop's own price struck through beside it, a line from Gus and a **Buy** button that shows the price.
  The button asks once ("Buy Gus's last call, ..., for 640 DP?"). You can buy it once. It never stacks with Gus's Pick:
  the Pick keeps its own row beneath. Nothing is unique: every kind comes back on other days, never the same kind two
  days running.

  | Deal | What you get |
  |---|---|
  | **One short** | One Raw Near Mint copy of a card one of your saved decks plays more copies of than you own |
  | **Box end** | The last 3 packs of one set, opened when you buy them |
  | **Unmarked bag** | 3 old packs, sealed: the row names no set, and you see each set as you open it |
  | **Binder page** | 3 to 9 Raw Near Mint cards from one year, straight into your collection |
  | **Last Tournament Pack** | Saturdays only: one more Tournament Pack past the counter's 5 |

  Gus's price is the shop's own price for the same thing, with a part taken off: 25% for One short, 20% for Box end,
  15% for the bag and 10% for a Binder page. A Last Tournament Pack costs what the counter charges. You can't flip a
  deal for profit: whatever you sell back from it returns less than you paid. If a copy you get is a 4th identical
  one, it sells on arrival and the opening screen says so.
- **Overtime.** Once a day, in the Late part and only while no event holds the day, a button appears on the campaign
  screen's day strip, between the chip and **Close up**. It reads **Overtime · 1,500 DP**, with the price for your
  highest band (250 DP at the Beginner band up to 1,500 DP at the Gauntlet). Click it and the note asks "One more time
  today for 1,500 DP? It buys time, not prizes." Click **Sure?** to buy. The chip then shows 5 pips and `Late ·
  overtime`. It adds one unit of time, not one duel, and it pays no DP and no prizes. It is on sale once a day. With
  too little DP the button is hidden and the day chip's tooltip says "Overtime is 1,500 DP". While an event holds the day the tooltip
  says "Overtime waits until Locals lets go" (or whichever event it is). If a knock-out in the Midnight Open would end your day, Overtime is the
  time that lets you enter again the same day.
- **Close up.** Closing up in the Late part before you buy Last call loses it, and the prompt says "Gus's last call goes with it." Closing
  up after you buy Overtime with time left refunds nothing, and the prompt says "Your overtime goes with it." Conceding,
  quitting or reloading refunds nothing either.

**The Weekend Cup.** Every week Gus runs a cup of eight on Saturday and Sunday. It opens when you clear the Rookie Cup,
and it needs the calendar to be on. Never on your first day. See [The Weekend Cup](CAMPAIGN.md#the-weekend-cup).

- **Where.** On Saturdays and Sundays a **Weekend Cup** button sits on the campaign screen's day strip, left of the day
  chip. It opens a screen with three tabs: **Enter**, **Rounds** and **Board**. The first Saturday the cup is open, Gus
  tells you about it once. On a Friday the chip's tooltip says "Tomorrow: the Weekend Cup at Gus's."
- **Pick a room and a deck.** You can enter any room you have cleared, in any lap: the Beginner room once the cup is
  open, then one more for each band you clear, and the Library room once the Library is open. The other seven seats are
  decks you have already beaten there. A deck you have not beaten yet sits in only when
  there are too few beaten ones, and the seat says `new face`. The Enter tab shows the same seven you will meet. The
  deck is one of your own saved decks, legal under that room's rules. No loaners and no rentals.
- **Saturday: three rounds.** Each round pairs you with a player on your record, and nobody meets the same player twice.
  Every round is one duel. A draw is played again. Win 2 of 3 and you are in Sunday's top four.
- **Sunday: the top four.** Semi-finals are one duel, then a final of the best of three. Lose the semi-final and you
  finish 3rd-4th. Lose the final and you finish 2nd.
- **What it costs and pays.** The entry fee is not refunded, and every place alone pays less DP than the fee. The prize
  is **Tournament Packs** of the room's year. You win DP as you go: when round 3 is decided you are paid for your place
  at that moment, and Sunday adds the difference. Play all three Saturday rounds out and you also get the **finish
  bonus** (below).

  | Room | Entry | 1st | 2nd | 3rd-4th | 5th-7th | 8th | Packs for 1st, 2nd, 3rd-4th, 5th-7th, 8th |
  |---|---|---|---|---|---|---|---|
  | Beginner | 300 | 250 | 200 | 100 | 50 | 0 | 4, 3, 2, 1, 1 |
  | Novice | 450 | 400 | 300 | 200 | 50 | 0 | 4, 3, 2, 1, 1 |
  | Intermediate | 600 | 540 | 400 | 250 | 100 | 0 | 4, 3, 2, 1, 1 |
  | Advanced | 1,000 | 900 | 650 | 400 | 150 | 0 | 4, 3, 2, 1, 1 |
  | Expert | 1,500 | 1,350 | 1,000 | 600 | 200 | 0 | 4, 3, 2, 1, 1 |
  | Master | 2,500 | 2,250 | 1,600 | 1,000 | 400 | 0 | 4, 3, 2, 1, 1 |
  | Gauntlet | 3,000 | 2,700 | 1,950 | 1,200 | 450 | 0 | 4, 3, 2, 1, 1 |
  | Library | 1,000 | 900 | 650 | 400 | 150 | 0 | 4, 3, 2, 1, 1 |

  **The finish bonus.** Play all three Saturday rounds out and, when round 3 is decided, you get the entry back less
  50 DP, plus an amount for each Saturday win. The amount for each win depends on the room. The Enter tab shows the
  lowest and the highest bonus.

  | Room | 0 wins | 1 win | 2 wins | 3 wins | For each win |
  |---|---|---|---|---|---|
  | Beginner | 250 | 1,150 | 2,050 | 2,950 | 900 |
  | Novice | 400 | 1,250 | 2,100 | 2,950 | 850 |
  | Intermediate | 550 | 1,350 | 2,150 | 2,950 | 800 |
  | Advanced | 950 | 1,650 | 2,350 | 3,050 | 700 |
  | Expert | 1,450 | 2,050 | 2,650 | 3,250 | 600 |
  | Master | 2,450 | 3,050 | 3,650 | 4,250 | 600 |
  | Gauntlet | 2,950 | 3,450 | 3,950 | 4,450 | 500 |
  | Library | 950 | 1,900 | 2,850 | 3,800 | 950 |

  One unplayed or conceded round loses the whole bonus. That also goes for a duel you quit in the middle and a round
  lost to Close up. The bonus is paid once, and Sunday's pay does not change it. A weekend played out earns about
  1,350 to 1,410 DP net in the Beginner to Expert rooms and about 1,725 to 1,745 DP in the Master, Gauntlet and Library
  rooms, for a player who wins half their duels.

  Win all three Saturday rounds and you get **1 more pack**. Finish 5th to 8th and you get your pack only if you played
  all three rounds. Your first title in each room pays **1 Card Token**. The Enter tab shows the room's table before
  you pay.
- **The packs wait at the counter.** Prize packs are not opened for you. Press **Collect** on the cup's screen, any day,
  and they open one after another. Prize cards sell for nothing: they are for your binder and your decks.
- **Time.** Saturday's rounds take **3** time and Sunday's top four takes **2**. They take it once, at your first duel
  of that day. The rounds hold Saturday from the moment you enter: other duels can't turn the day, and Overtime is not
  on sale until the rounds are played.
- **Your duels.** A cup duel pays no DP of its own and no repeat pay. It still earns EXP, and a level-up pays Card
  Tokens. It is a counted duel for the day and the week. On a Saturday a win in the cup meets the Weekend Table
  challenge, and a title counts for Big Week.
- **If you leave early.** Close up on Saturday with rounds unplayed asks first ("Your unplayed rounds count as
  losses."), and each unplayed round is a loss. Conceding a duel, or quitting in the middle of one, is a loss that
  does not count as played, so it gives no Saturday pack and loses the finish bonus. You keep what you have won, and nothing here pays more than
  playing would. Skip Sunday and you keep 3rd-4th, as if you had lost the semi-final. A final you leave unfinished
  keeps 2nd.
- **Your deck is locked** from entry until you are out. You can't save over it, delete it or rename it in the deck
  editor. Save as new keeps your changes in a copy.
- **One entry a week.** The Board tab (`GUS'S BOARD · YOUR LAST 12 WEEKS`) lists the weeks you entered, newest first,
  with your place and who won. Weeks you skipped are not on it.
- **If the cup is off.** If `campaign/weekend.txt` is missing or has a problem, only the cup is off. See
  [MODDING.md](MODDING.md#the-weekend-cup-data).

### The Album

Open it from the campaign screen (see [The Album](CAMPAIGN.md#the-album)). Letter keys work while no text box has the
keyboard. A turn with **Q** / **E** plays a paper sound: three variants, quieter while you hold the key, a little lower
going back. When you arrive at a spread, a light band sweeps over its Rare and rarer cards (not while you hold a turn key,
in grid mode, with foils off or with reduced motion). The Album keeps your sort, order, pages or grid, Every copy and the Sets shelf for next time.
On the Front tab, **Q** / **E** turn the spreads, the arrows move between slots and stands, and **Enter**
opens the panel. Placing is free. Press **C** for your covers. Hover the spine to see how many stamps you have. See [Stamps](CAMPAIGN.md#stamps) and [Covers](CAMPAIGN.md#covers).

**Themed spreads** are on the Sets tab: press **T** until the Spreads shelf shows (Sets, Themes, Spreads; **Shift+T** goes back; on a controller **X** goes the same way). On that shelf the arrows move between spines and **Enter** opens one. In a spread the arrows move between pockets, **Enter** opens a filled pocket's panel, **X** filters Missing / Owned / All, **G** switches to the grid and **Esc** returns to the shelf. Nothing in a spread is placed by hand. See [Spreads](CAMPAIGN.md#spreads).

| Key | What it does |
|---|---|
| Arrows | Move between pockets. At a page's edge they move to the other page, then the next spread. |
| **Q** / **E**, **Page Up** / **Page Down** | Turn the pages |
| **Home** / **End** | First / last pocket |
| **Enter** | Look closer: move into the detail panel. In the panel, press the focused button. In the cover drawer: wear the cover, or open the Buy confirm for a premium one. |
| **Tab** / **Shift+Tab** | Next / previous tab (Front, Cards, Sets, Appraisal) |
| **/** or **Ctrl+F** (**Cmd+F** on a Mac) | Search (Cards). Words that start with `#` are tags: see below |
| **S** / **Shift+S** | Next / previous sort (Cards) |
| **R** | Reverse the sort order (Cards) |
| **F** | Filters (Cards) |
| **T** / **Shift+T** | Theme: the archetype filter (Cards). On the Sets tab, the next / previous shelf: Sets, Themes, Spreads. In the filters it jumps to the Archetype box. |
| **C** | Every copy on or off (Cards). On Front: open the cover drawer. In the drawer: close it. |
| **G** | Pages or grid |
| **X** | Missing / owned / all in an open set's or spread's checklist |
| **W** | Add or remove the selected card on your wishlist |
| **P** | Find in packs for the selected card. Inside the panel, **T** trades Card Tokens for the card (the Card Trader row, as in the deck editor) |
| **L** | Related cards for the selected card |
| **A** | Put the selected copy on your front page: pick a pocket, press Enter (Cards, Front, the panel) |
| **D** | Put the selected slab on a stand: pick a stand, press Enter. A Raw card is refused. |
| **H** | Make the selected front-page copy your hero (Front tab) |
| **M** | Move the selected front-page or stand copy (Front tab). Drop it on a full spot to swap. |
| **N** | Choose a plate for the selected stand's copy (Front tab). Up/Down, Enter, Esc. |
| **Delete** / **Backspace** | Take the selected copy off its slot or stand (Front tab). Odile's picks can't be taken off. |
| **Esc** | Close the top thing, one at a time: the cover Buy confirm, the cover drawer, a placement, the plate menu, Find in packs, a menu, the filters, a text box, the Related view, the panel, an open set, then the Album. If you came from the deck editor, the last **Esc** goes back to it |

**Search tags.** In the Cards tab's search box, a word that starts with `#` is a tag. A
chip appears for each tag as you type, and **×** takes it out. The list:

- Copy: `#slab` `#raw` `#gem` `#mint` `#foil` `#spare` `#picked` `#desk` `#original` `#new` `#gift` `#front`
- Wishlist: `#wish`
- Rarity: any word in a rarity's name, like `#common` `#ultra` `#secret` `#ghost` `#gold`
- Card type: `#monster` `#spell` `#trap` `#normal` `#effect` `#ritual` `#fusion` `#synchro` `#xyz` `#link` `#pendulum`
- Set: `#missing MRD`, then **Enter**, opens that set's checklist on Missing only (no chip)

Tags narrow the search, except that two rarity tags (or two card-type tags) mean either. A `-` in front means not:
`-#new`. A "Reading:" line, after "Showing n of m", shows how it was read. An unknown tag gets "No tag #x: did you mean #y?". A `#`
and a digit ("Luster Dragon #2") and a word ending in `-` ("-Assault-") are names, not tags. See
[Search tags](CAMPAIGN.md#search-tags) for every rule.

On a controller:

| Button | What it does |
|---|---|
| D-pad | Move between pockets |
| **A** | Look closer, or press the focused button |
| **B** | Back, as **Esc** (to the deck editor, if you came from it) |
| **LB** / **RB** | Turn the pages (on the Sets shelf, the shelf's pages; on Front, the spreads) |
| **LT** / **RT** | Previous / next tab (Front, Cards, Sets, Appraisal) |
| **X** | Every copy (Cards), wishlist (detail panel), missing / owned (open set or spread), sets, themes or spreads (shelf), the cover drawer (Front pages; in the drawer, close it) |
| **Y** | The View panel: sort and filters together |
| **View** | Pages or grid (not on Front) |

In the Highlight style, **Start** opens the Album menu, and the left stick moves the cursor too (see "The Album in the Highlight style" under [Controller](#controller)).

On the Front tab the pad's buttons have no letter-key twins (the Album menu has them), except **X** on the pages, which opens the cover drawer. Press **A** on a slot to open its panel, then use the panel's buttons:
Put on front page, Put on a stand, Make hero, Move, Take off, Choose plate. **Y** and **View** do nothing there. In a
placement or the plate menu, the D-pad picks, **A** confirms and **B** cancels.
In the cover drawer, the D-pad moves between covers, **A** wears one (or opens a premium cover's Buy confirm) and **B** closes it.
In the Buy confirm, left and right choose, **A** presses and **B** is Not now.

## Settings

Open **Settings** from the main menu, or from the gear icon in a duel. Click a setting to change it.

**Game**

| Setting | What it does |
|---|---|
| Foils | **On**, **Showcase** or **Off** (see [Rarity and foils](#rarity-and-foils)) |
| Foil intensity | How strongly foils shine: Subtle, Standard or Vivid |
| Card tilt | The big card view tilts toward the pointer |
| Card grades | **Full** shows wear on your cards; **Label only** shows the condition in words only |
| Prized moments | A Gem Mint Secret Rare or better of yours sparkles and chimes when it lands face-up, once a duel |
| Duel speed | How fast duels play |
| Chain prompts | Auto, On or Off (see [Chains](#chains)) |

**Duel presentation**

| Setting | What it does |
|---|---|
| Board display | How the duel board looks: **Classic**, **Clear** or **Custom** (see [Board display](#board-display)) |
| Repeated animations | Big animations play in full the first time in a duel and quicker after |
| Reduced motion | Turns off shake, flashes, summon scenes, cut-ins and drifting particles in one go |
| Summon scenes | The special scene before Fusion, Synchro, Xyz, Link and Ritual Summons |
| Ace cut-ins | A big banner when an ace monster arrives (Level 8 or higher, or 3000 ATK or more) |
| Screen shake | The board shakes on big hits |
| Flashes | Full-screen color flashes on damage and the final blow |
| Slow down for combos | When a headliner (a duelist famous for one big combo) plays that combo, the duel slows to Normal speed so you can follow it |
| Card text size | Normal, Large or Larger text for reading: card effects, the log and dialogs |
| Card term help | Card terms (Quick Effect, once per turn...) in blue; point at one to see what it means |

**Card text size** makes the text you read bigger (Large is 20% bigger, Larger 40%): a card's text in its detail and in the
reading view, the duel log, the words in dialogs and the term help, and the options in prompts. It doesn't change buttons,
titles or the text printed on the cards themselves. Long text that no longer fits scrolls.

### Board display

**Board display** is the first row under **Duel presentation**. It changes how the duel board looks, not how the duel
plays: the same moves, the same answers and the same result in every mode. Click the row (or press Left or Right, or
**A** on a controller) to step through the three modes.

| Mode | What you get |
|---|---|
| **Classic** | The board as it has always been. This is the default. |
| **Clear** | Bigger text and labels where things are hard to read: Level, ATK and DEF in a larger plate on each card's bottom edge, bigger labels, a word above each card you can use, a turn bar, and a label on your own face-down cards. Hits stay bold. |
| **Custom** | The same parts, each its own switch. |

**The first time you start a duel of your own,** before its first move, the game asks how you want the board to look.
It shows Classic and Clear side by side, each on a small board, with a button under each. Click a button, or press Left
or Right and then Enter, or press **A** on a controller. **Esc**, **B** on a controller, or a click outside the two
boards keeps the board as it is. You are asked once. The choice is saved, and you can change it at any time in Settings. Duels you
watch and replays never ask.

**Custom.** Step the row to **Custom** and six switches appear under it. The first time, they start from what the board
was showing, so stepping from Classic to Custom changes nothing until you flip one. Your switches are kept when you step
back to Classic or Clear and return.

| Switch | Values | What you see |
|---|---|---|
| Card stats | Small / Large | Large puts Level, ATK and DEF in one bigger plate on the bottom edge of each card on the field. It never covers the card's art or name. Cards in your hand, the piles and the pile viewer keep the small strip |
| Label size | Standard / Large | Larger words under the piles, in the decision panel, on the waiting line, in the duel log and in the board's hints |
| Action tags | Off / On | A word above each card you can use right now: CAN PLAY, or TARGET when you are choosing cards |
| Turn header | Off / On | A bar at the top right that says the turn, whose turn it is and the phase |
| Set card labels | Off / On | Your own face-down cards show their name and whether they are a Spell, a Trap or a monster. Off keeps the small name tag. Your opponent's face-down cards never show one |
| Hit effects | Bold / Gentle | Bold: big hits shake the board and the final blow holds longest. Gentle: softer flashes, never two close together, and only the final blow shakes. The damage number still shows. Reduced motion always makes hits gentle, with no flashes and no movement, and the row then reads "Gentle (reduced motion)". When a hit takes a duelist to 0 LP, their name plate cracks, breaks and stays broken, with a DEFEATED tag: Bold plays the whole shatter, Gentle a smaller one, and Reduced motion shows the broken plate at once, with no movement |

**If you had Playable card tabs on.** That row is now **Action tags**, and it shows a word instead of the ▶ tab. If you
had the tabs on, the game starts you in **Custom** with only Action tags on, so your board looks the same as before
apart from the word. Everyone else starts on Classic. You will still see the first-duel question once: closing it with Esc or B keeps your tags, and **Use Classic** turns
them off.

**Sound and screen**

| Setting | What it does |
|---|---|
| Master volume | Everything the game plays |
| Sound effects | Summons, attacks, damage, packs and the other game sounds |
| Music | The menu and duel themes |
| Reactive music | The music follows the duel: the boss's theme, more drive at low LP, a heartbeat when an attack could end it |
| Interface sounds | Button clicks, hovers and errors. Sound effects doesn't change them |
| Mute in the background | On at first. The game goes quiet while another window is in front, and comes back when you return |
| Colors | **Classic** (the game's own colors) or **Ink black**: true black backgrounds with thin outlines around panels, for OLED screens and dark rooms (on OLED, black uses less light). It changes at once, also during a duel, and is remembered. Some screens keep classic colors for now, among them the title screen, main menu, story scenes, loading, the Recipe Book, the Grading Desk, structure decks, Replays, Tag Duel setup and the first-duel board question. The playmat art in a duel stays in full color |
| Window | Full screen or a window. Keys, anywhere in the game: **F11**, or **Option+Return** on a Mac (where macOS may keep F11 for itself), or **Alt+Enter** on Windows. Alt+Enter never also confirms what is selected |
| Resolution | **Display's own**, or one of the display's sizes (largest first; 1280 x 800 and 1280 x 720 are always offered when they fit). In a window it resizes the window. Kept for next time. A full screen that opens taller than wide turns landscape by itself. On a Mac, full screen is always the display's own size; the size picked applies in a window |
| Card pictures | How many pictures the game found, and from which folders ([CARD-PICTURES.md](CARD-PICTURES.md)) |
| Prefer style | The art style to use when you have several ([CARD-PICTURES.md](CARD-PICTURES.md#art-styles)) |

The four volumes are sliders in steps of 5%. Drag one, click it, press the `<` and `>` buttons, or use Left and Right on
the keyboard or the d-pad. A change applies at once and is saved. At Master 0% or Music 0% the game plays no music.

**While a duel waits.** Open Settings from the duel's gear, or the menu or Settings over a campaign duel, and the duel's
music carries on at half volume. A free duel behind the main menu plays the menu music instead.

**Sounds you'll notice.** The coin spins and lands. A soft tick marks the Battle Phase and each phase where something happens, and LP tick up or down as they change.
Setting and banishing a card have their own sounds. Destroying a card is louder than sending it to the Graveyard. A chain climbs in pitch with each
link, then ticks back down as it resolves. Packs tick as each card is dealt, and the top rarities chime in the music's key.
Buttons tick when the pointer moves onto them, or when the keys or d-pad move to them.

**Controller.** **Controller style** (Cursor or Highlight) and **Button names** (Auto, Xbox, PlayStation, Nintendo) are the first two rows of the CONTROLLER section, above the button rows. See [Controller](#controller).

## Animations

Everything that happens in a duel is animated before the duel moves on:

- Cards slide between hand, field and piles. Your draws flip face-up on the way to your hand.
- Activated cards are spotlighted in the middle of the mat.
- Big summons burst onto the field. Extra Deck and Ritual Summons get their own scene: a Fusion vortex, Synchro rings,
  an Xyz galaxy, Link Arrows lighting up, a Ritual circle.
- Attackers lunge at their target. Destroyed cards shatter; banished cards fade away in pale light.
- A hit lands when the attacker reaches its target. The attacker freezes for a moment, longer for a bigger hit. The
  damage number appears at that moment over the lower part of the duelist's plate, bigger for a bigger hit, then flies
  into the LP. The LP count and the plate's jolt start with it.
- Flashes are limited, so they cannot strobe: Gentle caps them low, and Reduced motion shows none.
- The final blow holds longer for big damage and long duels. The results screen waits for it.
- Direct attacks get a big "DIRECT ATTACK". The winning hit gets "FINAL BLOW!".
- Duelists react with a speech bubble when something big happens. Both bubbles sit between the two panels, each
  pointing at its own duelist, so they cover no pile.

Too much? Turn on **Reduced motion**, or turn off single effects, in [Settings](#settings). You'll still see
everything that happens.

## Rarity and foils

Cards are drawn with their rarity's finish, like the real cards, whether they have a picture or show their plain card
(the card the game draws when you have no picture for it; see [CARD-PICTURES.md](CARD-PICTURES.md)). There are 26
rarity finishes (the plain Common finish is one of them), for example:

| Rarity | How it looks |
|---|---|
| Rare | Silver name |
| Super Rare | Shiny art |
| Ultra Rare | Shiny art, gold name |
| Secret Rare | Diagonal foil lines on the art, rainbow-silver name |
| Ultimate Rare | Raised-looking art |
| Ghost Rare | Silvery, ghostly art |
| Starlight Rare | Foil over the whole card |
| Quarter Century Secret | Like Starlight, with gold letters |

Move the mouse (or the controller cursor) near a card and the light follows it. Otherwise a glint sweeps across now and
then.

Grades work the same way: a copy's worn corners, scratches and creases show on its plain card as on a picture.

### Rarity marks

A plain card also carries a **rarity mark**: a small tag at the bottom right of its window, in the rarity's colour. It
shows on bigger cards (not on the small ones on the board or in lists), for Rare and up. It shows even when Foils is
**Off**. Cards with pictures don't get one.

| Rarity | Mark | | Rarity | Mark |
|---|---|---|---|---|
| Rare | R | | Platinum Rare | PlR |
| Normal Parallel Rare | NPR | | Secret Rare | ScR |
| Rare Parallel Rare | RPR | | Prismatic Secret Rare | PScR |
| Super Rare | SR | | Gold Secret Rare | GScR |
| Super Parallel Rare | SPR | | Extra Secret Rare | EScR |
| Starfoil Rare | SFR | | Platinum Secret Rare | PlScR |
| Mosaic Rare | MSR | | Ultimate Rare | UtR |
| Shatterfoil Rare | SHR | | Collector's Rare | CR |
| Ultra Rare | UR | | Ghost Gold Rare | GGR |
| Ultra Parallel Rare | UPR | | Ghost Rare | GhR |
| Pharaoh's Rare | PhR | | Quarter Century Secret Rare | QCSR |
| Gold Rare | GR | | Starlight Rare | StR |
| Premium Gold Rare | PGR | | | |

Common is **N** and Short Print is **SP**. You see those two in lists and in the card detail's printing line, but a plain
card doesn't wear them. The card detail uses the same short forms.

**The Foils setting:**
- **On** (default): in the campaign, each card shows your best copy. Elsewhere, its rarest classic printing (up to Secret Rare).
- **Showcase:** each card's rarest printing of all.
- **Off:** plain cards.

In the campaign every copy you own also has a grade and wear. See [CAMPAIGN.md](CAMPAIGN.md#every-copy-is-its-own-card).

### Grading and Gem Mint

In the campaign, the Grading Desk in the Card Shop is where a copy gets a grade and a slab. The Gem Mint 10 is the
rarest grade. Pack odds are unchanged: the desk is a second way to get one, and pulling a Mint copy is still the lucky
shortcut.

**Fees and turnaround.**
- The fee goes by the card's value in three steps: 100, 300 and 1,000 DP. A Starlight Rare costs 1,000 (2,000 express).
- A first submission takes 3 duels. A copy that has been in a slab and was cracked open is back after 1 duel.
  Express is always back right away.

**Getting a 9.** A copy that has never slabbed a 9 can still become one. A Near Mint 8 makes a 9 one try in 10. Every try
counts toward a sure 9 by try 20, whatever the copy's grade: the sure try lifts any copy to a 9.

**The gem roll.** Once a copy has slabbed a 9 (a card you ordered included), every regrade adds a **gem roll**: a chance
at a 10 on top of the card's own. The odds depend on the printing's tier, which goes by how many DP the packs cost for
each copy of it:

| Tier | Which printings | A 10 each try | Sure by try |
|---|---|---|---|
| A | Cheap to pull | 1 in 20 | 30 |
| B | Dearer to pull | 1 in 40 | 65 |
| C | The rarest, or in no pack | 1 in 65 | 100 |

The Grade tab names the tier of the copy you select. A slab 9 never comes back lower than 9.

**Odile's notebook.** The notebook on the Grade tab counts the tries since the last 9 and the last 10 of a card at a
rarity. Every copy of that card at that rarity shares the count. It resets when a 9 or a 10 lands. The try marked "sure
by" always lands. The notebook shows the count, not the copy's true grade.

**Selling.** Unchanged: a copy sells for a quarter of its value, never more than half of what you paid. A Starlight 10
is worth 15,000 and sells for at most 3,750.

## Replays

The game records every duel and keeps your **last 30**. You can watch them again, keep them, and share them.

**In the Replays menu:**
- **Watch** a duel.
- **Keep** a recent duel so it isn't replaced by newer ones.
- **Copy code** to share a duel. A code starts with `YGOR1:` and is about 1,000 characters of text.
- To watch a duel someone shared, click **Paste** (or paste the code into the box), then **Watch code**.

**During a duel:** the gear icon → **Save replay** keeps the duel so far and copies its code.

**While you watch:**
- Both players' hands are shown.
- The small tags that say whose card it is show each duelist's first name; titles like Captain are skipped. The
  recent-actions strip and the history drawer show up to 8 letters ("SHEPHERD"). The callouts and the chain list have
  smaller boxes, so a long name can end in "…" there. In your own duels the tags read YOU and OPP. A CPU-vs-CPU duel in
  Free Duel shows names too.
- Pause, step, and change the speed as in any duel.
- The bar at the bottom has **< Back** (one step back), **Next turn** (skip ahead), **Moments**, **Copy code** and
  **Replays** (back to the list).
- **Moments** lists the key moments: each turn, every long chain or negation, big hits and ace summons. Click one to
  jump to just before it.
- A watched replay has **no Rematch**, in the Replays menu or from the [Recipe Book](CAMPAIGN.md#the-recipe-book). Any
  result buttons left from your last duel are gone too.

**Replay Lessons.** In the campaign, the [Recipe Book](CAMPAIGN.md#the-recipe-book)'s **Watch** button opens a lesson: a
replay at the deck owner's key turn.
- A **Preparing the lesson…** screen stays up from **Watch** until the key turn is on the board. The first time you watch
  a recipe, the game plays practice duels to make the lesson (a few seconds, up to about 10 on a slower machine). After that it's saved and opens fast.
- **Esc** while it prepares cancels: you're back in the Recipe Book and nothing starts.
- To leave a lesson, use any of these:
  - **Back to Recipe Book**, in the bottom-right controls (it takes the place of **Copy code** and **Replays**).
  - **Leave lesson** on the banner.
  - **Esc**. It closes what's open first (the Moments list, the menu), then leaves.
  - The **☰** button opens a lesson menu: **Back to the Recipe Book**, **Main menu** (ends the lesson) and **Settings**.
- When the lesson ends, the result offers **Back to Recipe Book** and **Watch again**.
- You return to the same recipe. A book you opened from the shop goes back to the shop when you close it.
- In a lesson, **< Back**, **Restart** and **Moments** still jump in one go.

A replay made in a different version of the game (with different card data) may play out differently. The game warns
you.

## Known issues (full list)

This is an early version (0.3.0). Here is everything we know about. The [README](../README.md#known-issues) lists the
ones most likely to affect you.

### Platforms

- These are the first public builds, and the Windows one hasn't been tried on many PCs yet.
- Macs need Apple silicon (M1 or newer). Intel Macs and Linux aren't supported.
- The game has no publisher signature, so Windows and macOS warn you the first time you open it. See
  [Install and play](../README.md#install-and-play).

### Things that work better on a Mac for now

- On Windows, when the game window isn't in front, your first click only brings it to the front.
- On Windows, the window can be made very small. (The game still remembers the window's size on both.)
- On Windows, the game may not find your EDOPro pictures by itself.
  [Tell it where they are](CARD-PICTURES.md#windows-tell-the-game-where-edopro-is).

### Things that affect your game

- **No Limits** in the Back Alley is locked ("Coming soon").
- Two Back Alley opponents aren't in the game yet.
- Difficulty is tuned by deck, and only roughly. The early circuits are easy; the Beginner Circuit and the Rookie Cup are
  a little harder than before, now that every CPU plays at full strength.
- Every duel uses today's game rules (Master Rule 5). Historic formats use their old ban list, but not their old game
  rules.
- Don't open your save in an older version of the game: it can lose the parts it doesn't know. Copy your `mods` folder
  first if you want to try one. With the parts of the day, an older version drops today's First Light mark, so it can
  be offered again. It also drops today's Last call line and today's Overtime. Today's Last call is chosen again when you
  come back (a deal you had bought stays bought), but an Overtime you bought is gone and is on sale again. DP you
  already spent stays spent. With the Weekend Cup, an older version drops the cup's lines: a cup you are in is lost
  (the entry fee is already spent) and so are any prize packs still waiting at the counter. Collect your packs and
  finish your cup before you go back.
- We haven't measured how the game runs on slow computers yet.

### Bugs

- Six renamed duelists and one redrawn one (Professor Hollis) still use their old portraits.
- Three portraits are cut off on the right in story scenes (Ilse, Garunix and Volta Raijin).
- The Champion's Ladder's top duelist has no portrait yet.
- Deck shuffling isn't perfect in a few rare cases:
  - A card that takes from "your hand or Deck" shuffles your Deck even when you took the card from your hand.
  - A few effects that look through your whole Deck without showing you anything may not shuffle it afterward.
- CPU duelists still make a few known mistakes.
- The deck editor can pause for about 2.5 seconds the first time it opens big HD card pictures.
- Some foils and wear look weak on small cards on the board.
- A tilted card picture can be cut to its untilted shape.
- Cards still light up under the mouse while the game is in the background.

### Replays

- A replay made in a different version of the game (with different card data) may play out differently. The game warns
  you.

Found something that isn't here? [Open a bug report](https://github.com/fullstackjake/duel-circuit/issues/new/choose).
