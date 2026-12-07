# Architecture map

Snapshot of code under `src/` (branch `feature/previewSelectWindow`). Paths relative to `src/`.

## 1. Purpose
Share one app window (this app) instead of the screen. User selects N source windows; app shows only the focused one. Share/OBS captures the app window ("Windows Graphics Capture" method in OBS).

## 2. Projects

| Project | Role |
|---------|------|
| `Presentation/CaptureManager.App` (WinExe `CaptureManager.exe`: `AssemblyName` CaptureManager, `RootNamespace` CaptureManager.App; net10.0-windows10.0.19041.0, WPF) | UI, DI composition root, window lifecycle. Deps: MaterialDesignThemes 5.2.1, System.Drawing.Common |
| `Domain/CaptureManager.Domain` (lib, net10.0-windows10.0.19041.0, WPF) | Everything else: services, WinRT capture, SharpDX, P/Invoke, VirtualDesktop, Invite sender (`Remote/`). Deps: M.E.DependencyInjection 10.0.11 (raised from 9.0.0 for SIPSorcery), SharpDX(+D3D11,D3DCompiler,MediaFoundation), VirtualDesktop(+.WPF), SIPSorcery 10.0.21 (WebRTC, Invite only; notice in `THIRD-PARTY-NOTICES.md`) |
| `Remote/invite-worker` (TypeScript, Cloudflare Worker + Durable Object, not a .NET project, not in the .sln) | Invite hand-shake service and viewer page; runs locally with `wrangler dev`; vitest in CI job `invite-worker`; deployed by hand by the owner (invite-worker.md) |

App -> Domain only. Domain is not pure domain: it holds infrastructure and references WPF types (`Window`).

## 3. Component map

