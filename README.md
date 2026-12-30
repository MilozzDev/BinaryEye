Binary Eye Studio

Interactive live wallpaper for Windows 11 featuring a procedural binary eye (up to 165 Hz / 240 Hz), an offline Iris Scanner, multi-monitor support, and Windows 11 taskbar customization.

Download

Get the latest release from the Releases page:

Download BinaryEye-v17.7-win-x64.zip.

Extract both files (BinaryEyeWallpaper.exe and BinaryEye.TaskbarTap.dll) into a folder of your choice.

Run BinaryEyeWallpaper.exe.

Windows SmartScreen & Security

Because the release binaries are not signed with a paid EV code-signing certificate, Windows SmartScreen may warn you on first launch. Click More info -> Run anyway, or build from source using build_local.bat.

SHA-256 checksums are listed on the release page.

Antivirus scanners can occasionally report heuristic false positives on unsigned .exe files; if you do not trust prebuilt binaries, inspect the source code and compile locally.

Features

High-refresh eye engine: procedural binary / HEX / ASCII / custom text eye with smooth gaze tracking, natural blinking, eye reflexes, OLED brightness control, and adaptive idle FPS.

Iris Scanner (offline): load your own eye photo, remove glare/eyelashes, adjust pupil/iris circles, and save up to 12 scans locally. No images are ever uploaded.

Multi-monitor support: automatic detection for 1, 2, 3, 4+ displays with synchronized gaze mode (Pair of Eyes).

Windows 11 taskbar customization: built-in BinaryEye.TaskbarTap.dll (XAML Diagnostics API) for clear/transparent taskbar modes, hover animations, and optional full taskbar hide with automatic restore on exit.

Anti-Cheat Safe: no game memory reading, no GetAsyncKeyState, and no low-level keyboard/mouse hooks. Automatically pauses rendering on occluded monitors during fullscreen games.

Languages: English, Polski, Español, Português (BR), Русский, 简体中文.

Build from source

Requirements: Windows 11 (x64) with .NET Framework 4.8 and Visual Studio Build Tools (MSVC C++).

Run build_local.bat to compile dist\BinaryEyeWallpaper.exe and dist\BinaryEye.TaskbarTap.dll.

Uninstall

Open Binary Eye Studio (or right-click the tray icon) and choose Uninstall completely. This restores desktop icons and the default Windows 11 taskbar, removes autostart entries, and deletes local settings/cache in %LocalAppData%\BinaryEyeWallpaper.

Author

Created by M!lozz.
