# Barracuda Battery

Shows your headset's battery percentage in the Windows tray over the 2.4 GHz dongle.

Unofficial. Not affiliated with or endorsed by Razer. Use at your own risk.

![Illustration of the headset icon in the taskbar with its battery level tooltip](images/tray.png)

*Illustration of the tray icon and tooltip.*

## Supported devices

| Dongle USB ID | Name it reports | Status |
|---|---|---|
| `1532:0550` | Razer Barracuda X 2.4 | Tested on one unit |

Support is by dongle model: any dongle with this USB ID should work, though only one unit has been tried.
Other dongle models are not supported.

## Download

Get `BarracudaBattery.exe` from the
[latest release](https://github.com/venkateshwara-gopisetti/barracuda-battery/releases/latest).
Needs Windows 10 or 11; there is nothing else to install.

## Use

1. Run `BarracudaBattery.exe`. The icon appears while the dongle is plugged in.
2. To have it appear by itself from now on, right-click the icon and tick
   **Show automatically when dongle is plugged in**. The app then starts when you sign in and
   stays invisible until the dongle is there.

To remove it: untick that option, choose **Exit**, and delete the exe.

![The icon at full, normal, low, charging and headset off](images/icon-states.png)

Icon: a headset inside a ring that empties as the battery drains. Hover for the exact percentage.
The ring is green normally, blue while charging and red at 20% or below; a faded icon means the headset is off or not answering.

The exe is not code-signed, so Windows SmartScreen may warn the first time you run a downloaded copy.

## Build

Run `build.bat`. It uses the C# compiler included with Windows, runs the tests and puts the
programs in `dist`.

| Folder | Contents |
|---|---|
| `src` | the app |
| `tests` | parser and alert tests |
| `tools` | the probe used to work out the headset's messages |

## What it sends to the headset

Only read requests (connection, battery, charging), wrapped in the dongle's "remote mode" on/off.
It changes no headset settings.

## Credits

The report format was worked out with help from
[dbeilin/webzer](https://github.com/dbeilin/webzer) and
[TarikTopalovic/razer-barracuda-2.4-linux](https://github.com/TarikTopalovic/razer-barracuda-2.4-linux).
