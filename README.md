# Desk: A Live Home Screen for a Windows Laptop

Can a web page replace the Windows desktop without slowing the laptop down? Desk is an attempt to answer that by measuring it. It puts a clock, calendar, countdowns, class timetable, air quality and app dock where the desktop icons normally sit, stays there when you press Show desktop, and joins three kinds of data on one screen: live air quality, your own calendar and dates, and readings from the laptop itself. Every design choice that cost speed was timed, and the numbers are in Findings.

Built with C# (Windows Forms, WebView2) and vanilla JavaScript, adapted from [BetterTab](https://github.com/rahul-codes-insta/better-tab) by Rahul Codes.

> **What it's for:** seeing what today looks like the moment the laptop is on (next class, days to the exam, the air outside) and opening your apps from the same place, without a separate widget program for each.

![Work mode: a large clock behind a mountain peak, with a month calendar and today's events, habits, an exam countdown and a class timetable around it, and the app dock below](docs/screenshots/work.jpg)

![Choosing a wallpaper: Settings open beside a city skyline, showing the twelve built-in pictures and the option to add your own](docs/screenshots/wallpapers.jpg)

<sub>Events, classes and habits in the screenshots are sample data.</sub>

---

## Disclaimer

Desk is a personal project. Air quality figures are model estimates, not readings from a station near you, so check official sources before acting on them. It is not affiliated with Microsoft, Google or any app whose icon appears in the dock.

---

## Findings

Measured on one laptop (Windows 11, 1920x1080 at 125% scaling):

- **Frosted glass was the slowest thing on the screen.** Scrolling the widget chooser ran at 26 frames a second, with single steps freezing for up to 132 ms. Switching effects off one at a time showed that the live blur behind the window was the whole cause. With a solid tint the same scroll runs at 144 frames a second, and the worst frame is 7 ms.
- **Hidden work can freeze visible work.** The chooser also stalled for about 600 ms roughly a second after opening. It was drawing a placeholder icon for each of 249 installed apps, on a tab that was not open. Drawing only the icons in view removed the stall.
- **A web page as a desktop fits in about 155 MB.** That is the private working set of all seven processes with widgets on, using 0.33% of the processor over 15 seconds.
- **It is ready in 1.1 to 1.5 seconds** from starting the program to a drawn page. The same picture is painted by the program first, so there is no blank screen in between.
- **Repeating calendar events are easy to lose.** A calendar feed lists a weekly class once, with a rule. Reading only the listed dates hid every repeat after the first. The rules are now expanded, including skipped dates, moved dates and months too short for the 31st.
- **Two background scans at once broke each other.** Windows shares its app-list objects between threads, so opening the chooser twice quickly left the second list loading forever. The scans now take turns.

---

## Features

### Desktop

- Sits in the desktop layer, so Win+D and the Show desktop button both show it.
- Turns on and off from an icon beside the Windows clock, and can start when you sign in.
- **Chill and Work modes**, each with its own dock, widgets and wallpaper. Work hours can switch them for you.
- The dock opens installed programs and websites, and search finds both.

### Widgets

- Add widgets with the plus button on the app bar, or right-click the empty desktop. Each one can be turned on, moved and resized.
- Calendar, countdown, timetable, habits, air quality, sun and moon, year progress, now playing, laptop readings and recent files.

### Calendar

- Type an event in plain words, such as "Lab 2pm" or "Study 5-6:30pm".
- Shows events from a Google, Outlook or Apple calendar through its private iCal link, and dates from your countdowns.

### Apps

- Tiles for sites like WhatsApp, Netflix and Spotify open the installed app when there is one, and the website when there is not.

### Photos and places

- A photo widget that takes turns through any number of folders on the laptop, a shared Google Photos album, or both.
- Right-click the temperature, or a weather, air or sun widget, to change its location.

### Reminders

- A small card in the corner before each calendar event and class, 5 to 60 minutes ahead, and at 9 am for all-day events and countdown dates.
- Appears over other windows without taking the keyboard, even when Windows notifications are off. Clicking it opens the calendar.

### Wallpapers

- Twelve pictures, or your own. In most, the skyline is cut out so the clock sits behind it.
- Can follow the time of day, and avoids showing the same picture in both modes.

---

## Data Source

| Source | Type | API Key? | What It Provides |
|--------|------|----------|-------------------|
| [Open-Meteo Air Quality](https://open-meteo.com/en/docs/air-quality-api) | REST (JSON) | No | Modelled pollutant levels, shown on the Indian or US air quality scale |
| [Open-Meteo Forecast](https://open-meteo.com/en/docs) | REST (JSON) | No | Weather for the place you choose |
| Your calendar's iCal link | iCalendar feed | No | Your events, read only |
| Windows | Local | No | Installed apps, recent files, battery, memory and the current track |
| [Unsplash](https://unsplash.com/license) | Bundled photos | No | Eight wallpapers, credited in [PHOTO-CREDITS.txt](src/page/PHOTO-CREDITS.txt) |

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
    Desk.cs        the desktop window, tray icon, page host and app list
    Laptop.cs      laptop readings, current track and recent files
    Pictures.cs    the folder window, and pictures shrunk to the widget's size
    Reminders.cs, ReminderCard.cs  when a reminder is due, and the card that shows it
    page/          Desk's own widgets, calendar, styles and photos
  tools/patch.mjs  turns BetterTab into Desk's page
  page/            the generated page
```

---

## Architecture

`Desk.exe` places a window inside Progman, the window Windows brings forward for Show desktop. WebView2 draws the page in it. The program serves the page's files itself, fetches outside data on the page's behalf, and passes messages for anything a page cannot do alone, such as starting a program. Web links open in your normal browser. Settings and events are stored in `%LOCALAPPDATA%\Desk`.

---

## Validation

There is no automated test suite. Each change was checked in the running program with scripted clicks, typing and wheel scrolling:

- Seven repeating-event rules and nine ways of typing an event against expected results
- Nine reminder timing rules, and a reminder shown within three seconds of its due time with the page unloaded
- Nine Indian air quality values and nine work-hours cases against expected results
- Scrolling, start time, memory and processor use, as reported in Findings
- Each new wallpaper by eye, with the clock in place

---

## Honest Limitations

- Timings and memory come from one laptop and will differ on others.
- It relies on how Windows arranges its desktop window, which an update could change.
- One screen only; a second monitor keeps the normal desktop.
- Wallpaper cut-outs are made by colour and brightness, so fine branches can look slightly rough.
- Google has no official way to read a shared album, so that part reads the public album page and could stop working if Google changes it. Long albums may show only their first few hundred pictures.
- Folder pictures can be JPEG, PNG or BMP. HEIC, WebP and online-only OneDrive files are skipped.
- Reminders need Desk to be on, and wait while you are presenting or in a full-screen game.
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