```
App.xaml.cs ── new Startup(this) ── DI: AddCapturableWindowsMonitoringService, AddWindowsProcessServices, CapturedWindows(transient)
   │  CoreMessagingHelper.CreateDispatcherQueueControllerForCurrentThread()
   ▼
CapturedWindows (main window, Windows/CapturedWindows.xaml[.cs])
   ├─ owns Compositor + ContainerVisual + WindowCaptureService (new, not DI)
   ├─ OnLoaded: Compositor.CreateDesktopWindowTarget(own HWND) ← root visual ← WindowCaptureService.GetVisual()
   ├─ ctor → StartCapturing() → ICapturableWindowsMonitoringService.StartMonitoring() (fire-and-forget async loop)
   ├─ subscribes MonitoredWindowFocused → CreateItemForWindow(hwnd) → WindowCaptureService.StartCapture
   ├─ chrome: native frame (`WindowChrome` CaptionHeight 40, Win11 rounded corners/shadow/snap) with our own title bar: app name, status pill (Not set up / Waiting / Standby = picked but none focused / Live / Paused = user's pause), `Windows` (picker), `Profiles` menu, pause button (`SetPaused`: stops capture, ignores focus, overrides fallbacks, tells viewers; also tray item and global hotkey via `Helpers/GlobalHotkey` + `Domain/Hotkeys/Hotkey`), clean view (Ctrl+H: hides title bar + status bar, leaves a slim `Show controls` strip), settings, caption buttons. Maximized: `RootBorder` padding 7 (frame overflow)
   ├─ status bar: what is shown (`Showing <window> · WxH`), viewers, `Streaming WxH · fps` (1 s `DispatcherTimer` over `IFocusBridge.ViewerCount` + `IVideoStream.Stats`), web viewer address (open / copy). `RefreshView()` = single place for overlays + pill + status text
   ├─ capture area: the Composition container visual is sized/offset to `ScreenCaptureGrid` in pixels (`UpdateCaptureBounds`, on SizeChanged/StateChanged) because the visual is drawn over WPF content; drag + double-click-maximize on it
   ├─ `SettingsWindow` (modal, sections General / When nothing is focused / Web viewer / About; applies immediately, no Save): "Check for updates automatically" switch with a Privacy link (General, `AppSettings.CheckForUpdates`, `Domain/Updates/UpdateCheckPolicy`); share title (persisted `AppSettings.WindowTitle`), tray, start with Windows, virtual desktop, fallback mode *Show a message* / *Keep the last window* / *Always show one window* (fixed window = live handle, not persisted; closed fixed window falls back to message), web viewer address/state, version + GitHub/issue/releases links. Talks to `CapturedWindows` through its `internal` members (`SetFallback`, `ShareTitle`, `PickedWindows`, ...)
   ├─ `Themes/Theme.xaml` (merged in App.xaml): palette brushes, text styles, `PrimaryButton`/`SecondaryButton`/`GhostButton`/`IconButton`/`CaptionButton`, `Card`. Every window uses these; MaterialDesign stays for text boxes, switches, radios, menus
   ├─ Tray (`App/Tray`): `TrayIconController` (H.NotifyIcon.Wpf; open window / web viewer / profiles / about / exit), `SingleInstance` (named mutex + show event; 2nd launch shows the 1st), `StartupRegistration` (HKCU Run, `--tray` starts hidden). `OnClosing` hides the window unless `App.ExitRequested` (tray Exit, session end) or `AppSettings.ExitOnClose`; capture, bridge and stream keep running hidden
   ├─ EmptyState overlay (three-step guide + `Choose windows` / `Open web viewer`) shown while `HasMonitoredWindows()` is false; NoFocusState overlay ("No selected window is focused") shown when windows are picked but nothing is being captured (blurred/closed). Both refreshed via `RefreshView()` on load, picker close, window closed, blurred, capture start
   └─ OpenCapturePicker → new SelectCapturableWindows(...).Pick(this)

SelectCapturableWindows (picker, Windows/SelectCapturableWindows.xaml[.cs])
   ├─ resizable, owner = main window; header + search box, WrapPanel of cards (ItemsControl + DataTemplate), footer (Select all / Clear / count / Cancel / Apply)
   ├─ IWindowsProcessServices.GetOpenedWindows(ignore self + main) → `WindowPickerItem` (INotifyPropertyChanged: title, process, icon, thumbnail, IsSelected); monitored first, then by title
   ├─ `Helpers/WindowThumbnailProvider`: per-window thumbnail via `PrintWindow(PW_RENDERFULLCONTENT)` + app icon, on thread pool (max 4 parallel), frozen BitmapSource, cancelled on close. If PrintWindow fails (Windows Terminal) falls back to one Graphics Capture frame (`Domain/Helpers/WindowSnapshotHelper`); minimized windows (no frame possible) show a "Minimized" placeholder. Brand green `#8DC63F` (from `Assets/icon.svg`) overrides the theme primary in `App.xaml` (`BrandBrush`, `PrimaryHueMidBrush`)
   ├─ selection starts = currently monitored set; search filters via ICollectionView; Select all/Clear act on visible cards
   └─ Apply (enabled only if something changed, Ctrl+Enter): add newly selected, remove deselected, one StopCapture + SyncWithForegroundWindow (shows a window only if it is really the foreground one). Ctrl+F focuses search

