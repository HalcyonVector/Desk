# Desk: A Live Home Screen for a Windows Laptop

Can a web page replace the Windows desktop without slowing the laptop down? Desk is an attempt to answer that by measuring it. It puts a clock, calendar, countdowns, class timetable, air quality and app dock where the desktop icons normally sit, stays there when you press Show desktop, and joins three kinds of data on one screen: live air quality, your own calendar and dates, and readings from the laptop itself. Every design choice that cost speed was timed, and the numbers are in Findings.

Built with C# (Windows Forms, WebView2) and vanilla JavaScript, adapted from [BetterTab](https://github.com/rahul-codes-insta/better-tab) by Rahul Codes.

> **What it's for:** seeing what today looks like the moment the laptop is on (next class, days to the exam, the air outside) and opening your apps from the same place, without a separate widget program for each.

![Desk over Manhattan at night: a large clock in the sky, a calendar and a paper note on the left, a to-do list and the weather on the right, the notch at the top and the dock in place of the Windows taskbar](docs/screenshots/manhattan.jpg)

![The Fuji wallpaper: the clock behind the snowy peak at sunrise, with a record player, two paper notes, a to-do list, the calendar and the weather in shades taken from the photo](docs/screenshots/themes.jpg)

<sub>Events, classes, notes, music and habits in the screenshots are sample data.</sub>

---

## Disclaimer

Desk is a personal project. Air quality figures are model estimates, not readings from a station near you, so check official sources before acting on them. It is not affiliated with Microsoft, Google, Marvel, Manchester United, ESPN or any app whose icon appears in the dock.

---

## Findings

Measured on one laptop (Windows 11, 1920x1080 at 125% scaling):

- **Frosted glass was the slowest thing on the screen.** Scrolling the widget chooser ran at 26 frames a second, with single steps freezing for up to 132 ms. Switching effects off one at a time showed that the live blur behind the window was the whole cause. With a solid tint the same scroll runs at 144 frames a second, and the worst frame is 7 ms.
- **Hidden work can freeze visible work.** The chooser also stalled for about 600 ms roughly a second after opening. It was drawing a placeholder icon for each of 249 installed apps, on a tab that was not open. Drawing only the icons in view removed the stall.
- **A web page as a desktop fits in about 155 MB.** That is the private working set of all seven processes with widgets on, using 0.33% of the processor over 15 seconds.
- **A moving wallpaper is only cheap when it moves slowly.** Drawn by the page, falling rain used 73% of one processor core and a storm 94%. Handing the drawing to Windows' own compositor brought Desk down to between 2 and 5%, but the graphics chip then worked at 44% for rain, because it redrew at the full rate of the screen. Letting everything follow one clock that turns 12 to 30 times a second cut that to 13% for rain and 2 to 3% for mist and city lights.
- **It is ready in 1.1 to 1.5 seconds** from starting the program to a drawn page. That is with Windows already running. Right after a restart it is slower, because everything else is starting too: one measured restart took 33 seconds. So the program now draws the saved wallpaper first, 0.1 seconds after it starts, and keeps it up until the page is finished behind it.
- **Repeating calendar events are easy to lose.** A calendar feed lists a weekly class once, with a rule. Reading only the listed dates hid every repeat after the first. The rules are now expanded, including skipped dates, moved dates and months too short for the 31st.
- **Two background scans at once broke each other.** Windows shares its app-list objects between threads, so opening the chooser twice quickly left the second list loading forever. The scans now take turns.

---

## Features

### Desktop

- Sits in the desktop layer, so Win+D and the Show desktop button both show it.
- Turns on and off from an icon beside the Windows clock, and can start when you sign in.
- Changing mode shuffles the widgets like cards: they gather in a pile under the clock, and the other mode's are dealt from it.
- Can keep the Windows wallpaper the same as its own bundled picture as that changes. This is off until you choose it in the icon's menu, and your earlier wallpaper comes back when you turn it off.
- **Chill and Work modes**, each with its own dock, widgets and wallpaper. Work hours can switch them for you.
- The dock opens installed programs and websites, and search finds both.

