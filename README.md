# Angel Pet – a little angel dog for your desktop

An angel dog (with a halo and wings) that lives on your Windows screen. It walks along the taskbar, climbs desktop icons, hides behind folders, strolls along window edges, eats, sleeps, plays fetch, begs for treats and celebrates its birthday with you.

![Pet poses](docs/preview.png)

---

## 1. Run it on your PC

1. Install the **.NET 8 SDK** (Windows x64): https://dotnet.microsoft.com/download/dotnet/8.0
2. Unzip the project folder.
3. Double-click **`run.bat`**.

The first run takes about a minute to download libraries. Then the **name & birthday** window appears, and your pet shows up next to its house in the bottom-right corner of the screen.

> You can also open `AngelPet.sln` in **Visual Studio 2022** (with the ".NET desktop development" workload) and press **F5**.

## 2. Build an .exe to share with friends

Double-click **`build-exe.bat`**. When it finishes, the file is at `publish\AngelPet.exe`.

- It's a **single file** (about 60–70 MB). Your friends don't need to install .NET; they just download it and double-click.
- The first time it opens, Windows may show **"Windows protected your PC"** because the exe isn't digitally signed. Click **More info**, then **Run anyway**.
- Each person names their own pet and sets its birthday the first time they open it.

The equivalent command, if you prefer typing it yourself:

```
dotnet publish AngelPet/AngelPet.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

## 2b. Share on GitHub with automatic updates

Host the game on GitHub and your friends get every new version **without losing their pet's progress**. Progress lives in `%AppData%\AngelPet\`, not next to the exe, so replacing the exe never touches it. The app also keeps a daily backup (`save.backup.json`).

**One-time setup**
1. Create a free account at https://github.com and a **public** repository, for example `AngelPet`.
2. Upload the whole project folder, including the `.github` folder. The easiest way is **GitHub Desktop** (https://desktop.github.com): *File → Add local repository*, then *Publish repository*.

**Release a version**
1. On your repo page: **Releases → Draft a new release**.
2. Under *Choose a tag*, type a version such as `v1.0.0` and pick *Create new tag*. Write a short note about what's new, then click **Publish release**.
3. Wait 3–5 minutes. GitHub Actions builds the game and attaches `AngelPet.exe` to the release (you can follow progress in the **Actions** tab).
4. Send your friends the link `https://github.com/<your-username>/<repo>/releases/latest`. They download `AngelPet.exe` from there.

**Ship an update**
1. Change the code, then commit and push (GitHub Desktop: *Commit* → *Push origin*).
2. Create a new release with a **higher** version, for example `v1.0.1`.
3. Within a few hours (or right away when they restart the app), your friends' pet says a new version is here, and an **Update!** bubble appears in the house menu. One click downloads the new version and restarts the game. Name, birthday and progress are all kept. They can also use *Check for updates* in the tray menu.

> Only exe files downloaded from GitHub Releases can update themselves. A copy built locally with `build-exe.bat` doesn't know which repo to check, so the first version you hand out should come from a release.

## 3. How to play

| Action | What the pet does |
|---|---|
| **Click the house** | Bubbles pop up: Feed · Treat · Home · Fetch · Settings (plus Cake on its birthday, and Update! when a new version is out) |
| **Settings** | Change your pet's name and birthday |
| **Feed** | The food and water bowls fill up; the pet runs over to eat, then drink |
| **Treat** | Your cursor becomes a treat bag. The pet chases it, jumps and barks. After 3 good jumps it gets the treat; you can also **click** to drop the treat. Press **Esc** or **right-click** to put the treat away |
| **Fetch** | Drag the ball and let go to throw it. The pet chases it (it can even catch it mid-air), carries it back and drops it near your cursor. Press the button again to put the ball away |
| **Home** | The pet goes into its house, lies with its head peeking out the door, and naps if it's sleepy |
| **Drag the pet and let go** | It flaps its wings. Drop it from high up and a cushion appears to catch it, boing boing |
| **Click the pet** | It barks and hops happily |
| **Move the mouse back and forth over the pet** | Petting: it squints and wags its tail; keep going and it rolls over for belly rubs |
| **Right-click the pet** | It sits and shakes paws |
| **Drag a file onto the pet** | It sniffs and tells you the file's name and size (read-only, nothing is changed or deleted) |
| **Swipe the mouse fast near the pet** | It pounces |

**What it does on its own:** wanders, sits watching your cursor, lies down, sleeps (with Zzz), sniffs, digs, scratches its ear, shakes off, stretches, yawns, chases its tail, does zoomies, sneezes, rolls on its back, climbs desktop icons, hides behind icons and peeks out, and strolls along window edges (drag the window and it rides along; close the window and it falls onto a cushion).

**Like a real dog:**
- It has hunger, thirst, energy and happiness. When its bowl is empty it sits by the bowl and looks at you. As an angel it never gets sick; it just gets a bit sad and droops its ears.
- If you're away from the PC for 5 minutes, it lies down in the middle of the screen and sleeps while it waits. When you come back, it runs over to greet you.
- When a new file lands in your Downloads folder, it tilts its head.
- At night (10pm–6am) it's sleepier; in the morning it's more energetic.
- From December to February it automatically **wears its houndstooth coat**.
- **Birthday:** it wears a party hat, there's confetti, and a **cake** appears next to the house. Click the cake (or the "Cake" bubble) and the pet eats it.
- It hides automatically while you watch videos or play games in full screen.

**Tray menu** (right-click the pet icon in the bottom-right of the taskbar): feed, treat, fetch, call home, walk on windows on/off, play with icons on/off, coat, size, mute, start with Windows, change name & birthday, check for updates, hide pet, exit.

## 4. Data and troubleshooting

- The pet's data is saved at `%AppData%\AngelPet\save.json`. Delete this file (and `save.backup.json`) to start over and name the pet again.
- If something goes wrong, details are written to `%AppData%\AngelPet\log.txt`.
- If the pet doesn't climb icons: Windows must be showing desktop icons (right-click the desktop, View, Show desktop icons), and the desktop must not be covered by other windows.

## 5. Customizing the pet's look

The pet is drawn as vectors in `AngelPet/Assets/rig.json`, which is generated by `tools/rig_build.py`. To change fur colors, ear shape or poses, edit that Python file and run:

```
python tools/rig_build.py --preview docs/preview.png
```

This updates `rig.json` and renders a preview image. Rendering the preview requires `rsvg-convert`.

## Source layout

```
AngelPet/
  Program.cs              startup, only one pet at a time
  Core/                   Win32, window/icon scanning, save data, synthesized sounds, speech lines
  Visual/                 the pet (DogRig), house/bowl/cake/ball art, particle effects
  Windows/                transparent windows: pet, house, props
  Logic/                  Game (main loop), Pet (physics + animation), Pet.Behaviors (all behaviors), Tray, SetupWindow
tools/rig_build.py        generates the pet's vector art
```
