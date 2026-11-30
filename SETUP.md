# Setting up God's Rhythm on your laptop

This takes about 45–90 minutes. Most of that is downloading Unity. You only do it once.

You will install three free programs, download the game files, make a Unity project, and add the game to it with a few clicks. At the end you press **Play** and walk around the prototype island.

---

## Before you start: check your laptop
- **Windows 10 or 11, 64-bit**
- **8 GB of RAM at minimum, 16 GB recommended.** Check under Start, then Settings, then System, then About.
- **About 30 GB of free disk space.**
- **Any graphics card from the last ~8 years.** Built-in Intel or AMD graphics work, just more slowly.

Send Claude your specs if you're unsure. To find them, press `Windows key + R`, type `dxdiag`, and press Enter. The **Display** tab names your graphics card.

---

## Step 1: Install GitHub Desktop and download the game files
1. Go to **https://desktop.github.com**, download it and install it.
2. Open it and choose **Sign in to GitHub.com**. Use the same GitHub account that owns `gods-rhythm`.
3. Click **File → Clone repository**, pick **seanmallan316/gods-rhythm**, and click **Clone**.
   - Note where it saves. The usual place is `Documents\GitHub\gods-rhythm`.
4. At the top, click **Current branch** and choose **`phase-1-research`**. That's where tonight's work is.

## Step 2: Install Unity Hub and Unity 6
1. Go to **https://unity.com/download** and install **Unity Hub**.
2. Open Unity Hub and sign in. Create a free Unity account if you need one.
3. If it asks about a licence, choose **Personal (free)**.
4. In Unity Hub, go to **Installs → Install Editor**.
5. Pick the newest **Unity 6** version marked **LTS** (its number starts with `6000.`).
6. When it asks for modules, tick:
   - **Microsoft Visual Studio Community.** Optional, but it's useful for reading code.
   - **Windows Build Support (IL2CPP).** Optional, needed later to make a `.exe`.
7. Click **Install** and wait. This is the long download.

## Step 3: Create the Unity project
1. In Unity Hub, click **Projects → New project**.
2. Choose the template called **Universal 3D**, also shown as "3D (URP)". If the template has a download button, click it first.
3. Set **Project name** to `GodsRhythmGame`.
4. Set **Location** to something like `Documents\Unity`.
   - Do **not** put it inside the `gods-rhythm` folder from Step 1.
5. Click **Create project** and wait for Unity to open. The first time takes a few minutes.

## Step 4: Add God's Rhythm to the project
1. In Unity's top menu, click **Window → Package Manager**.
2. Click the **+** button at the top-left of that window, then **Install package from disk…**.
3. Go to the folder from Step 1, open **`unity-package`**, and select **`package.json`**.
4. Unity loads the game code. A box should pop up asking **"Build the God's Rhythm prototype island now?"** Click **Build it**.
   - If it doesn't pop up, use the top menu **God's Rhythm → Build Prototype Island**.
5. When it says the island is ready, click **OK**.

## Step 5: Play
1. Press the **▶ Play** button at the top middle of Unity.
2. Click inside the **Game** view so the mouse controls the camera.
3. Press **F1** to show the controls. Press **Esc** to pause or free the mouse.
4. Press ▶ again to stop. Anything you change while playing is undone when you stop.

### Controls
| Action | Keyboard and mouse | Controller |
|---|---|---|
| Move | WASD (hold Alt to walk) | Left stick |
| Camera | Mouse | Right stick |
| Jump | Space | A |
| Roll | Left Shift | B |
| Sword | Left click | X |
| Lock on | Hold right click | Hold LT |
| Side hop / backflip | While locked on, Jump plus left/right or back | Same |
| Helix | Hold Q, then play 1 2 3 4 (A T C G) | Hold LB, then press A B X Y |
| Boat | E to board or go ashore, Space for the sail, A/D to steer, Shift to hop | Y, A, stick, B |

### Things to try on the island
1. **Ledge course:** run at the stone blocks. Each block is labelled with its height and shows a different climb.
2. **Singing Stone:** walk up and it sings **G A C**. Hold **Q** and answer with the matching DNA letters, **C T G** (A pairs with T, and C pairs with G).
   - Colour flows back into the stone and you learn the **Song of Roots**.
3. **Song Plant:** near the tall Lookout pillar, hold Q and play the Song of Roots: **A C T T C A**. A ramp of leaves grows up the pillar.
4. **Silent Husks:** the grey creatures on the hill.
   - Mix up your sword swings, and attack on the beat for bonus damage. The small light at the bottom of the screen pulses on each beat.
   - Attack when **PARRY!** appears to parry.
   - When a husk is beaten, its song returns and it becomes friendly.