### Dock in place of the Windows taskbar

- One bar for everything: your apps, the other windows that are open, the clock, and signs for Wi-Fi, volume and battery (hover for the percentage). Turn it on or off in Settings, from the dock's right-click menu or from the tray icon. Turned off, the Windows taskbar and Desk's own bar both come back.
- A dot marks an open app and a line marks the one in use. Click to open, switch or minimize, middle-click for another window, drag to reorder, and right-click to close a window or keep an app on the dock. Resting on an app shows live pictures of its windows, to choose or close one.
- Start, hidden icons, quick settings, notifications and Show desktop each have a place on it.
- Moves out of the way of windows that need the space and of Windows' own search. It comes back when the pointer rests at the bottom edge, and stays away from full-screen videos and games until you press the Windows key. Then it stays for as long as the pointer is on it.
- The icon under the pointer grows with a small bounce, inside a bar that stays still. Icons hop while their app starts, and glide when the dock changes. Nothing moves when animations are turned off in Windows.

### Switching windows

- **Alt+Tab** shows a strip of live pictures of the open windows, in the dock's glass. The mark slides along with each Tab, and the chosen picture grows into its window. A quick tap switches without showing the strip. Shift, the arrow keys, Esc, Delete and the mouse work in it.
- **Windows+Tab** spreads every window out over the blurred wallpaper. Type to find one by its title. A button opens the Windows view for virtual desktops.
- Both come with the dock and can be turned off in Settings. Windows' own appear in exclusive full-screen games, while a program running as administrator is in front, and when Desk doesn't answer.

### Notch at the top of the screen

- A small tab in the middle of the top edge with the time, the cover and progress of what is playing, and the minutes left on a timer.
- Click it and it swings open with nine tabs, and opens on a call or recording that is going on, or else on the last one used. Behind each tab lies a dimmed view of the wallpaper, or the cover of what is playing, which also gives the tab its colour. Clicking anywhere else closes it.
  - **Music**: the cover, the buttons, a line to jump through the track, the volume, and, when turned on, the words of the song as they are sung.
  - **The day**: the next three events and classes, and a timer of 5, 15, 25 or 45 minutes.
  - **Sound**: where the sound plays, a slider and mute button for up to four apps, and a mute button for the microphone. The mouse wheel moves the slider under the pointer.
  - **Shelf**: drop up to ten files on the notch and drag them out somewhere else later, one by one or all together. Only their places are remembered, and dragging out always makes a copy, so the files stay in their own folder. The five newest downloads are one click away.
  - **Clipboard**: the last six texts and pictures copied. A click copies one again.
  - **Discord**: how long a call has lasted, muting yourself, silencing the others, and how loud they are.
  - **Record**: a video of the main screen with what the laptop is playing, saved in the Videos folder.
  - **Claude**: whether each Claude Code session is working, done or waiting for an answer. A message slides out when one finishes or asks something while another window is in front.
  - **United**: Manchester United's next match with a countdown, the last five results, the place in the table and the three matches after. During a match the score stands beside the time, and kick-off, goals and full time slide out as messages, unless goal alerts are turned off.
- Reminders slide into it, and a new song shows its name for a few seconds. So does a pair of headphones when it connects and the sound moves to it.
- Steps aside for a maximized window and comes back when the pointer rests at the top edge. It stays away from full-screen videos and games.
- Turn it off in Settings, under Dock, from its right-click menu or from the tray icon.

### Start, quick settings and notifications

- **Start** opens from the dock or with the Windows key, as wide as the dock. One side is a piece of the current wallpaper with the clock behind its front layer and the next plan from the calendar. The other has a search for apps, Windows settings and recent files, the apps pinned in Windows' own Start, and three recent files. A strip of letters jumps through every app. Resting the pointer on an app in the dock closes Start, so the Windows key also works as a quick way to the dock.
- **Quick settings** (Windows+A) has the network and Bluetooth device in use, volume, brightness, what is playing and the battery. Its lists slide in over the switches: they connect to any Wi-Fi network in range, asking for the password of a new one, connect paired Bluetooth headphones and speakers, and choose where sound plays.
- **Hidden icons** are the small ones other programs keep running with. Clicking and right-clicking them works as on the Windows taskbar.
- **Notifications** (Windows+N) are grouped by app, above a month with classes and events.
- Takes its shade from the wallpaper, and changes its apps with Chill and Work.

