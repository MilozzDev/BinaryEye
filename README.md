Binary Eye Studio

Interactive live wallpaper for Windows 11 featuring a procedural binary eye (up to 165 Hz / 240 Hz), an offline Iris Scanner, multi-monitor support, and Windows 11 taskbar customization.

Download

Get the latest release from the Releases page:

Download BinaryEye-v17.7-win-x64.zip.

Extract both files (BinaryEyeWallpaper.exe and BinaryEye.TaskbarTap.dll) into a folder of your choice.

Run BinaryEyeWallpaper.exe.

Security, SmartScreen & Privacy

Because this is a free, independent project without a paid EV code-signing certificate, Windows SmartScreen may show an "Unknown publisher" prompt on first launch. Click More info → Run anyway, or build from source using build_local.bat.

Open source & reproducible: Every line of code is in this repository. If you don't trust prebuilt binaries, inspect the source and compile locally.

Verify your download: SHA-256 checksums are included on each release page. You can verify the hash in PowerShell with Get-FileHash .\BinaryEyeWallpaper.exe.

How taskbar customization works: BinaryEye.TaskbarTap.dll uses the official Windows XAML Diagnostics API (InitializeXamlDiagnosticsEx, the same method used by TranslucentTB) solely on explorer.exe to adjust taskbar opacity and hover animations. All defaults are cleanly restored on exit.

Anti-Cheat Safe: No game memory reading, no GetAsyncKeyState, and no low-level keyboard/mouse hooks. Rendering pauses automatically on occluded monitors during fullscreen games.

Privacy: No telemetry, no analytics, and no account required. All Iris Scanner images are processed 100% locally. The only network request is a single optional check to the GitHub API (releases/latest) to see if a newer version is available.

Features

High-refresh eye engine: Procedural binary / HEX / ASCII / custom text eye with smooth gaze tracking, natural blinking, eye reflexes, OLED brightness control, and adaptive idle FPS.

Iris Scanner (offline): Load your own eye photo, remove glare/eyelashes, adjust pupil/iris circles, and save up to 12 scans locally.

Multi-monitor support: Automatic detection for 1, 2, 3, 4+ displays with synchronized gaze mode (Pair of Eyes).

Windows 11 taskbar customization: Clear/transparent taskbar modes, hover animations, and optional full taskbar hide with automatic restore on exit.

Languages: English, Polski, Español, Português (BR), Русский, 简体中文.

Build from source

Requirements: Windows 11 (x64) with .NET Framework 4.8 and Visual Studio Build Tools (MSVC C++).

Run build_local.bat to compile dist\BinaryEyeWallpaper.exe and dist\BinaryEye.TaskbarTap.dll.

Uninstall

Open Binary Eye Studio (or right-click the tray icon) and choose Uninstall completely. This restores desktop icons and the default Windows 11 taskbar, removes autostart entries, and deletes local settings/cache in %LocalAppData%\BinaryEyeWallpaper.

Author

Created by M!lozz.
