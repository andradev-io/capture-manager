# Privacy policy

Capture Manager runs on your computer. This page lists everything the program sends to another system, and when.

## In short

- No accounts, no telemetry, no analytics, no crash upload. A crash is written to the log file on your machine and nowhere else.
- The only thing the released program does on the network by itself is the update check (below).
- Everything else is either local to your machine or starts only when you press a button.

## Update check

After it starts, the installed app asks GitHub (the releases of this repository) whether a newer version exists, and downloads it if there is one. GitHub sees your IP address and the request itself, as with any download from GitHub. The update is applied when you close the app.

The app has a switch in Settings, "Check for updates automatically". Turn it off and the app does not contact GitHub for updates. (v2.0.0, an earlier release that is no longer published, had no such switch.) GitHub's privacy statement: https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement

## Web viewer

The web page the app serves (`http://127.0.0.1:47800/`, or the next free port) listens on the loopback address only. The picture goes to a browser on the same machine and nowhere else.

## Invite (share by link)

Invite is in the release candidate v1.0.0-rc1 (a pre-release); it is not in a stable release yet. This section describes the code as it is in the repository.

Nothing is contacted, and nothing listens, until you press Invite. Then:

- **Hand-shake service** (`https://cm.wk.andradev.io`, a Cloudflare Worker run by the project owner). It sees the share code, the connection set-up data of both sides (which includes IP addresses), and each viewer's typed name only in sealed form: the key is in the part of the link after `#`, which is never sent to the service. It stores nothing after the share ends and writes no logs. It never sees the picture.
- **STUN server** (`stun.cloudflare.com`). The app and the viewer's browser ask it for their public IP address, so the server sees it.
- **Direct connection.** The picture goes straight from your computer to each approved viewer. Each side learns the other's public IP address.
- The service is hosted on Cloudflare, which as the network provider handles the requests. Cloudflare's privacy policy: https://www.cloudflare.com/privacypolicy/
- A machine administrator can remove the feature with a policy setting.

Stopping the share ends all viewers and the link.

## Log file

The log stays on your machine (Settings > About > Open logs folder). It records program names and window handles, never window titles. Invite lines in it never contain the link, the code, names, connection data or IP addresses.

## Issue reports

The "report a problem" button opens a pre-filled GitHub issue with the app version and your Windows version. The text travels in the web address that opens in your browser, so GitHub receives it when the page loads; the issue exists only if you submit it.

## Third parties

- GitHub: update check and issue reports.
- Cloudflare: Invite hand-shake service and STUN server.

## Contact

Open an issue at https://github.com/andradev-io/capture-manager/issues.