Domain/Services
   ├─ FocusBridgeService (internal, IFocusBridge): loopback WebSocket server serves the React web UI (embedded `web/*` resources), publishes the focused picked window / blur (text) and the H.264 video of the shown window (binary) to browser pages (see web-ui.md)
   ├─ VideoStreamService (internal, IVideoStream/IFrameTap, Domain/Streaming): receives each captured frame from `CaptureService`, converts on the GPU (Nv12Converter), hardware-encodes H.264 (H264Encoder, Media Foundation) and raises `FrameEncoded` for the bridge; idle without viewers (see web-ui.md)
   ├─ WindowsProcessServices (internal, IWindowsProcessServices): EnumWindows → visible + titled + not ignored process
   ├─ CapturableWindowsMonitoringService (internal, ICapturableWindowsMonitoringService): Dictionary<HWND,CapturableWindow>, foreground WinEvent hook (`ForegroundWindowWatcher`) + 1 s safety check; raises `ForegroundWindowChanging` so `ProfileService` can rebind (see decisions 2026-11-18)
   ├─ WindowCaptureService (public): Composition visual tree (root → sprite w/ surface brush + drop shadow), owns D3D device, current CaptureService
   ├─ CaptureService (internal): GraphicsCaptureItem + free-threaded Direct3D11CaptureFramePool (frames handled on a capture thread under `_sync`, not the UI thread) + `CaptureSessionPacing` (display-rate capture on 24H2+) + SharpDX SwapChain1; copies frame → back buffer → Present; resizes on content size change
   ├─ ProfileService (internal, IProfileService, singleton) + JsonProfileStore (IProfileStore): saved window sets as rules; see profiles.md
   └─ Invite (Domain/Remote, see invite.md): RemoteShareService (internal, IRemoteShareService, singleton) + InviteSignalingClient (one outgoing HTTPS + WebSocket to the hand-shake Worker, only after Invite) + RemoteViewerConnection (one SIPSorcery RTCPeerConnection per allowed viewer) + InviteSeal (HKDF + AES-GCM, end-to-end sealed hand-shake) + ViewStateReducer + ViewerNameSanitizer + RegistryRemoteSharePolicy (HKLM)

Domain/Profiles: WindowRule, CaptureProfile, AppSettings, WindowRuleMatcher (pure), WindowRuleFactory, WindowTitles
Domain/Diagnostics: AppLog (static, no-op until Start), RollingFileLog (size rotation, repeat collapse). App/Helpers/CrashReporter.
Tests: Tests/CaptureManager.Domain.Tests (xUnit; matcher, factory, store, service, log, `Remote/` for Invite). CI runs them.
```

UI for Invite (`App/Remote`): `InviteController` (marshals `IRemoteShareService` events to the Dispatcher; used by the main window and the tray), `InviteWindow` (owned window `Invite`: link, Copy, time left, viewer list with Allow / Deny / Remove, Stop sharing), `JoinPromptWindow` (top-level `Join request`, non-modal, does not take the foreground), `ViewerItem`; status bar `Invite` / `Shared by link: N watching` button; tray `Invite people...` / Stop sharing; Settings: viewer limit and link lifetime. All hidden when `IsAvailable` is false (policy). DEBUG-only `FakeRemoteShareService` with `CAPTURE_MANAGER_FAKE_INVITE=1` (e2e-testing.md).

**Invite data flow** (remote viewers never touch `FocusBridgeService`):
```
CaptureService -> VideoStreamService.FrameEncoded (encoder thread) -> RemoteShareService latest-wins slot
   -> sender loop (one per share) -> RemoteViewerConnection.SendVideo per watching viewer -> UDP, DTLS-SRTP -> browser <video>
CapturedWindows -> IFocusBridge.Publish/PublishBlurred/PublishPaused -> SharedViewStateChanged -> ViewStateReducer
   -> data channel `state` {show, paused}
