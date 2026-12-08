# Plan: share the shown window's sound

Status: **planned 2026-12-08, nothing built, no code.** Target: after v1.0.0 (candidate for 1.1); no date. Listed in
[docs/roadmap.md](../docs/roadmap.md).
- Owner-approved framing (2026-12-08): Invite (WebRTC) first; local web viewer later, as its own phase. Sound is
  captured per process of the shown window, follows focus exactly as the picture does, and is silent when nothing is
  shown. Off by default, an explicit switch, a clear indicator while sound is sent, a mute.
- Phase 0 (proof) comes before any product code: several facts below are marked **unverified** and decide the design.

Asked by the owner: share a window **with its sound**, without sound from windows that were not picked.

## What it is
When the presenter turns sound on, viewers of an Invite share hear the sound of the program whose window the app is
showing. When the app shows another picked window, viewers hear that program instead. When nothing is shown, when
the app is paused, or when the presenter mutes, viewers hear nothing.

## What it is not
- Not per window. Windows mixes sound per program (process), not per window. Every window of the shown program, picked
  or not, is heard (see "Leaks" below). This has to be said in the UI, not only in the docs.
- Not for meeting tools. Teams, Meet, Zoom or OBS sharing the Capture Manager window do not receive this sound: their
  "share computer sound" options take the whole machine's sound, which is exactly what this app avoids. This feature
  works only where Capture Manager itself sends the media (Invite now, the local web viewer later).
- No microphone. The presenter's voice stays in whatever meeting or call tool they use.
- No recording, no mixing of several programs, no volume control per viewer.
- Not on by default. Nothing about sound is captured until the presenter turns it on.

## 1. What exists today (where sound would hook in)
Checked in the code on `main` (2026-12-08). There is no audio code in the app, the web page or the Worker.
- Picture path for Invite: `CaptureService` -> `VideoStreamService.FrameEncoded` (encoder thread;
  `src/Domain/CaptureManager.Domain/Streaming/VideoStreamService.cs`) -> `RemoteShareService.OnFrameEncoded` stores the
  frame in a latest-wins slot -> one sender loop per share (`SendFramesAsync`) -> `RemoteViewerConnection.SendVideo`
  for each watching viewer (`src/Domain/CaptureManager.Domain/Remote/RemoteShareService.cs`). RTP duration is the time
  between sends at 90 kHz, not a capture timestamp (`RtpDuration`).
- View state: `IFocusBridge.SharedViewStateChanged` (`src/Domain/CaptureManager.Domain/Interfaces/IFocusBridge.cs`)
  carries `SharedViewState(Focused, Paused)` (`Remote/RemoteShareModels.cs`); `ViewStateReducer` turns it into
  `{show, paused}`, the only thing on the data channel `state`. `show` stays true up to 700 ms after the last frame
  (docs/invite.md): fine for a picture, **not** acceptable for sound (see Leaks).
- Peer connection: `RemoteViewerConnection` (`Remote/RemoteViewerConnection.cs`) creates one SIPSorcery
  `RTCPeerConnection` per viewer with one H.264 send-only track (PT 96) and the `state` data channel, and sends a
  non-trickle offer once, after Allow. The hand-shake through the Worker happens once per viewer: there is no
  renegotiation path today.
- Focus to capture: `CapturedWindows.CapturableWindowsMonitoringServiceOnMonitoredWindowFocused` calls
  `IFocusBridge.Publish` and then `ShowCapturedWindow`, which calls `WindowCaptureService.StartCapture`; that stops the
  previous capture first (`src/Presentation/CaptureManager.App/Windows/CapturedWindows.xaml.cs`,
  `src/Domain/CaptureManager.Domain/Services/WindowCaptureService.cs`). All on the UI thread.
- Process of a window: `CapturableWindow` carries `Process` and `ProcessName`
  (`src/Domain/CaptureManager.Domain/Structs/CapturableWindow.cs`); the id comes from `GetWindowThreadProcessId`
  (`Services/WindowsProcessServices.cs`).