### Widgets

- Add widgets with the plus button on the dock, or right-click the empty desktop. Each one can be turned on, moved and resized. A photo can be dragged by the picture itself.
- **Marvel countdown:** the days until the next film, show or new season, on its poster, with the two that follow. The large size also keeps track of which ones since May 2023 you have seen.
- Sticky notes are ruled paper, held up with tape in the colour of the wallpaper.
- Calendar, countdown, timetable, habits, air quality, sun and moon, year progress, now playing, laptop readings and recent files.

### Spending

- Type "120 lunch", "auto 60 yesterday" or "450 books on 12" and it is added under a type such as Food or Travel. Change the type once and the same place goes there next time.
- Shows what is left of a monthly budget and how much that is per day, or how the month compares with the last one when no budget is set.
- The full view draws the month as a climbing line against an even pace, and ranks where the money went by type or by place. Any purchase can be changed or removed, and earlier months stay.

### Calendar

- Type an event in plain words, such as "Lab 2pm" or "Study 5-6:30pm".
- Shows events from a Google, Outlook or Apple calendar through its private iCal link, and dates from your countdowns.

### Timetable

- Fill it in from a picture: choose a file or paste a screenshot, and the days, hours, names and rooms are read into a list beside the picture. Nothing is saved until you have checked it.
- Cancel one class or a whole day, or add an extra class, for that date only. The weekly timetable, reminders and morning card all follow.
- The next class is shown with its room and how long is left.
- **Attendance:** once a class ends, the widget asks whether you went. Each subject then shows its percentage and how many more classes can be missed, or how many to attend in a row, to stay at the minimum you set. Classes held before you started can be added.
- **Folders and links:** each subject can have a folder and a link, such as its notes and its Teams page. Clicking the class opens them, and so does typing "open ds". "open ds notes" opens only the folder.
- **Holidays and exams:** read from a picture of a college calendar or holiday list, or typed in. They appear in the calendar, and on days marked as having no classes the timetable, reminders and attendance pause.

### Music

- Shows what Spotify, a browser tab or a video player is playing, with pause, skip, shuffle and repeat, for players that allow them.
- On the wide size a song plays on a record, with its cover as the label and an arm that moves inwards as it goes on. The plain cover is one setting away.
- Drag or click the line to jump to any point. With several players open, a button switches between them.
- Players that share no picture or artist, such as the Netflix app, get a cover made from the app's own icon, the time it will end, and buttons that move back or forward 10 seconds.

### Search and apps

- The search bar opens your apps and searches the web, and also understands "120 lunch", "remind me at 6 to call home", "timer 25" and "18% of 2400". It changes classes for one day, such as "cancel physics tomorrow" or "extra lab friday 4pm", and controls the laptop with "volume 30", "mute", "brightness up", "wifi off", "bluetooth on", "lock" and "sleep". It answers questions from what is saved in Desk: "when is ds", "am i free friday at 3pm", "attendance physics", "spent this week", "money left", "next holiday" and "next exam". One line above the bar says what Enter will do, additions can be undone, and Shift+Enter always searches instead.
- A running timer counts down in the closed search bar.
- Tiles for sites like WhatsApp, Netflix and Spotify open the installed app when there is one, and the website when there is not.

### Photos and places

