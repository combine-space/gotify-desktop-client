# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-26

### Added

- Emoji are shown in color, except inside code blocks

### Changed

- New look: compact header with message count, dark title bar, slim scrollbar and dark checkboxes in the options menu
- Message cards show a colored strip for priority 4 and higher, as in the Gotify web UI. The exact priority and full date are in the tooltip of the time
- Messages from today show only the time, and the app name is hidden if it repeats the title
- "Clear all" is only visible when there are messages
- The about dialog matches the dark design and opens without a system sound

### Fixed

- Messages are only rendered as markdown if the sender marks them as such, plain text keeps its line breaks and `#` characters
- Options menu entries are readable on hover, and buttons react to the mouse
- A damaged settings file shows a clear message instead of a technical error
- Message text is left-aligned instead of justified
- Message cards no longer show a hand cursor, as they are not clickable

## [1.3.0] - 2026-12-26

### Added

- "Start with Windows" in the options menu, the app then starts minimized to the tray
- Starting the app again brings up the running window instead of opening a second one
- Reconnects right after the PC wakes up from standby

### Changed

- Connection settings moved into the options menu, which now opens from a single right-aligned gear button
- Settings moved to `%APPDATA%\GotifyClient\config.json`; an existing `gotify_config.json` is taken over and deleted on the first start. Going back to an older version requires entering the server URL and token again.

### Fixed

- Token field and text in the connection settings were cut off
- Blurry text throughout the window
- Settings no longer depend on the folder the app is started from
- A crash while saving can no longer damage the settings

### Security

- The client token is stored encrypted (Windows DPAPI) instead of in plain text
- The client token is sent as a header instead of in the WebSocket URL, which could end up in server or proxy logs

## [1.2.2] - 2026-12-26

### Fixed

- Messages longer than 4 KB were lost and caused a reconnect; messages up to 1 MB are now received completely
- A malformed message no longer drops the connection
- Connection errors no longer show the client token

### Security

- Bundled .NET runtime updated from 10.0.14 to 10.0.16, including the security fixes of the 10.0.15 and 10.0.16 servicing releases

## [1.2.1] - 2026-10-28

### Changed

- Header text corrected from "Notifications Center" to "Notification Center"

### Fixed

- About dialog showed a hardcoded "v1.0"; it now shows the actual app version

### Security

- Bundled .NET runtime updated from 10.0.8 to 10.0.14, including the security fixes of the 10.0.13 and 10.0.14 servicing releases

## [1.2.0] - 2026-09-11

### Added

- Message bodies render markdown (bold, links, inline code, fenced code blocks) instead of showing raw `**syntax**`
- Fenced code blocks get a dark-themed, read-only editor view matching the app
- Notification badge shows the app's own Gotify icon when available

### Changed

- Long messages are no longer truncated, cards grow to fit the full text
- Notification badge falls back to a centered priority glyph when no app icon is available

### Fixed

- Off-center exclamation mark in the notification badge
- Mouse-wheel scrolling was swallowed while hovering over a message body

## [1.1.0] - 2026-08-15

### Added

- Automatic WebSocket reconnect with backoff when the connection to Gotify drops
- App, taskbar and tray icon use the official Gotify logo (CC BY 4.0, unofficial client)

### Changed

- Settings icon redesigned as a vector graphic
- `build.bat` points to the current .NET 10 SDK download instead of a pinned old version

### Fixed

- Notification bell alignment
- Low-contrast options (...) menu icon

## [1.0.1] - 2026-05-08

### Changed

- UI strings, error messages and comments translated from French to English
- Target framework upgraded to .NET 10

### Removed

- Redundant `System.Text.Encodings.Web` dependency

## [1.0.0] - 2026-02-02

### Added

- Initial release: WebSocket connection to a Gotify server with real-time notifications
- Native Windows notifications, system tray icon with minimize-to-tray
- Received message list and automatic configuration persistence
- Dark theme, auto-connect on startup

### Fixed

- Message timestamps

[Unreleased]: https://github.com/combine-space/gotify-desktop-client/compare/v1.4.0...HEAD
[1.4.0]: https://github.com/combine-space/gotify-desktop-client/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/combine-space/gotify-desktop-client/compare/v1.2.2...v1.3.0
[1.2.2]: https://github.com/combine-space/gotify-desktop-client/compare/v1.2.1...v1.2.2
[1.2.1]: https://github.com/combine-space/gotify-desktop-client/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/combine-space/gotify-desktop-client/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/combine-space/gotify-desktop-client/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/combine-space/gotify-desktop-client/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/combine-space/gotify-desktop-client/releases/tag/v1.0.0
