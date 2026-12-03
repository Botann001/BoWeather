# BoWeather - Interactive Desktop Weather & Window Physics

**BoWeather** is a standalone desktop app for Windows, inspired by the look of **[Snowy](https://snowy.aauburn.com)** and the interactive features of **[KoiArt](https://koiart.app)**. It adds transparent weather effects on top of your desktop, with **smooth, calming, interactive window physics**.

**[⬇️ Download the latest release](https://github.com/Botann001/BoWeather/releases/latest)** (portable, no installation needed)

---

## 🆕 Latest Changes (on `main`, not in a release yet)

- **🍂 Autumn leaf tools:** fallen leaves now pile up on the Taskbar and on window titlebars. Rake them into piles, lift piles with a shovel, blow them around with a leaf blower, and right-click a pile to burst it.
- **🌧️ Rain tools:** puddles form on the Taskbar. Catch the rain in a bucket, stay dry under an umbrella, mop up puddles, and place up to 5 buckets that fill by themselves. A rainbow appears for a few seconds when the rain stops.
- **🧑‍🤝‍🧑 Rain characters:** a schoolgirl and a schoolboy with umbrellas stroll along the Taskbar. They look into buckets, point at the rainbow, meet and share one umbrella, wave when clicked, and can be dragged onto a window.
- **🎛️ Season button:** the left feature button in the Control Center follows the weather: **Christmas…** in snow, **Tool: …** in autumn and rain, and hidden for Sakura and Fireflies.

To try these now, [build from source](#build-from-source). They will be included in the next release.

---

## 🆕 What's New in v1.2.0

- **⛄ Snowman dress-up panel:** right-click a finished snowman to open a "Fashion week, but colder." panel with **Hat, Face, Body and Clothes** tabs. Each snowman keeps its own outfit.
- **🎄 Redrawn Christmas decorations:** all decorations are now sharp vector art at any size, plus **4 new ones**: Snowman, Reindeer, Snowflake and Lantern.
- **💡 Twinkling string lights:** each bulb now fades between dim and bright on its own rhythm.
- **🖥️ Better multi-monitor support:** drag snowballs, snowmen and Christmas decorations from one monitor to another. Decorations work on every monitor and come back on the right screen after a restart.

See the [full release notes](https://github.com/Botann001/BoWeather/releases/tag/v1.2.0) for details.

---

## ✨ Features

1. **❄️ Pillowy snow blanket on titlebars and tabs**
   - Snow piles up along the top edge (titlebar and tabs) of your open windows (File Explorer, Chrome, Notepad, Terminal, etc.), forming a **soft, naturally wavy blanket**.
   - **Sits right on the tabs:** the snow is placed exactly on top of the Windows 11 tab bar/titlebar, with no floating gap.
   - **Rounded corners (fillet curves):** the left and right ends of the snow curve smoothly to follow the rounded corners of Windows 11 windows.
   - **3D volumetric shading:** bright white on top, a cool shadow underneath, and sparkling snow crystals along the ridge.
   - The bottom of the screen and the Windows Taskbar get a snow blanket too.

2. **💨 Shake-off physics**
   - Drag or shake a window quickly and:
     - The snow on top of it **slides off and falls down**.
     - The falling snow **lands on the Taskbar, making the pile there thicker**.
     - A fixed particle pool keeps the falling snow tidy, so it never floods the screen.
     - Once the window stops moving, fresh snow slowly builds up on it again.

3. **⛄ Roll snowballs and build snowmen (KoiArt style)**
   - **Roll a snowball:** hold the left mouse button and drag sideways across snow (on a window ledge or the Taskbar). A 3D snowball rolls along and grows as it picks up snow.
   - **Lift and move:** click and drag a snowball to pick it up. Throw it, or drop it onto another window.
   - **Stack a snowman:**
     - Drop a second snowball on top of the first → a **2-ball stack** (body and base).
     - Roll a third ball and drop it on top → it **turns into a snowman!** New snowmen start plain: coal eyes, a smile and a carrot nose.
   - **Dress up your snowman (new in v1.2.0):** right-click a snowman to open the dress-up panel:
     - **Hat:** top hat, bobble hat, crown, cowboy hat, party hat, earmuffs, viking helmet, Santa hat, elf hat, antlers, headphones, pirate hat.
     - **Face:** 7 expressions (smile, happy, wink, surprised, sleepy, grumpy, blushing), eyewear (sunglasses, round glasses, monocle) and nose (carrot, glowing red nose, button nose).
     - **Body:** twig arms or mittens, coal or colorful buttons.
     - **Clothes:** red, green or striped scarf, bow tie, tie, string-light necklace, vest, cape.
     - Click an item again to take it off. ↺ resets the snowman to plain, and **Shatter** smashes it.
   - **Shatter physics:** right-click a single snowball (or a 2-ball stack) to burst it, or throw a snowball at a snowman. Snow chunks, a shockwave and any hat or carrot nose go flying.
   - **Take it for a ride:** a snowman sitting on a window moves smoothly with that window when you drag it.

4. **🧹 Sweep snow with your cursor**
   - Move the mouse over snow on a window or the Taskbar to gently sweep it away along the cursor's path.
   - Falling snow gradually fills the gap back in over 3–4 seconds.

5. **🚜 Snowplow**
   - A yellow snowplow with spinning tracks and a flashing orange beacon that clears snow off the Taskbar and pushes a wave of snow ahead of it.
   - Turn on **Auto Snowplow Patrol** in the Control Center, or press **Call Snowplow**. **Left-click** the truck to turn it around, **right-click** for turbo.

6. **🎄 Christmas decorations**
   - Open the decorations panel (**Christmas…** in the Control Center, or **🎄 Christmas Accessories…** in the tray menu) and add up to 30 items: a 3D Christmas tree, string lights, candle, red and gold baubles, star, wreath, stocking, candy cane, gift, bells, gingerbread man, holly, Santa hat, snow globe, hot cocoa, boat, and (new in v1.2.0) **snowman, reindeer, snowflake and lantern**.
   - Drag decorations anywhere, drop them on top of a window to ride along with it, and **scroll over a decoration to resize it**. Light strings can be stretched by their end handles.
   - Live animations: twinkling lights, flickering candles and lantern, snow swirling in the snow globe, steam over the cocoa, a glowing reindeer nose, ringing bells and a rocking boat.
   - **Behind windows** option: decorations stay behind your app windows so they never get in the way.
   - Panel available in **English and Indonesian**, in **Light and Dark mode**. Your decorations are saved and come back next time.

7. **🍂 Autumn leaf tools** *(on `main`)*
   - In **Autumn leaves** weather, fallen leaves stay on the Taskbar and on top of windows instead of disappearing. The oldest ones slowly fade so it never gets crowded.
   - Click **Tool: …** in the Control Center to open the **Autumn Tools** panel and pick a tool. It shows up at your cursor:
     - **✋ Hand:** normal mouse.
     - **Rake:** hold left click and drag along the bottom of the screen to gather leaves into a pile that grows as you rake. Raking over another pile merges them.
     - **Shovel:** click a pile (or loose leaves, also on a window titlebar) to scoop it up, then release to drop it, even on top of a window, where it rides along.
     - **Leaf blower:** hold left click to blow leaves away, including leaves that are still falling and leaves on top of windows. It blows the way you move the mouse.
   - **Right-click a leaf pile** to burst it into the air.

8. **🌧️ Rain tools, puddles and rainbow** *(on `main`)*
   - In **Rain** weather, puddles form in shallow dips along the Taskbar, grow wider as they fill, and ripple when drops land.
   - Click **Tool: …** in the Control Center to open the **Rain Tools** panel:
     - **Bucket:** hangs from your cursor and catches the rain. Hold left click to tip it and pour.
     - **Umbrella:** rain runs off its edges and the area underneath stays dry.
     - **Mop:** hold left click and drag over a puddle to dry it. Lift the mop to wring it out.
     - **+ Place a bucket:** puts a bucket on the Taskbar that fills by itself (up to 5). Drag it with the hand (swinging a full bucket spills it), drop it on a window, right-click to pour it out, right-click again when empty to remove it.
   - When you switch away from rain, the puddles dry up and a **rainbow** appears for about 3.5 seconds.

9. **🧑‍🤝‍🧑 Rain characters** *(on `main`)*
   - In the Rain Tools panel, press **+ Schoolgirl** or **+ Schoolboy** (up to 4 characters).
   - They stroll slowly along the Taskbar under their umbrellas, sometimes stopping to stand, look back or look up at the sky. Rain bounces off their umbrellas.
   - They react to things around them:
     - **Standing buckets:** they stop and look into one, or turn away from it.
     - **Rainbow:** they close their umbrella and point at it before heading home.
     - **Each other:** when the girl and the boy meet, they stop face to face, then walk on together under the boy's umbrella, now and then stopping side by side.
   - **Mouse:** left-click to make them wave, drag to pick them up and drop them on a window (they walk along it), right-click to send them home.
   - Character art lives in `assets/characters/<girl|boy>/` (walk cycle plus poses). Missing optional poses fall back to a similar pose.

10. **🖥️ Multi-monitor**
   - Weather effects run on every connected monitor.
   - Snowballs, snowmen and decorations can be dragged across monitors (new in v1.2.0). If a monitor is unplugged, its decorations move to the main screen.

11. **💨 Wind strength (Snowy style)**
   - 🍃 **Calm**, 💨 **Breeze** or 🌪️ **Windy**. The wind blows to the left, like Snowy's default.
   - Set it in the Control Center or from the tray icon menu → `💨 Wind Strength`. Particle density (Low / Medium / High) is right next to it.

12. **🌸 Weather effects**
   - ❄️ **Snow:** softly glowing snow in 5 depth layers (bokeh, 6-branch ice crystals, fluffy flakes, fine snow dust) that piles up on the Taskbar and window titlebars.
   - 🌸 **Sakura:** pink petals that twist and spin in 3D on the wind.
   - 🍂 **Autumn leaves:** red, orange and gold maple leaves drifting down and piling up (see Autumn leaf tools).
   - 🌧️ **Rain:** slanted rain that follows the wind, with splashes where it hits windows and puddles on the Taskbar.
   - ✨ **Fireflies:** glowing night-time lights with a soft pulsing aura.

13. **🖼️ 8-time-of-day wallpapers**
    - Turn on **Auto Wallpaper (8 Time Slots)** in the Control Center and your desktop wallpaper changes smoothly with the weather theme and the time of day (dawn, sunrise, morning, midday, golden hour, afternoon, dusk, night).
    - You can also apply the current theme's wallpaper once, or choose your own from the tray menu.

14. **🎮 Auto-pause for games and fullscreen apps**
    - BoWeather detects when a game (VALORANT, PUBG, Steam games, etc.) or a fullscreen video is running:
      - The effects become fully transparent and pause (**0% CPU and 0% GPU**).
      - Your game stays clean and your FPS stays at its maximum.
      - The weather comes back as soon as you return to the desktop.
    - Toggle it from the tray icon menu: `🎮 Auto-Pause during Games / Fullscreen`. `⏸ Pause Animation` pauses manually.

15. **⚡ Light and stable**
    - Smooth 60 FPS, under 1% CPU, about 30 MB of RAM, no extra runtime to install.
    - 100% click-through: mouse clicks and typing go straight to the apps underneath.

---

## 🚀 Getting Started

### Portable release (recommended)
1. Download `BoWeather-v1.2.0-Portable.zip` from the **[Releases page](https://github.com/Botann001/BoWeather/releases/latest)**.
2. Extract it anywhere. Keep the `wallpapers` and `assets` folders next to `BoWeather.exe`.
3. Double-click `BoWeather.exe`. No installation needed.

### Using BoWeather
- **Control Center:** click the small floating pill at the top of the screen, click the BoWeather tray icon (near the Windows clock), or press **Ctrl + Shift + W**. Pick a weather theme, wind, particle density, wallpapers and light/dark mode. The left feature button follows the weather: **Christmas…** in snow, **Tool: …** in autumn and rain.
- **Tray menu:** right-click the BoWeather tray icon for weather, wind strength, particle density, wallpapers, window physics, auto-pause, Christmas decorations and exit.
- **Exit:** use the red Exit button in the Control Center, or right-click the tray icon → Exit.

### Build from source
BoWeather is plain C# (Windows Forms / GDI+) and builds with the C# compiler that ships with Windows (.NET Framework 4.x). No Visual Studio needed.
1. Clone the repository.
2. Run `build.bat` (compiles everything in `src\` into `BoWeather.exe`).
3. Run `run.bat` or `BoWeather.exe`.

`package.bat` builds the portable ZIP into `dist\`.
