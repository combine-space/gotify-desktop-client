# Gotify Windows Client

Small native Windows client (C#, WPF) that receives notifications from a [Gotify](https://gotify.net) server.

> Originally forked from [Linkatplug/Gotify-Windows-Basic-Client](https://github.com/Linkatplug/Gotify-Windows-Basic-Client), now maintained as an independent project.

![Gotify Client showing a list of notifications](assets/screenshot.png)

## Features

- Real-time messages over WebSocket, with automatic reconnect
- Windows notifications with optional sound
- Markdown rendering, including code blocks
- App icons, or a priority indicator if an app has none
- Runs in the system tray and can start with Windows

## Installation

Requires Windows 10/11 (x64). No .NET installation needed.

1. Download the latest `GotifyClient-vX.Y.Z-win-x64.zip` from the [Releases page](https://github.com/combine-space/gotify-desktop-client/releases)
2. Extract the whole zip into a folder and keep the DLLs next to the exe
3. Run `GotifyClient.exe`

## Setup

1. In the Gotify web UI, open **Clients**, create a client and copy its token. An application token does not work, it can only send messages.
2. In the app, open **Connection settings** in the options menu (gear icon), enter the server URL (e.g. `https://gotify.example.com`) and the client token, then click **Connect**.

The settings are saved to `%APPDATA%\GotifyClient\config.json`. The token is encrypted with Windows DPAPI, so only your Windows user on this PC can read it.

## Good to know

- With **Minimize to tray** enabled (default), closing the window keeps the app running. Use **Quit** in the options or tray menu to exit.
- **Start with Windows** in the options menu starts the app minimized at logon. After moving the app to another folder, enable it again.
- **Clear all** only clears the list in the app, the messages stay on the server.
- After a dropped connection the app retries after 3, 6, 12 and 30 seconds, then every 60 seconds. After standby it reconnects right away.
- Self-signed server certificates only work if Windows trusts them.

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet build -c Release
dotnet test -c Release
```

For a self-contained build like the release:

```bash
dotnet publish GotifyClient.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Releases bundle the .NET runtime, so runtime security fixes arrive with a new release. They are listed in the [changelog](CHANGELOG.md).

## License

[MIT](LICENSE.txt). Unofficial client, not affiliated with the Gotify project.

The [Gotify logo](https://github.com/gotify/logo) is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) (c) gotify/logo contributors.