- A photo widget that takes turns through any number of folders on the laptop, a shared Google Photos album, or both, and always shows the whole picture.
- **On this day:** mixes in pictures from your folders taken on today's date in earlier years, with the year in the corner.
- **Glass folder:** the three newest things in a folder stand in a glass folder tinted by their colours, and rise when you point at it. Clicking one opens it, or finds it in its folder if it is a program. What's inside can be hidden.
- **Glass folders in File Explorer:** folders you choose in Settings, or all your own folders at once, get a glass icon in a colour of their own, with their newest files in it, drawn again within ten minutes when something new arrives. A project shows the first picture in its README instead. One switch turns them all back to exactly how they were.
- Right-click the temperature, or a weather, air or sun widget, to change its location.
- **Home and college:** set two towns and the weather, air, sun times and wallpaper follow whichever one the laptop is near. The laptop's location is compared on the laptop and never saved.

### Morning card

- The first time you see Desk each day, one card shows today's events and classes, open to-dos, the weather and what the air quality means for going outside. A soft, blurred copy of the wallpaper lies behind it until you close it.
- The day is drawn as a sky from 5 am to midnight, using the real sunrise and sunset, with the temperature and your events on it.
- Before it appears, the screen goes dark for a moment and the lights come up on it, once a day.
- Click anywhere to close it. Right-click the empty desktop and choose Show today to see it again.

### Reminders

- Shown in the notch, or on a small card in the corner when the notch is off, before each calendar event and class, 5 to 60 minutes ahead, and at 9 am for all-day events and countdown dates.
- Every message stays for 12 seconds, then slides or shrinks away by itself. Pointing at it keeps it there. If you are away from the laptop, or a film fills the screen, it waits up to ten minutes for you.
- Appears over other windows without taking the keyboard, even when Windows notifications are off. Clicking it opens the calendar.

### Alerts

- Low battery at 20, 10 and 5 percent, with the time left and when Windows will hibernate, and a note once the battery is full.
- Connected Bluetooth devices from 20 percent, if they report their battery.
- The internet going away for half a minute, and coming back.
- A drive with less than 10 GB left, and a Windows update waiting for a restart.
- They show in the notch, or on a card in the corner, even when Windows notifications are off. The battery at 10 and 5 percent also shows over films and games, with a sound; the rest wait. Each kind has its own switch.

### Wallpapers

- Forty-one pictures, or your own. Where the clock would cover a peak or a skyline, that part is cut out so the clock sits behind it.
- Among them: Old Trafford at sunset, a floodlit ground, two cars at night, a castle under storm clouds, lightning over a city, Manhattan, Tokyo, Mount Fuji, a torii by the sea, a Himalayan glacier under the stars, sea cliffs, wet Shinjuku, a tram at night, the Carina Nebula, and Kolkata with the Howrah Bridge, the Victoria Memorial, a yellow taxi, the trams and Durga.
- **They move a little.** Stars and city lights twinkle where they are in the picture, mist drifts through the valley, and rain, snow, petals or embers fall. When it rains, snows, storms or is foggy outside, the wallpaper shows that instead. Widgets stay dry, and everything rests while a window covers the desktop.
- **Colours follow the wallpaper.** Buttons, marks and the glass of the widgets, the dock and the notch take theirs from the main colour of the picture. This can be turned off.
- **Changes by itself**, like the lock screen: every hour, every day, with the daylight, or each time you unlock or start the laptop. Every picture gets its turn before one comes back, you can leave some out, and no two modes show the same one.
- **Never slows the start.** The next start's picture is chosen and prepared ahead, and the change on unlocking happens while the screen is still locked.

### Matchday

- From twelve hours before Manchester United play, the desktop becomes Old Trafford with red glass, and a scoreboard counts down to kick-off. During the match it shows the score and the minute, and afterwards the result.
- A goal or a win fills the screen for five seconds, with paper falling in the club's colours.
- The cross on the board, or choosing another picture, brings the usual desktop back until the next match. It can be turned off.

### Your own photos

- Add them in Settings, for either mode. A photo comes and goes through a portal: a ring of sparks that opens in the old picture and grows until the new one fills the screen.
- Embers rise in front of them, and the colours follow the photo as they do for any other wallpaper.

---

## Data Source

