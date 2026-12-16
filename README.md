# QuickUpload

> **Early software. Read this first.**
>
> QuickUpload works by taking over the normal Windows file-open dialog. It hides that dialog and shows its own window with your recent files instead. Two things follow from that, and you should know both before you run it:
>
> - **It can cancel a dialog you already had open.** If you click away from the QuickUpload window, or another app steals focus, the file dialog that app opened can close. The upload you were in the middle of is gone and you start again. This is the roughest part of this version.
> - **It only covers the classic Windows file dialog.** Chrome, Edge, Firefox, Discord, WhatsApp, Telegram, Slack and most desktop apps use it. Apps with their own custom file picker are not covered, and you get their normal dialog instead.
>
> This is version 0.1.0. It has been tested by one person on one machine. Expect rough edges, and please open an issue if it misbehaves on yours.

## What it does

You know how Opera GX pops up a little strip of your recent files when a website asks you to upload something? This is that, for every app on Windows.

You click "upload" in a browser or a chat app, and instead of the file explorer dropping on you, a small window appears near your cursor with your newest files as thumbnails. Click one and it is attached. Press `B` any time to get the real Windows dialog back.

It picks up new files from the folders you tell it to watch (screenshots, downloads and desktop by default), and it puts the screenshot on your clipboard at the front of the list, so a `Win + Shift + S` capture is one click away.

## What it needs

- Windows 10 or 11, 64-bit.
- Nothing else. The release zip is self-contained, so you do not need to install .NET or anything else. Unzip it anywhere and run `QuickUpload.exe`.
- No admin rights. No installer. No service.

## Using it

1. Unzip the release anywhere you like, for example `C:\Tools\QuickUpload`.
2. Run `QuickUpload.exe`. A tray icon appears and it starts watching for file dialogs.
3. Open a file dialog in any app. The QuickUpload window appears.
4. Click a file, or press `1` to `9`. `Ctrl + Click` selects several. `/` searches by name. `Esc` cancels.
5. Right-click the tray icon for settings, to pause it, or to open the recent files window on its own.

Settings cover the folders to watch, how many files to show, the grid, the theme and accent colour, the popup position, sounds, and start with Windows.

## What it does not do

- **No network access.** There is no HTTP client, no socket, no update check, no analytics, no telemetry. The source has no URLs and no endpoints of any kind. You can check that yourself in the code.
- **No admin rights.** The exe requests the normal user level and nothing more.
- **No DLL injection, no in-process hooks.** It watches Windows window events from outside the other app and drives the standard dialog with ordinary window messages.
- **No access to passwords, browser data, cookies or history.** It reads window titles and window classes, and it checks whether your clipboard holds an image. It does not read clipboard text.
- **Nothing written outside your own user folders.** Settings and three small sound files go to `%APPDATA%\QuickUpload`. Clipboard screenshots are written to your temp folder and cleaned up after a day. If you turn on start with Windows, one value is added under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Known limits

- Custom file pickers (Electron apps, some installers) are not intercepted.
- Localised Windows builds where the confirm button is not labelled "Open" are deliberately left alone rather than guessed at.
- Multi-select is best effort: it types the quoted paths into the dialog, and not every app accepts more than one.
- If an app rejects the file it is given, the real dialog is handed back with the path filled in, so you can pick something else.

## Build from source

Requires the .NET 10 SDK.

```powershell
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

The app targets `net10.0-windows` and uses WPF and WinForms, both of which ship with the .NET SDK.

## Licence

MIT. See [LICENSE](LICENSE).