RemoteShareService <-> InviteSignalingClient <-> Worker Durable Object <-> viewer page (sealed join / offer / answer only)
```
Encoder runs while local + remote viewers > 0 (`IVideoStream.SetRemoteViewerCount`). Browser PLI / FIR -> `RequestKeyFrame` through `RequestLimiter` (1 s).

UI for profiles: toolbar **Profiles** button (ContextMenu rebuilt on open: profiles, "Save current windows as profile…", "Delete profile ▸"); picker footer "Save as profile…"; `SaveProfileDialog` (+ `RuleRow` edit model). Applying a profile = `ProfileService.Apply` (replace monitored set) then StopCapture + SyncWithForegroundWindow. Picker Apply clears the active profile (manual selection). Active profile + fallback mode (message/keep last) persist in settings.json and the last profile is re-applied on start (`CapturedWindows_OnLoaded`).

## 4. Runtime flows

**Startup**: `App()` → `Startup` (DI) + DispatcherQueueController → `App_OnStartup` resolves `CapturedWindows` → `Show()`. Ctor starts monitoring (nothing monitored yet, loop idles).

**Pick windows**: menu → `OpenCapturePicker` → picker enumerates windows (ignores `applicationframehost, shellexperiencehost, systemsettings, winstore.app, searchui, explorer`, hidden, untitled, self) → click card toggles `IsSelected` → Apply: diff selection vs monitored set (add/remove), then StopCapture + SyncWithForegroundWindow once.

**Focus follow** (`StartMonitoring`): installs `ForegroundWindowWatcher` (`SetWinEventHook` EVENT_SYSTEM_FOREGROUND + MINIMIZEEND, callbacks on the UI thread) and loops a safety check every `CapturableWindowDefaultValues.SafetyCheckInterval` (1 s). Both call `CheckForegroundWindow`: `PruneClosedWindows` (-> `MonitoredWindowClosed`), then `EvaluateForeground(GetForegroundWindow())`: foreign window -> `ForegroundWindowChanging` (profile rebind: attach/release); monitored -> `MonitoredWindowFocused` (raised on every check, subscribers dedupe by HWND); foreign and not monitored -> `MonitoredWindowsBlurred` once; own-app window -> nothing (neutral).

**Capture**: `CaptureHelper.CreateItemForWindow(hwnd)` (IGraphicsCaptureItemInterop) → `CaptureService` creates SharpDX device from WinRT IDirect3DDevice (`Direct3D11Helper`), SwapChain1 (B8G8R8A8, flip-sequential, 2 buffers, premultiplied), frame pool (2 buffers); `FrameArrived` copies frame texture to back buffer and `Present(0)`; on size change resizes buffers and recreates pool. Surface exposed via `Compositor.CreateCompositionSurfaceForSwapChain` → `CompositionSurfaceBrush`.

**Virtual desktop** (optional, `VirtualDesktop.IsSupported`): move app window to a new virtual desktop so the streamer's other desktop stays separate; close removes it.

**Shutdown**: window Closing → StopCapturing + Dispose (disposes monitoring & process services).

## 5. Threading / platform
- Everything effectively on UI thread: WinEvent callbacks and the safety loop (`await Task.Delay`) both run on the WPF UI thread; event handlers touch Composition from UI thread. `FrameArrived` runs on frame-pool thread (default pool created on UI thread w/ dispatcher queue → UI thread).
- Invite (`RemoteShareService`): one lock (`_gate`) for share and viewer state, never held while calling out. `FrameEncoded` (encoder thread) only stores the frame in a latest-wins slot; one sender loop per share (thread pool) calls `SendVideo`. Receive loop, connect tasks and the 200 ms view-state refresh run on the thread pool. Its events are raised in order from one background queue, never on the caller's thread: `InviteController` marshals them to the Dispatcher.
- Requires Windows 10 1903+ (Graphics Capture), CoreMessaging.dll, Composition desktop interop.
- App manifest: `asInvoker` — cannot capture elevated windows when not elevated.

## 6. DI details
`Domain/Extensions/ServiceConfiguration.cs`: `InjectService<…>` helpers switching on `ServiceLifetime` (default Scoped). Monitoring service gets a singleton `Dictionary<IntPtr,CapturableWindow>`. `Startup.ServiceProvider` is cached (built once). `IFocusBridge` is a singleton. `AddRemoteShare()` (needs `AddFocusBridge` and `AddProfiles`) registers `RemoteShareOptions` (from environment), `RegistryRemoteSharePolicy` and one `IRemoteShareService` singleton; resolving it opens nothing. In DEBUG builds `Startup` registers the fake instead when `CAPTURE_MANAGER_FAKE_INVITE=1`.

## 7. Interop surface (`Domain/Interop`, `Interfaces/I*Interop`)
`NativeMethods`: EnumWindows, GetWindowText, IsWindowVisible, GetWindowThreadProcessId, GetWindowRect, GetForegroundWindow, CreateDispatcherQueueController, CreateDirect3D11DeviceFromDXGIDevice, plus unused GDI (BitBlt, PrintWindow …). COM interfaces: `IGraphicsCaptureItemInterop`, `ICompositorDesktopInterop`, `ICompositorInterop`, `IDirect3DDxgiInterfaceAccess`, `IInitializeWithWindow`.

## 8. Dead / unused code
None known. Removed 2026-11-18 after checking for references: `Events/MonitoredWindowsEvents`, `Helpers/OperatingSystemHelper`, `Enums/OperatingSystemType`, `Entities/HexColor`, `Extensions/CommonExtensions`, `Extensions/WindowExtensions`, the commented-out tray registration in `Startup`. `Structs/RECT` stays: `NativeMethods.GetWindowRect` (picker thumbnails) uses it.

## 9. Project-level facts
- Logging: `Domain/Diagnostics` (`AppLog` static facade over `RollingFileLog`), crash handlers in `App/Helpers/CrashReporter`; see logging.md. No `Console.WriteLine` (WinExe).
- User-facing documentation is in two languages with the same structure: `README.md` (English) and `README.pt-BR.md` (Portuguese), linked to each other in their first lines. **Change both in the same commit.** UI labels stay in English in the Portuguese text (the app is not translated). `App/README.md` only points to the root README.
- README animations: `docs/images/<scene>.<en|pt>.gif` (scenes `focus`, `pause`, `web`; captions are baked in, hence one file per language). Regenerate with `bash .claude/scripts/demo-recorder/record.sh [scene ...]` (needs ffmpeg and Edge; scenes `focus`, `pause`, `web`, `stills`; `APP_EXE=<path>` records an installed app) after a visible UI change. GIFs are 1280 px wide with a PNG still of the same name; `stills` writes `app-live.png`, `app-standby.png`, `app-paused.png`; `tour` drives the app through UI Automation and writes `app-clean-view.png`, `settings-general.png`, `settings-focus.png`, `picker.png`, `profile-save.png`. The picker lists every open window of the machine, so `tour` types `ccm-demo` in its search box and refuses to take the picture if the title of any other open window is still readable in it. The recorder refuses to run while Capture Manager is open (it never kills it), waits until the app really shows or blanks before each step, and takes the focus back if another program steals it. The recorder (`ccm-demo`, WinForms) opens three demo windows with made-up content, starts the app with a profile bound to two of them, and draws each frame from `PrintWindow` pictures of those windows, the app window and a guest-mode Edge window: the screen is never captured. It takes the foreground while it runs (about 15 s per scene and language).
- Product record for design work: `PRODUCT.md` at the repo root (users, purpose, positioning, brand commitments, evidence, principles; written by `/impeccable init`, which requires that location) and `.impeccable/config.json` (workflow setting `buildPath`). Product truth only: no visual decisions. Keep it in step when ownership, audience or brand facts change.
- Product site: `site/` (React + MUI + Vite, published by `.github/workflows/pages.yml`), separate from the app and from `src/Web`; see site.md.
- Names (renamed from the old brand on 2026-12-07, clean break, decisions.md): code `CaptureManager.App` / `CaptureManager.Domain` / `CaptureManager.Domain.Tests`, web project `src/Web/CaptureManager.Web`. Machine footprint in one place, `Domain/Constants/AppIdentity`: id `andradev-io.capture-manager` = %AppData% data folder, Run value name, mutex `Local\andradev-io.capture-manager` (+ `.Show` event), and the Velopack `PACK_ID` in release.yml (install folder, uninstall key); policy key `SOFTWARE\Policies\andradev-io\capture-manager`. Repository URL: `App/Helpers/AppInfo.RepositoryUrl`.
- One solution: `src/CaptureManager.sln`. `.gitignore` covers `.vs/`, `.idea/`, `*.user`, `bin/`, `obj/`.