| Source | Type | API Key? | What It Provides |
|--------|------|----------|-------------------|
| [Open-Meteo Air Quality](https://open-meteo.com/en/docs/air-quality-api) | REST (JSON) | No | Modelled pollutant levels, shown on the Indian or US air quality scale |
| [Open-Meteo Forecast](https://open-meteo.com/en/docs) | REST (JSON) | No | Weather for the place you choose |
| Your calendar's iCal link | iCalendar feed | No | Your events, read only |
| [LRCLIB](https://lrclib.net/docs) | REST (JSON) | No | Timed words of the song that is playing, only when turned on |
| [ESPN](https://www.espn.com/soccer/team/_/id/360) | REST (JSON) | No | Manchester United's matches, scores and place in the table. The service is public but not documented |
| [When is the next MCU film?](https://www.whenisthenextmcufilm.com/api) | REST (JSON) | No | Marvel films and new shows since May 2023, with dates and posters from TMDB |
| [TVmaze](https://www.tvmaze.com/api) | REST (JSON) | No | The next episode of four Marvel shows that return for more seasons, used under CC BY-SA |
| Windows | Local | No | Installed apps, recent files, battery, memory and the current track |
| Claude Code | Local files | No | The state, name and folder of each session |
| [Unsplash](https://unsplash.com/license) | Bundled photos | No | 37 wallpapers, credited in [PHOTO-CREDITS.txt](src/page/PHOTO-CREDITS.txt) |

---

## Tech Stack

| Layer | Technology | Details |
|-------|-----------|---------|
| **Host** | C#, .NET Framework 4 | One program, compiled with the compiler included in Windows |
| **Page** | WebView2, vanilla JavaScript, CSS | No framework |
| **Base** | BetterTab | Its new tab page, changed by a script instead of edited by hand |

---

## Prerequisites

- **Windows 11, 64-bit**, with the WebView2 runtime (already part of Windows 11)
- **Node.js 20+**, only if you want to change the page

---

## Quick Start

```powershell
git clone https://github.com/HalcyonVector/Desk.git
cd Desk
powershell -ExecutionPolicy Bypass -File build.ps1
.\app\Desk.exe
```

To change the page, edit `src/page` or `tools/patch.mjs`, regenerate `page/` from BetterTab, then build again:

```powershell
git clone https://github.com/rahul-codes-insta/better-tab ..\better-tab
git -C ..\better-tab checkout 1d361968599aec90b6241ccbe61409eccb7eb6bc
node tools/patch.mjs ..\better-tab page src/page
```

---

## Project Structure

```
Desk/
  build.ps1        builds app/Desk.exe
  lib/             WebView2 libraries
  src/
    Program.cs, Switch.cs  starting Desk, and the tray icon that turns it on and off
    Desk.cs, DeskPage.cs  the desktop window, and the page it shows
    Apps.cs        installed apps and their icons
    Outside.cs     fetching public pages for the widgets
    Cover.cs, Autostart.cs, Native.cs  small helpers
    DeskPoster.cs    the picture behind the page, and the one prepared for the next start
    FirstPicture.cs  the wallpaper drawn first at sign-in, while the rest loads
    WindowsWallpaper.cs  the option that matches the Windows wallpaper
    Life/          the moving part of the wallpaper: rain, snow, fog, lights and the rest
    Laptop.cs      laptop readings, current track and recent files
    Pictures.cs    the folder window, and pictures shrunk to the widget's size
    Folders/       the glass folder: the newest files of a folder, and glass icons on real Windows folders
    PictureDates.cs  when each picture was taken, for On this day
    TimetableReader.cs  the words and cells in a picture of a timetable
    LaptopControls.cs  volume, brightness, Wi-Fi, Bluetooth, lock and sleep
    Sound.cs       the volume, and switching between speakers and headphones
    AppSounds.cs   how loud each app is
    Recording/     recording the screen and the laptop's sound, in a program of its own
    ProgramFinder.cs  the app behind a sound, with its name
    Reminders.cs, ReminderCard.cs  when a reminder is due, and the card that shows it
    Alerts/        when the battery, internet, storage or an update is worth telling
    Inbox.cs       to-dos and spending left by another program on the laptop
    Spring.cs      the springy movement the dock and the notch share
    Notch/         the notch: its movement, drawing, what it knows, and a page for each tab
    Dock/          the dock: open windows, drawing, menus and hiding the Windows taskbar
    Switcher/      Alt+Tab and Windows+Tab: the keys, the layout and the live pictures
    Panels/        Start, quick settings, hidden icons and notifications
    Shell/         receiving other programs' small icons, the Windows key and touchpad taps
    page/          Desk's own widgets, calendar, styles and photos
    Tint.cs        the colour taken from the wallpaper, for the dock and the notch
  tools/patch.mjs  turns BetterTab into Desk's page
  page/            the generated page
  tests/           automatic checks of the matchday, moving wallpaper, glass folder and Marvel countdown rules
```

---

## Architecture

`Desk.exe` places a window inside Progman, the window Windows brings forward for Show desktop. Its first step is a plain picture window on its own thread, which needs neither the window library nor the browser. WebView2 draws the page in it. The program serves the page's files itself, fetches outside data on the page's behalf, and passes messages for anything a page cannot do alone, such as starting a program. Web links open in your normal browser.

Start and the other panels share one hidden window with its own small page, which reads the calendar from the desktop page. Programs send their small icons to whichever window Windows treats as its tray, so while the dock is on Desk receives them and passes each one on to Explorer. The Windows key is noticed with a keyboard hook that looks only for that key, A and N, and keeps nothing. A tap with three or four fingers on the touchpad opens Windows' own search or notifications without any key, so Desk notices those windows, closes them before they are seen and opens its Start or notifications. The tray and the key each run on a thread of their own, so a busy Desk never holds up another program, and the hook is renewed every few seconds because Windows silently drops one that once answered too late.

The dock is a separate window that the program draws itself, so it is there before the page has loaded. The page keeps the list of apps and hands it over with their icons. While the dock is on, the Windows taskbar is hidden, not removed, and its own setting is written down. A second, idle copy of the program waits for the first one to end, and brings the taskbar back if Desk ever crashes.

The notch is drawn the same way, with no page behind it, so it is there before the browser has started. It keeps the last plan the page sent, and asks Windows for the current track a few seconds later. Its size follows a spring, worked out in steps of 1/240 of a second, so it moves the same at any refresh rate. The picture behind the tabs is prepared once for each wallpaper and cover, darkened enough for white words to stay readable on it. Sound levels are read only while a tab that shows them is open. What was copied is kept in memory, is gone when Desk closes, and never includes what a password manager marks as private.

A recording runs as a second copy of the program. The pictures stay on the graphics chip until they are coded, sound that is missing while the laptop is quiet is filled with silence so the two stay together, and the recorder ends by itself if Desk does. Claude's state comes from the files Claude Code writes for each session: Desk reads only what was added since the last look, and keeps the kind of the last line, the session's name and its folder. A Discord call is noticed because Windows notes which apps are using the microphone. None of the three needs an account, a key or a change in the other program.

The moving part of the wallpaper is a clear window above the page that clicks pass through. The page picks what should move, finds the lights in the picture and says where the widgets are, and those places are cut out of the window. Each drop or light has a formula that Windows' compositor works out from one shared clock, which Desk turns only as often as the scene needs. While a window covers the desktop the clock stands still.

Settings and events are stored in `%LOCALAPPDATA%\Desk`.

Another program on the laptop can add to-dos, purchases and dates, tick off a to-do or mark a class by leaving a small file in the `inbox` folder there, named `<id>.json`, where the id is 8 to 40 small letters, digits or dashes. Desk looks twice a second, carries it out, and leaves `<id>.answer` beside it. A file left while Desk is closed waits for the next start, and the same id is never carried out twice.

| `kind`  | Also needs                                        | What Desk does                              |
| ------- | ------------------------------------------------- | ------------------------------------------- |
| `todo`  | `text`                                            | Adds it to the first To-do widget           |
| `spend` | `text`, such as `120 lunch`, and `made`, the time in milliseconds | Adds it to Spending, under that day |
| `tick` | `text`, the to-do as it is written | Ticks it off, on the list of both modes |
| `mark` | `classes`, each with `name`, `from` and `date`, and `went`: `true`, `false` or `null` | Answers "Did you go?", or cancels the class when `went` is `null` |
| `countdown` | `text` and `date`, such as `2027-01-14` | Adds it to the Countdown widget, or to the calendar when there is none |
| `undo`  | `of`, the id of an earlier one                    | Takes that one back                    |

---

## Validation

`npm test` checks the matchday and moving wallpaper rules. It covers the countdown, which goals are celebrated, which weather gives which scene, and finding lights in a picture. Everything else was checked in the running program with scripted clicks, typing and wheel scrolling:

- Seven repeating-event rules and nine ways of typing an event against expected results
- Seventy-eight typed phrases for sums, timers, reminders, spending and ordinary searches, eighteen more for amounts and dates, and seventy-six for class changes, class folders and laptop controls, plus one hundred and fifty checks for questions
- Moving between two towns with set coordinates, including a third city, a refused location and a choice made by hand
- Nine reminder timing rules, and a reminder shown within three seconds of its due time with the page unloaded
- Nine Indian air quality values and nine work-hours cases against expected results
- The panels with the keyboard and real clicks: opening, closing and switching between them, searching and starting an app, using the dock while Start is open, unpinning, jumping to a letter and changing the volume
- The dock with real clicks: opening, switching, choosing and closing windows from their pictures, minimizing, reordering, keeping and removing apps, with normal, maximized and full-screen windows. The program was also ended by force, once with an immediate restart, to see that the Windows taskbar came back or stayed hidden as it should
- The notch with real clicks: opening and closing, pausing, skipping and moving within a track, starting and stopping a timer, a reminder, and a full-screen window. Moving between its tabs, changing one app's volume with the wheel, dropping a file on it over a maximized window and dragging it out again, and copying an older text again. Rules for a full shelf, deleted files and private clipboard contents. Five rules for what counts as coming up
- Scrolling, start time, memory and processor use, as reported in Findings
- The match reader against real answers for 31 played and 23 coming matches, and made-up cases for a goal, a goal taken back, full time and Desk starting during a match
- Matchday with a made-up match, before kick-off, during it and after a goal, and the hours in which it is shown
- The moving wallpapers from photos of the real desktop, with processor and graphics use measured with and without them
- The card shuffle as a film of its frames, and with animations turned off
- Each new wallpaper by eye, with the clock and widgets in place

---

## Honest Limitations

- A timetable picture is read by the text reader built into Windows, on the laptop. On seven made-up layouts it read six fully, but only 8 of 12 classes from a crooked, blurry photo, so the list always needs a look before saving. The picture has to show both the days and the hours.
- Calendar pictures work when each date is written beside its name. A month grid with coloured days cannot be read. Three made-up lists were read fully.
- Attendance counts each class as one, however long it is, and a class left unanswered for a week counts for nothing.
- Going to sleep from the search bar has not been tried yet.
- Timings and memory come from one laptop and will differ on others.
- Matchday has not been through a real match yet. It needs the notch to be on, because that is what follows the matches, and scores can arrive a minute or so late.
- Rain and snow use more of the graphics chip than the other scenes, so on battery it can be worth turning Moving wallpaper off.
- It relies on how Windows arranges its desktop window, which an update could change.
- Night light, aeroplane mode, the hotspot, pairing a new Bluetooth device and Wi-Fi networks that need an account open Windows' own settings.
- Bluetooth devices without sound, such as keyboards and phones, can't be connected from the list. They connect by themselves.
- The list of Wi-Fi networks needs location to be on in Windows. Switching the sound output uses a function Windows doesn't document, so an update could break it. It was tested with one output connected.
- Clicking a notification opens its app, not the exact message. Reading notifications has not been tested with real ones, because they were turned off on the laptop it was built on.
- Apps pinned in Windows' Start are copied once. After that Desk keeps its own list.
- The dock cannot be reached with the keyboard, and shows no unread counts. An app that wants attention gets an amber mark.
- The notch cannot be reached with the keyboard. Its shelf takes files and folders, but not pictures dragged straight from a web page.
- A recording has the laptop's sound but not the microphone, and covers the main screen only.
- The Discord tab can't tell which channel a call is in or who is talking: Discord gives that only to apps it has approved. Muting yourself there turns off the microphone for every app, and Discord's own mute button doesn't show it.
- Claude waiting for permission to run something looks the same as Claude working, so only its questions and plans count as waiting. The files it is read from have no promised format, so an update could break it.
- Words of songs come from LRCLIB, which is told the song and artist while they are turned on. Not every song has them.
- Marvel dates are the first day in any country, so a film can open later in India, and they move often. New seasons are followed for four shows only, chosen by hand.
- Match data comes from a service ESPN doesn't document, so it could change or stop. Live scores are asked for every 45 seconds, and had not been seen during a real match when this was written. The headphone message was tested with rules, not yet with every kind of headphones.
- One screen only; a second monitor keeps the normal desktop.
- Wallpaper cut-outs are made by colour and brightness, so fine branches can look slightly rough.
- Google has no official way to read a shared album, so that part reads the public album page and could stop working if Google changes it. Long albums may show only their first few hundred pictures.
- Folder pictures can be JPEG, PNG or BMP. HEIC, WebP and online-only OneDrive files are skipped.
- On this day needs a date saved by the camera or written in the file name, so pictures without either are never picked, and shared albums are not included. The first look through a large folder takes a while: 2,500 pictures took 24 seconds, and 0.1 seconds after that.
- The glass folder looks again once a minute, shows only the top level of its folder, and gives online-only OneDrive files a plain sheet without a picture.
- A glass icon in File Explorer is a still picture: it does not open when pointed at, and its colour comes from the files or the folder's name rather than the wallpaper. It is set in the folder's hidden desktop.ini, which OneDrive may sync. For Downloads, Documents, Pictures, Music and Videos, the sidebar's icon is also set in your user registry, and turning them back removes it. Desktop turns to glass in folder views, but the sidebar keeps Windows' own icon for it. Any other folder pinned there before it turned to glass stays yellow there until it is unpinned and pinned again, because Windows keeps an old copy with the pin. In a code project it is added to .git/info/exclude, which stays on the laptop, so Git doesn't list it. Turn the switch off before removing Desk, or those folders are left without their icon.
- Finding which town the laptop is in needs Windows location to be on, and a stay more than 120 km from both leaves the last one showing.
- The search bar understands short English phrases. A search that looks like a purchase, such as a bus number, is added as one unless you press Shift+Enter, and can be undone.
- Spending is kept only on this laptop, is typed in by hand and has no backup.
- The air advice on the morning card is a short summary of the scale's bands from a weather model, not medical advice.
- Reminders need Desk to be on, and wait while you are presenting or in a full-screen game.
- The timing of alerts was tested with made-up readings, not by draining the battery or cutting the connection. A game that takes the whole screen for itself can still cover the card, so only the sound is certain there. A battery that is set to stop charging early never counts as full.
- A calendar link gives read access to anyone who has it. Desk keeps it on the laptop, but does not encrypt it.

---

## Suggested Future Features

- Choosing which picture shows at each time of day
- A keyboard shortcut that brings Desk up from any app

---

## Author

**Sagnik**

GitHub: [@HalcyonVector](https://github.com/HalcyonVector)

---

## License

MIT License. See [LICENSE](LICENSE). BetterTab is also MIT licensed, copyright Rahul Codes: see [its license](page/BETTERTAB-LICENSE.txt). The WebView2 libraries have [their own license](lib/WebView2-LICENSE.txt), and the Unsplash photos are covered by the Unsplash license.