- Viewer page (Invite, served by the Worker): `<video id="video" autoplay muted playsinline>`
  (`src/Remote/invite-worker/src/viewer/index.html`); `page/peer.ts` sets `srcObject` from the first stream of the
  `track` event, sets `jitterBufferTarget = 0` and calls `play()`. The video is muted today, so it autoplays.
- State message parsing on the page (`src/Remote/invite-worker/src/viewer/serverMessage.ts`) reads only `show` and
  `paused` and ignores other fields, so an extra field does not break today's page.
- Local web viewer (`src/Web/CaptureManager.Web`, docs/web-ui.md): H.264 over a loopback WebSocket, decoded with
  WebCodecs `VideoDecoder` and drawn to a canvas. No `<video>` element, so adding sound there is a separate piece of
  work (later phase).

## 2. Capture
### API
Windows "process loopback": `ActivateAudioInterfaceAsync` with device path `VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK`,
`IAudioClient`, and a `PROPVARIANT` (`VT_BLOB`) holding `AUDIOCLIENT_ACTIVATION_PARAMS` with
`AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK`, the target process id and
`PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE`. Then `IAudioClient::Initialize` (shared mode,
`AUDCLNT_STREAMFLAGS_LOOPBACK | EVENTCALLBACK | AUTOCONVERTPCM`) and `IAudioCaptureClient` to read packets.
- Include mode: "Render streams from the specified process and its child processes are included".
  https://learn.microsoft.com/en-us/windows/win32/api/audioclientactivationparams/ne-audioclientactivationparams-process_loopback_mode
- A process with no render streams gives silence, not an error ("the capturing process receives silence").
  https://learn.microsoft.com/en-us/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/
- Capture is not tied to one output device (same sample page), so a presenter switching headphones does not break it
  (unverified in practice).

### Minimum Windows build (checked, and it is not 19041)
- Microsoft's docs give **Windows 10 Build 20348** as the minimum supported client for `AUDIOCLIENT_ACTIVATION_PARAMS`,
  `AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS` and `PROCESS_LOOPBACK_MODE`:
  https://learn.microsoft.com/en-us/windows/win32/api/audioclientactivationparams/ns-audioclientactivationparams-audioclient_activation_params ,
  https://learn.microsoft.com/en-us/windows/win32/api/audioclientactivationparams/ns-audioclientactivationparams-audioclient_process_loopback_params .
  The sample says the same ("requires Windows 10 build 20348 or later", sample page above).
- The `ActivateAudioInterfaceAsync` page says something else: "Starting with Windows 10 Build 20438, you can specify
  AUDIOCLIENT_ACTIVATION_PARAMS".
  https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-activateaudiointerfaceasync .
  Microsoft's own pages disagree (20348 vs 20438).
