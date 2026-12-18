<div align="center">

<a href="https://buymeacoffee.com/andradev.io"><img src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-ffdd00?style=for-the-badge&logo=buymeacoffee&logoColor=black" alt="Buy Me a Coffee"></a>

If you support my work and want to keep me motivated to continue developing useful open source tools, consider [buying me a coffee](https://buymeacoffee.com/andradev.io) and also leave a GitHub star. ⭐

</div>

# Capture Manager

**English** | [Português](README.pt-BR.md)

Share one window instead of your whole screen, and still switch between apps.

You pick the windows you are willing to show. Capture Manager displays, inside its own window, only the picked window that currently has focus. In Teams, Meet, OBS or any other tool you share the Capture Manager window: whatever you did not pick never reaches your viewers.

![Two picked windows follow the focus; a window that was not picked shows nothing](docs/images/focus.en.gif)

By [andradev.io](https://andradev.io/). Windows only.

## Features

- **Pick windows** from a list with live thumbnails; change the selection at any time.
- **Follows your focus**: the shown window switches as you switch apps. When you focus something you did not pick, viewers see a message, the last picked window, or one fixed window (your choice).
- **Pause** (button, tray menu or a global hotkey, `Ctrl+Alt+P` by default): hides everything at once until you resume.
- **Profiles**: save a set of windows as rules (program + title) and bring it back later. A program you restart is picked up again by itself.
- **Web viewer**: the shown window is also streamed to a page at `http://127.0.0.1:47800/` on the same computer, so you can share a browser tab instead of the app window.
- **Runs in the tray**: closing the window keeps capture and the web viewer going. Optional start with Windows.
- **Clean view** (`Ctrl+H`): hides the app's own bars so viewers see only the captured window.
- Custom title for the window in the share picker, optional move to its own virtual desktop.
- Updates itself when installed with the setup program.

## Requirements

- Windows 10 version 2004 or later, 64-bit. Windows 11 24H2 or later captures at the display's full refresh rate.
- Nothing else to install: the app ships with its own .NET runtime.
- Web viewer: a recent Chrome or Edge.

## Install

Download `andradev-io.capture-manager-win-Setup.exe` from the [latest release](https://github.com/andradev-io/capture-manager/releases/latest) (v1.0.0 is the first stable release) and run it. It installs for the current user, without administrator rights, and updates itself to later stable releases. The installer is code-signed (publisher shown by Windows: the certificate holder's name, issued by Certum). The certificate is new, so the browser or Windows SmartScreen may still say the file "isn't commonly downloaded" for a while; that is about download reputation, not about the signature.

`andradev-io.capture-manager-win-Portable.zip` in the same release runs without installing.

With Chocolatey: `choco install capture-manager`. The package was approved in the Chocolatey community repository on 2026-12-15.

The winget package (`andradev-io.capture-manager`) was submitted on 2026-12-14 and waits for review; `winget install andradev-io.capture-manager` works only after it is accepted.

### Code signing policy

Releases are code-signed since v1.0.0 (2026-12-14), with a Certum Open Source Code Signing certificate valid until 2027-12-09. The pre-release v1.0.0-rc3 is signed too; v1.0.0-rc1 is not. The policy is in [CODE_SIGNING.md](CODE_SIGNING.md); what the program sends to other systems is in [PRIVACY.md](PRIVACY.md).

## Use

1. Start Capture Manager and choose **Windows** to pick what you want to expose.
2. In your meeting or streaming tool, share the window named **Captured Window** (the name can be changed in Settings).
3. Work as usual. The picked window you focus is what viewers see.

### Pause

Press `Ctrl+Alt+P` from any program (or use the pause button or the tray menu) to hide everything at once. Nothing is shown while paused, whatever you focus. Press it again to resume. The hotkey can be changed in Settings > General.

![Ctrl+Alt+P pauses sharing and resumes it](docs/images/pause.en.gif)

### OBS

Add a **Window Capture** source, select the Capture Manager window, and set **Capture Method** to **Windows Graphics Capture** (Windows 10 1903 and up). With the other methods OBS shows an empty window.

### Web viewer

Open `http://127.0.0.1:47800/` in Chrome or Edge (use `127.0.0.1`, not `localhost`) and share that tab. If that port cannot be opened on your computer, the app uses another one and shows the address in its status bar and in Settings > Web viewer. **Output only** leaves just the picture in the tab. The address answers on this computer only.

![The web viewer page follows the focused picked window](docs/images/web.en.gif)

### Invite (preview)

A preview, still being built and tested; included since v1.0.0. Press **Invite** to get a link; people who open it type a name and ask to join, and you **Allow** or **Deny** each one in the app. Approved viewers see in their browser what the app shows (blank while paused), sent directly from your computer to theirs, encrypted (WebRTC). Nothing listens or connects until you press Invite, and **Stop sharing** ends every viewer and the link.

- A direct connection means you and each approved viewer see each other's public IP address.
- It needs a small hand-shake service that passes the connection set-up between the app and the browser (never the picture). That service runs at `cm.wk.andradev.io` (source in `src/Remote/invite-worker`); so far it has been tried with one real share.
- Administrators can remove the feature: registry `HKLM\SOFTWARE\Policies\andradev-io\capture-manager`, DWORD `DisableInvite` = `1`.
- **Licence notice.** Invite uses the SIPSorcery library. Its licence is BSD-3-Clause plus an additional use restriction that the rest of Capture Manager does not have. The restriction applies to anyone who uses or redistributes a build that contains Invite. Section 2 of its licence says:

  > This software **must not be used** to further the apartheid policies of the state of Israel. Use, modification, or distribution **inside** Israel and the Occupied Territories is not permitted until the demands of the Boycott, Divestment and Sanctions (BDS) movement have been met:
  >
  > * Israel has ended the occupation and colonization of all Arab lands occupied in 1967 and dismantled the Wall;
  > * Arab-Palestinian citizens of Israel have been granted full equality; and
  > * Palestinian refugees have obtained the right to return to their homes and properties as stipulated in UN Resolution 194.

  The full licence text, including the terms for all other regions, is in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Privacy

- Only windows you picked are ever captured, and only while they have focus (or while you chose to keep one visible).
- The web viewer listens on the loopback address; nothing is sent to another machine.
- The installed app checks GitHub for updates after it starts. Settings > "Check for updates automatically" turns this off. Full list of what is sent, and when: [PRIVACY.md](PRIVACY.md).
- The log file (Settings > About > Open logs folder) records program names and window handles, never window titles.

## Problems

Settings > About > **Report an issue** opens a GitHub issue pre-filled with your app and Windows version. Attach the log if it helps.

## Build from source

Needs the .NET 10 SDK and Node 22 (the build compiles the web viewer).

```bash
dotnet build src/CaptureManager.sln
dotnet test  src/CaptureManager.sln
dotnet run --project src/Presentation/CaptureManager.App
```

`-p:SkipWebBuild=true` builds without Node; the desktop app works, the web viewer page is then not served.

Suggestions and pull requests are welcome.

The animations above are recorded with `.claude/scripts/demo-recorder` from demo windows with made-up content.

## Support

Capture Manager is free and open source. If it helps you, you can [buy me a coffee](https://buymeacoffee.com/andradev.io).

## License

[MIT](LICENSE)