5. **Song of Breath:** play **G A C C A G**. The wind turns to face where you're looking.
6. **The boat:** at the dock on the east beach. Press E, then Space to raise the sail.
   - The boat is fastest with the wind behind you, slower with it from the side, and stops dead going into it.

## Playing it as a real game (faster than inside Unity)
1. Stop Play mode, then use the top menu **God's Rhythm → Build Windows Player**.
   - The first build takes about 10 minutes; later ones take under a minute.
   - The game appears in the Unity project folder at `Builds\Windows\GodsRhythm.exe`. Double-click it to play.
2. The built game keeps its own save, separate from the one Unity uses in Play mode.
3. **Graphics settings** (Pause → Settings):
   - **Resolution scale:** Auto picks 75% on laptop graphics (Intel UHD/Iris and similar) and 100% elsewhere. 50% is the fastest; the menus and text stay sharp either way.
   - **Effects:** shadows, ambient occlusion and grass density. Auto picks Medium on laptop graphics and High elsewhere. Low is the fastest.
   - **Anti-aliasing:** smooths jagged edges. Auto turns it off on laptop graphics.
4. On an i3 laptop with Intel UHD graphics, the automatic settings run the village at about 30 fps, up from 16 with everything at full.

### Measuring speed (benchmark)
Run the built game from a terminal with `-grbench`:
```
Builds\Windows\GodsRhythm.exe -grbench -screen-fullscreen 0
```
It flies over the island, then times the village, the cliffs and the Hush Fortress, and quits after about 40 seconds. Nothing is saved.
The results are in `%USERPROFILE%\AppData\LocalLow\DefaultCompany\GodsRhythmGame\grbench.txt`.
Optional extras: `-grscale 0.5` (resolution scale), `-greffects 0|1|2` (Low/Medium/High), `-graa 0|1`, and `-grshots NAME` (a screenshot of each spot, saved to the same folder).

## Accessibility
Pause → Settings → **Accessibility...** has text size, captions, colour-blind Helix colours, camera shake, and **Rhythm assist**: Wide or Widest makes the beat timing more forgiving for sword grades, parries, Helix notes and the Maestro's notes.

---

## Getting new versions
When Claude pushes new work:
1. Open **GitHub Desktop** and click **Fetch origin**, then **Pull origin**.
2. Switch back to Unity. It reloads the code by itself.
3. If the island itself changed, run **God's Rhythm → Build Prototype Island** again.

## Letting Claude work on your laptop directly
In the **Claude desktop app**, go to **Settings → Claude Code → Remote Control** and share these two folders:
- the `gods-rhythm` folder from Step 1
- the `GodsRhythmGame` Unity project folder

Then tell Claude in the chat. Claude can then read Unity's error log, fix problems and test changes on your laptop.

---

## If something goes wrong
| What you see | What to do |
|---|---|
| **Pink or magenta objects** | A shader failed to compile. Open **Window → General → Console**, click the red errors, copy the text and send it to Claude. The game still plays, because the builder falls back to standard materials. |
| Red error about "Input System" or "UnityEngine.Input" | Go to **Edit → Project Settings → Player → Other Settings → Active Input Handling**, choose **Both**, and let Unity restart. |
| No **God's Rhythm** menu | The package didn't load. Check Package Manager → **In Project** for "God's Rhythm". If it's missing, repeat Step 4. If it's there, look in the Console for red errors. |
| "Enter Safe Mode?" when opening the project | Choose **Ignore**, then send Claude the Console errors. |
| It runs slowly | In the game: Pause → Settings → lower **Resolution scale** and set **Effects** to Low. Inside Unity, also make the Game view window smaller. The built game (God's Rhythm → Build Windows Player) runs faster than Play mode. |
| Black cartoon outlines are missing | In the Project window, search `t:UniversalRendererData`, select the renderer, and set **Depth Priming Mode** to **Disabled**. |
| Floating sign text shows through hills | Run **God's Rhythm → Build Prototype Island** again. Newer builds draw signs with their own shader, which hides them behind terrain and fades them with distance. |
| The game runs slowly after rebuilding the island | The builder raises the active URP quality asset to 140 m shadows and 4x MSAA. Lower **Shadow Distance** or set **Anti Aliasing (MSAA)** to Disabled on that asset under **Edit → Project Settings → Quality**. |
| The camera won't turn | Click inside the Game view. Esc frees the mouse again. |
| You fall off the world | You're placed back automatically where you last stood on solid ground. |

**What to send Claude when stuck:** a screenshot (Windows key + Shift + S), plus the text of any red Console errors.