- No Windows 10 client release reached either number: Windows 10 2004 is build 19041, 22H2 (the last) is 19045, and
  Windows 10 reached end of support on 2025-10-14
  (https://learn.microsoft.com/en-us/windows/release-health/release-information). Windows 11 starts at build 22000
  (https://learn.microsoft.com/en-us/windows/release-health/windows11-release-information). So, officially, this is a
  **Windows 11 only** API; the app's minimum (`net10.0-windows10.0.19041.0`) does not cover it.
- Third parties report it working on updated Windows 10 2004 and later: OBS says per-application audio is available on
  "Windows 10 (Version 2004 or later) and Windows 11" (https://obsproject.com/kb/application-audio-capture-guide); the
  win-capture-audio plugin says the structure "is only officially available on Windows 11" but "appears to work" on
  recent Windows 10 with the latest updates (https://github.com/bozbez/win-capture-audio). **Unverified by us.**
- Consequence for the design: decide availability **by trying**, not by build number. If activation fails, the sound
  switch is not offered ("Sound sharing is not available on this version of Windows"). Owner decides whether Windows 10
  is advertised at all (open question 1).

### Calling it from .NET
- The completion handler is called "from a worker thread in the COM Multi-threaded Apartment (MTA)"; before Windows 10
  the handler had to be agile (`IAgileObject`, free-threaded marshaler) or the call failed with `E_ILLEGAL_METHOD_CALL`
  (`ActivateAudioInterfaceAsync` page above). Microsoft's sample builds its handler with WRL `FtmBase`
  (`LoopbackCapture.h`, https://github.com/microsoft/Windows-classic-samples/tree/main/Samples/ApplicationLoopback).
- The same care as `MediaFoundationNative` applies. That file calls `IMFTransform::ProcessOutput` and
  `ICodecAPI::SetValue` through raw vtables because RCW marshaling failed from the encoder thread with `E_NOINTERFACE`
  (docs/web-ui.md). The audio objects are created on an MTA thread and read from a capture thread, and nothing
  guarantees they are agile. Plan: activation, `Initialize`, `GetBuffer` / `ReleaseBuffer` through raw vtable calls
  (or source-generated COM, `[GeneratedComInterface]`, which does not use apartment-bound RCWs), all on one MTA
  capture thread the class owns; the completion handler is a managed object exposed as an agile COM object.
  Whether a classic .NET CCW counts as agile here: **unverified**, settle it in phase 0.
- No new package is needed for capture (P/Invoke to `Mmdevapi.dll`). NAudio was considered and is not needed; the
  repo already has `AllowUnsafeBlocks` in the Domain project.
- `ActivateAudioInterfaceAsync` "may display a consent prompt" for some interfaces (microphone is the example given).
  Whether process loopback shows one: **unverified** (none is expected; check in phase 0).

### Format
- `GetMixFormat` is not used by Microsoft's sample: it sets the format itself (PCM, 2 channels, 44.1 kHz, 16-bit) with
  `AUTOCONVERTPCM` (https://raw.githubusercontent.com/microsoft/Windows-classic-samples/main/Samples/ApplicationLoopback/cpp/LoopbackCapture.cpp).
- Proposed: ask for **48 kHz, 2 channels, 16-bit PCM** (or 32-bit float), so no resampling is needed before Opus
  (Opus RTP clock is 48 kHz, RFC 7587). Whether `AUTOCONVERTPCM` accepts 48 kHz float on process loopback:
  **unverified**.

### What "process tree" means in practice
- **Browsers (Chrome, Edge, and apps built on WebView2 or Electron).** Chromium plays sound in a separate audio service
  process on Windows ("In a separate process on Windows", https://chromium.googlesource.com/chromium/src/+/HEAD/services/audio/README.md).
  So capturing the tree of the browser process that owns the window gives the sound of **every tab and every window of
  that browser instance**, not one tab. That the top-level window belongs to the browser process and that the audio
  service is its child: expected, **unverified**, check in phase 0. Two browser profiles in one instance share one
  tree.
- **Several picked windows of one process** (two Word documents, two browser windows): same sound whichever is shown.
  Switching between them must not restart capture (no gap); capture follows the process id, not the window handle.
- **A window whose process makes no sound**: silence (sample page above). Viewers hear nothing; the indicator still
  says sound is on.
- **Programs whose sound comes from a process outside their tree** (a broker, a service, a launcher that is not the
  parent): nothing is heard. OBS lists programs that are incompatible with its per-application capture (its examples:
  voice chat in some games). Which common programs do this: unknown.
- **Packaged (UWP / Store) apps**: their top-level window belongs to `ApplicationFrameHost`, which the picker already
  ignores (`WindowsProcessServices.cs`: `applicationframehost` in the ignore list), so such windows cannot be picked
  today. Nothing new to decide for sound; noted so nobody "fixes" it by capturing the frame host's tree (that would be
  every packaged app).
- **Elevated programs**: the app runs `asInvoker` and cannot capture elevated windows today (docs/architecture-map.md).
  Whether a non-elevated process can loopback an elevated process's sound: **unverified**. Rule either way: no picture,
  no sound.
- **Protected content (DRM)**: whether protected playback (streaming services in Edge, the Netflix app) gives silence
  through process loopback: **unverified**. No promise either way in the UI.

## 3. Encode and transport
- Codec: **Opus**. WebRTC endpoints are required to implement Opus and G.711, and Opus should be offered first
  (RFC 7874, https://www.rfc-editor.org/rfc/rfc7874). RTP clock 48 kHz for every Opus mode; SDP `a=rtpmap:<pt>
  opus/48000/2` always (RFC 7587 sections 4.1 and 7, https://www.rfc-editor.org/rfc/rfc7587). `sprop-stereo=1` tells
  the browser stereo is likely; `stereo=1` is the receiver's preference (RFC 7587 section 6.1).
- Bitrate: RFC 7587 gives 64 to 128 kbit/s as the sweet spot for fullband stereo music at 20 ms frames (section
  3.1.1). Proposed default: 20 ms frames, stereo, about 96 kbit/s (estimate; music and games are the cases, not
  speech). Small next to the picture (0.9 Mbps measured, docs/invite.md), so the viewer limit does not change.
- SIPSorcery 10.0.21 (already used, `CaptureManager.Domain.csproj`): checked in the package's XML docs and the
  project's `obj/project.assets.json`:
  - `RTPSession.SendAudio(durationRtpUnits, sample)` and `SendAudioAt(rtpTimestamp, durationRtpUnits, sample)` exist;
    `RTCPeerConnection` is an `RTPSession`.
  - `AudioEncoder` has Opus behind an `includeOpus` flag and encodes with Concentus; it is **mono, VoIP mode, at most
    30 ms input** (source on GitHub, `src/SIPSorcery/app/Media/Codecs/AudioEncoder.cs`; the master branch was read, the
    10.0.21 package has the same members: `OpusWebRTC`, `includeOpus`, `OpusCodecFactory`). Not suited to stereo music.
    Plan: use **Concentus directly** (stereo, `OPUS_APPLICATION_AUDIO`), and give SIPSorcery only the encoded
    packets through `SendAudio`.
  - Concentus 2.2.2 is **already a dependency** (brought in by SIPSorcery 10.0.21) and already listed in
    `THIRD-PARTY-NOTICES.md` (BSD-style, licence file in the package; the full text is not reproduced there yet).
    Using it directly means adding it as a direct `PackageReference` at the same version: no new licence. The notice
    must then say Capture Manager uses it directly, and the full licence text should be added.
  - CPU cost of Concentus (a managed port of libopus) for 48 kHz stereo per share: **unverified**, measure in phase 0.
    One encode per share, not per viewer (all viewers get the same packets).
  - The `RTPSession.Cname` doc says one CNAME per session is what lets a receiver lip-sync audio and video. Whether
    SIPSorcery's RTCP sender reports map RTP to wall-clock time well enough for that: **unverified**.
- Offer shape: today the offer has one video m-line and the data channel, and there is no renegotiation. Proposed:
  when sound is available on this machine and not disabled by policy, **every offer carries a send-only Opus m-line**,
  whether sound is on or off; turning sound on or off only starts or stops packets. No renegotiation needed, and an
  m-line with no packets carries nothing. Whether Chrome, Edge and Safari accept a silent send-only audio m-line
  without side effects: **unverified**.
- Audio/video sync and latency: the picture is tuned for low delay (`jitterBufferTarget = 0`, latest-wins frames, RTP
  duration from send time). If audio and video are in one `MediaStream`, the browser may delay the picture to match
  the sound. Two options to compare in phase 0: (a) one stream, lip-synced; (b) audio in its own stream (different
  `msid`), no sync, lowest delay for each. Target to measure against, not a promise: sound within about 100 ms of the
  picture, and the picture's delay unchanged from today.
- Sender: the capture thread produces 20 ms PCM blocks into a small queue; one encoder loop per share encodes and calls
  `SendAudio` on watching peers, like `SendFramesAsync` for video. Unlike video, sound is not latest-wins: dropping
  blocks is audible; a full queue drops the oldest and logs once.
- Mute and "nothing shown": send **no packets** (not encoded silence), so nothing of the window's sound can reach a
  viewer even by mistake. Opus DTX is not needed for that.
- Worker: no change in what it sees; offers get longer by one m-line (well under `MAX_SDP_SEALED_CHARS` = 49152). The
  Worker serves the viewer page, so the page changes below ship with a Worker deploy.

## 4. Viewer side (Invite page)
- Autoplay: Chrome allows muted autoplay always, and autoplay with sound after the user has interacted with the site
  (click or tap), among other rules (https://developer.chrome.com/blog/autoplay). The viewer clicks "Ask to join" on
  the same page before any media arrives, which should count; Safari's rules differ. **Unverified** for both; the
  design does not rely on it.
- Proposed UI: the `<video>` stays `muted` and autoplays as today. When the stream has an audio track and the
  presenter has sound on, the page shows a **Turn sound on** button (a click is a user gesture, so `video.muted =
  false` is allowed). Shown states: "Sound is off" (presenter has not turned it on), "Sound muted by the presenter",
  "Sound on" with a button to mute locally. The page never unmutes by itself.
- Data channel: add a field to the state message, for example `{show, paused, sound: "off" | "muted" | "on"}`. Today's
  page ignores unknown fields (`serverMessage.ts`), so an old page keeps working. `protocol.ts` is the authoritative
  wire definition and changes first, with Worker tests.
- Echo: this feature sends no microphone, so there is no feedback loop through Capture Manager itself. A viewer in the
  same room as the presenter hears the sound twice, with a delay; the page should not try to solve that. One real loop:
  if the presenter opens the Invite link on their own machine in a browser that is also a picked window, that browser
  plays the shared sound and is captured again. The UI text for "Turn sound on" can mention headphones; no code.

## 5. Privacy and trust
The app's promise is "unpicked windows never leak". Sound weakens what "window" means, so the rules are stricter than
for the picture.

### Rules
1. Off by default, per share and also as a saved setting; the share starts without sound unless the presenter turns it
   on. Proposed: the setting is not remembered across shares (open question 3).
2. While sound is being sent, the app shows it at all times: status bar ("Sound on: <program name>"), the Invite
   window and the tray. A **Mute** control sits next to it, plus an entry in the tray and (optionally) a hotkey.
3. The program whose sound is sent is named in the app (process name, which the app already shows and logs). Remote
   viewers do not get the program name, the window title or the process id (same rule as for the picture).
4. Sound follows the picture with **no tail**: when the shown window changes or the app blanks, sound stops at once.
   The 700 ms `show` grace of `ViewStateReducer` does not apply to sound.
5. Pause stops sound exactly as it stops the picture (same path, not a second rule).
6. "Keep the last window" and "Always show one window" fallbacks: sound follows what is shown (open question 4).

### Leak scenarios and how each is handled
| Scenario | What would leak | Handling |
|---|---|---|
| Unpicked window of the shown program (other browser tab or window, other document) | its sound | Cannot be prevented with this API. Say it where the switch is: "Sound comes from the whole program, including its other windows and tabs." Warn harder for browsers (process name match: chrome, msedge, firefox, brave, opera). |
| Focus moves from picked A to picked B (different programs) | A's last blocks after B is shown | Order: stop and gate A (bump a generation counter; the sender drops any block from an older generation) **before** B's capture starts. A test checks no block of A is sent after the switch. |
| Focus moves to an unpicked window | the last shown program keeps sounding | Blurred = stop at once (unless a fallback keeps showing that window, rule 6). |
| Queued blocks at stop | up to one queue of old sound | Queue cleared on every stop, gate checked again in the sender just before `SendAudio`. |
| Capture still running after a share ends or sound is turned off | nothing sent, but capture keeps running | Capture runs only while: a share is live, sound is on, not muted, a window is shown. Otherwise the audio client is stopped and released. |
| Child process added later (a browser opens a new audio process) | nothing extra: it belongs to the same program | Same as the first row. |
| Two picked windows of one process | nothing new | Same sound for both; capture is not restarted. |
| A program plays another program's sound through a shared process | that other program's sound | Unknown how common; phase 0 tries the common cases (browsers, Electron, Teams-like WebView2 apps). |

### Documents to change when it ships
- `PRIVACY.md`: a "Sound" part under Invite: off by default; only when turned on; only the shown program's sound,
  including its other windows and tabs; sent the same way as the picture (direct, encrypted, never through the
  hand-shake service); nothing recorded or stored.
- `README.md` and `README.pt-BR.md` (same commit, architecture-map rule): what it does, the "whole program" limit, the
  Windows version limit, that meeting tools do not get this sound.
- Administrator policy: same key as Invite, `HKLM\SOFTWARE\Policies\andradev-io\capture-manager`. Proposed DWORD
  `DisableWindowSound` = 1 (name open) removes the switch and keeps the audio m-line out of offers. It makes sense on
  its own: a company may allow sharing a window by link but not its sound (sound can carry a call or a recording).
  `DisableInvite` = 1 already removes it, since sound exists only inside Invite in the first version. Read on every
  check, HKCU ignored, like `DisableInvite` (`RegistryRemoteSharePolicy`). When the local viewer gets sound (phase 5)
  the same value covers it.
- Logging (docs/logging.md rules): `Sound:` lines for on, off, mute, program name and failures; never window titles.

## 6. Non-goals and limits
- Meeting tools (Teams, Meet, Zoom) and OBS sharing the Capture Manager window cannot receive this sound. Their
  computer-sound options share the machine's sound. Not solved here.
  An idea for later, not planned: Capture Manager could play the shown program's sound itself, so that a tool that
  captures one application's sound (OBS 28+ per-application audio) could take Capture Manager's. The presenter would
  hear it twice. Owner's call (open question 7).
- Microphone: out of scope.
- One tab of a browser: not possible with process capture.
- Windows 10: officially not supported by the API (section 2).
- Elevated programs and protected content: no promise.

## 7. Phases
Each phase can ship (or stop) on its own. Sizes are not estimated before phase 0.

| # | Phase | Answers / delivers | Done when |
|---|---|---|---|
| 0 | Proof of concept, throwaway, under `.claude/scripts/audio-poc` (not in `src/`) | Activation from .NET (agile handler, MTA, raw vtables or generated COM); format accepted (48 kHz); works on Windows 11, and on Windows 10 22H2 if the owner has a machine; browser tree (one Chrome and one Edge window, two tabs with different tones); same-process windows; elevated target; DRM playback in Edge; consent prompt or not; Concentus CPU at 96 kbit/s stereo; SIPSorcery `SendAudio` reaching Chrome and Edge; silent audio m-line accepted; A/V sync and picture delay with one stream vs two | results written in a new doc `docs/window-audio-poc.md`; go / no-go; the "unverified" marks in this plan resolved or kept with a reason |
| 1 | Capture in the Domain, no UI: `WindowSoundCapture` (name open) per process id, owned MTA thread, 20 ms blocks, generation gate, stop / start on focus | unit tests with a fake source: gate drops old generations, no block after stop, no restart for same process; live check with the PoC tone windows | tests pass; log lines; no change visible to users |
| 2 | Invite transport: Opus (Concentus direct), audio m-line in offers, encoder loop per share, `sound` field in the state message (`protocol.ts` first), page "Turn sound on" / states | real app + local Worker + headless Edge: audio `inbound-rtp` bytes rise only while sound is on and a window is shown; zero audio packets while paused, blurred, muted; Worker tests for the new field | e2e and tests pass; behind a hidden switch (env var) |
| 3 | UI and trust: switch (per share), indicator in status bar / Invite window / tray, Mute (tray, optional hotkey), "whole program" text, browser warning, "not available on this Windows", policy value, docs (PRIVACY, README both languages, invite.md, architecture map, third-party notice for Concentus), site text | UIA script: switch off by default, indicator visible whenever packets flow, Mute stops packets, policy removes the switch | everything above, docs updated in the same change |
| 4 | Trial with real people, before release | what broke (other networks, phones, Safari) | list written; go / no-go for 1.1 |
| 5 | Local web viewer (separate, later): Opus or PCM over the loopback WebSocket (new binary frame type), WebCodecs `AudioDecoder` and an `AudioWorklet` in `src/Web`, same switch and indicator | own measurements; reason to do it: a browser tab with the local viewer can be shared with tab sound in a browser meeting (unverified per meeting tool) | own plan section, decided after phase 4 |

### Acceptance tests (how each is checked)
- **Never Notepad.** The repo rule forbids Notepad in tests (and the existing `e2e-focus.ps1`, which still uses it, is
  not a model for this). Test windows are our own: a small tone window (WinForms, like the stream rig in
  `.claude/scripts/streamrig` or the demo recorder's `ccm-demo`) that plays a fixed tone, with a different frequency per
  instance (for example 440 Hz picked, 1000 Hz unpicked).
- **No leak, by frequency**: headless Edge as the Invite viewer connects the received stream to a Web Audio
  `AnalyserNode` and reports energy at both frequencies. Pass: 440 Hz present while the picked tone window is shown,
  1000 Hz never above the noise floor; after switching to another picked tone window (660 Hz), no 440 Hz energy after
  the switch (window to be measured in phase 0; target: none after the first new block).
- **Silence when nothing is shown**: `getStats()` audio `inbound-rtp` `packetsReceived` does not grow while blurred,
  paused or muted.
- **Off by default**: UIA script reads the switch state on a new share; no audio packets until it is turned on.
- **Indicator**: UIA script checks the indicator is visible whenever the page's audio packet count grows, and hidden
  otherwise.
- **Policy**: unit tests through `IMachinePolicyReader` (as for `DisableInvite`); live once on a test machine.
- **Unit tests** (xUnit, `src/Tests`): generation gate, queue clear on stop, state field values, offer contains the
  Opus m-line only when allowed, no title / process / handle on the wire.
- **Worker** (vitest): `sound` field parsing, old-page compatibility.

## Risks
- **The Windows version.** Officially Windows 11 only. If Windows 10 does not work in phase 0, part of the user base
  never gets the feature. Mitigation: runtime check, clear message.
- **"Whole program" surprises people.** A presenter showing one browser window may not expect the other tab's video
  call to be heard. Mitigation: the warning text, off by default, Mute always one click away, browser warning.
- **Lip sync makes the picture slower.** Mitigation: phase 0 compares one stream and two streams.
- **Concentus CPU** on low-end machines. Mitigation: measure; lower bitrate or mono as fallback.
- **SIPSorcery audio path** is less used than its video path in this repo (one maintainer, as noted in
  plans/remote-invite.md). Mitigation: keep it behind `IRemotePeer`, test with real browsers.

## Not decided (owner)
1. Windows 10: offer it if phase 0 shows it works there (unofficial), or Windows 11 only?
2. Go / no-go after phase 0.
3. Is the sound switch per share only, or remembered between shares? (Proposed: per share, off each time.)
4. With "Keep the last window" or "Always show one window", does sound continue for the window still shown, or only
   while a picked window is really focused?
5. Mute hotkey: yes or no, and which keys (the pause hotkey exists already).
6. Policy value name (`DisableWindowSound` proposed) and whether it ships with the feature or later.
7. "Play the shown program's sound from Capture Manager" so OBS-like tools can take it: drop, or keep as an idea?
8. Bitrate default (96 kbit/s stereo proposed) and whether the presenter can change it.
9. Local web viewer with sound (phase 5): wanted, and in which release?
