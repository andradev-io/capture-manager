# Plan: macOS and Linux support

Status: **proposed, nothing started** (written 2026-12-04). Listed in [docs/roadmap.md](../docs/roadmap.md).

Asked by the owner: how hard it is to make the app work on Linux and macOS, and a plan for it.

## Answer in short

Hard. It is not a port: the parts that touch the operating system (window list, focus events, capture, drawing,
video encoding, hotkey, tray) are written against Windows APIs and must be written again for each system. What
carries over is the logic around them. On Linux under Wayland the core idea is only partly possible.

Every effort figure below is an estimate for one person, made by reading the code. None is measured, and nothing
here was built or run on macOS or Linux: this machine is Windows only.

## What the code depends on today

Counted on `main` (2026-12-04), `src/Domain` and `src/Presentation`, by the APIs each file uses.

| Depends on | Files | Where |
|---|---|---|
| Nothing of Windows (plain .NET) | about 35 | profiles (`Profiles/*`, `ProfileService`, `JsonProfileStore`), bridge (`FocusBridgeService`, `ViewerConnection`, `BridgePorts`, `RequestLimiter`, `StaticSiteResponder`), log (`AppLog`, `RollingFileLog`), `Hotkey` (the value, not the registration), `AnnexB`, `EncodedFrame`, interfaces |
| WinRT capture and composition | 9 | `WindowCaptureService`, `CaptureService`, `CaptureHelper`, `CaptureSessionPacing`, `CompositorHelper`, `Direct3D11Helper`, `WindowSnapshotHelper`, `CoreMessagingHelper`, `WinRtInteropHelper` |
| Direct3D 11 (SharpDX) and Media Foundation | 5 | `VideoStreamService`, `H264Encoder`, `Nv12Converter`, `MediaFoundationNative`, `IFrameTap` |
| user32 and friends (P/Invoke) | 5 | `NativeMethods`, `GlobalHotkey`, `WindowThumbnailProvider`, `DarkTitleBar`, plus `ForegroundWindowWatcher` and `CapturableWindowsMonitoringService` through `NativeMethods` |
| WPF | 17 | every window and dialog, theme, `App`, `CrashReporter`, `WindowsProcessServices` (in Domain) |
| WinForms, registry | 2 | `TrayIconController` (tray icon), `StartupRegistration` (start with Windows) |
| Velopack | 2 | `Program`, `UpdateService`: Velopack itself supports macOS and Linux |

Two things make the split harder than the table suggests:
- `CapturedWindows.xaml.cs` (688 lines) is the main window and also drives capture, focus fallback, pause and the
  bridge. That logic has to come out of the window before any second UI can reuse it.
- Windows are identified by `IntPtr` handle everywhere (`CapturableWindow.Handle`, the monitoring dictionary, the
  bridge message). Other systems use different identifiers (a number on macOS and X11, an opaque token on Wayland).

Carries over unchanged: the React web viewer (`src/Web`), the viewer protocol, the site, the profile file format.

## What each system offers

| Need | Windows (today) | macOS | Linux X11 | Linux Wayland |
|---|---|---|---|---|
| List windows | `EnumWindows` | `CGWindowListCopyWindowInfo`, ScreenCaptureKit `SCShareableContent` | `_NET_CLIENT_LIST` | not allowed for ordinary apps; per-compositor protocols only (wlroots `foreign-toplevel`, KDE), GNOME needs a shell extension |
| Know which window has focus | `SetWinEventHook` | `NSWorkspace` notifications give the app; the window needs the Accessibility permission | `_NET_ACTIVE_WINDOW` property events | same limit as listing |
| Capture one window | Windows Graphics Capture | ScreenCaptureKit (macOS 12.3+), needs the Screen Recording permission | XComposite + XShm, or a capture library | `xdg-desktop-portal` ScreenCast + PipeWire: the user picks each window in a system dialog |
| Draw frames in the app window | D3D11 swap chain on a Composition visual | Metal layer, or the UI toolkit's own drawing | OpenGL / Vulkan, or the toolkit | same |
| H.264 hardware encode | Media Foundation | VideoToolbox | VAAPI / NVENC, most simply through FFmpeg or GStreamer | same |
| Global hotkey | `RegisterHotKey` | Carbon `RegisterEventHotKey` or an event tap | `XGrabKey` | portal `GlobalShortcuts` (not on every desktop) |
| Tray icon | `NotifyIcon` | `NSStatusItem` | StatusNotifierItem (missing on stock GNOME) | same |
| Start at login | registry Run key | `SMAppService` / LaunchAgent | XDG autostart file | same |

Consequence for Wayland: "follow my focus between the windows I picked, without asking again" needs the window
list and focus events, which Wayland withholds on purpose. Expect a reduced mode there (the user shares windows
through the portal dialog and the app can only show them, switching by a rule the compositor allows), or support
limited to compositors that expose the needed protocols. This has to be tried before promising anything.

## Approach

One neutral core, one platform project per system, one UI. Windows keeps working at every step.

Target layout (names are proposals):

```
src/Core/CaptureManager.Core                 net10.0, no Windows reference
    Profiles, bridge, logging, hotkey value, focus-follow logic, pause / fallback state machine
    Abstractions: IWindowCatalog, IFocusWatcher, IWindowCapture, IFramePresenter, IVideoEncoder,
                  IGlobalHotkey, ITrayIcon, IStartupRegistration
src/Platforms/CaptureManager.Windows         today's WinRT / SharpDX / Media Foundation / user32 code
src/Platforms/CaptureManager.MacOS           ScreenCaptureKit, VideoToolbox, AppKit
src/Platforms/CaptureManager.Linux           X11 first; Wayland behind the same interfaces
src/Presentation/CaptureManager.App          one UI
```

Open decision, to settle in phase 0: the UI.
- **Avalonia** (recommended to try first): closest to WPF (XAML, same concepts), runs on the three systems, one
  code base. Risk: showing the captured frames inside an Avalonia window with low latency is not proven here, and
  MaterialDesign styles do not carry over (the theme is rewritten).
- **Keep WPF on Windows, native UI per system**: Windows untouched, but three UIs to maintain.

## Phases

Each phase ends with something that runs and with the docs updated. A phase does not start before the previous
one's exit condition holds.

### Phase 0: proofs before any commitment (1 to 2 weeks)
Throwaway programs, kept out of the product.
1. macOS: capture one window with ScreenCaptureKit from .NET, draw it in a window, encode with VideoToolbox, feed
   the existing web viewer. Measures: does it work from .NET at all (bindings), latency, CPU.
2. Linux X11: same with XComposite and a hardware encoder.
3. Linux Wayland: list what is possible on GNOME, KDE and one wlroots compositor (portal capture, focus, list).
4. UI: Avalonia window showing a 60 fps texture fed from native code, on Windows first.

Exit: a written go / no-go per system in `docs/decisions.md`, with the measured numbers. Needs a Mac and a Linux
machine (or VMs with GPU access) that the project does not have listed today.

### Phase 1: split the core out, on Windows only (3 to 6 weeks)
No new system yet. The app must behave exactly as before.
1. Characterization tests for what moves: focus follow, fallback modes, pause, profile rebind. Today only the
   profile logic has unit tests; the rest is covered by the UI Automation scripts.
2. Move the logic out of `CapturedWindows.xaml.cs` into a core class behind the abstractions.
3. Replace `IntPtr` window handles in core types by a neutral window id; keep the handle inside the Windows project.
4. Create `Core` (plain `net10.0`) and move the neutral files; create `Platforms/Windows` and move the rest.
5. `Domain` stops referencing WPF (`WindowsProcessServices` moves to the Windows project).

Exit: Windows build, all tests, both e2e scripts and one manual session pass; `Core` builds with no Windows target.

### Phase 2: one UI on Windows (3 to 5 weeks, only if phase 0 chose a shared UI)
Rebuild the four windows and the theme in the chosen toolkit, on Windows, against the core from phase 1.
Exit: feature parity with v2 on Windows, checked window by window against the e2e scripts (which need porting:
they drive WPF through UI Automation).

### Phase 3: macOS (4 to 8 weeks)
Window catalog, focus watcher, capture, presenter, encoder, hotkey, status-bar item, login item, permissions flow
(Screen Recording, Accessibility), signing and notarization, Velopack package, CI job on a macOS runner.
Exit: the three README scenes (focus, pause, web viewer) work on a Mac; privacy rule verified there (an unpicked
window never appears, in the app window or the web viewer).
Needs from the owner: a Mac, an Apple Developer account.

### Phase 4: Linux on X11 (3 to 6 weeks)
Same list as phase 3 with X11 APIs, AppImage or deb through Velopack, CI job on a Linux runner.
Exit: same as phase 3, on one named distribution and desktop.

### Phase 5: Linux on Wayland (size unknown)
Scope decided by phase 0. Likely a reduced mode, stated plainly in the app and the site.

## Total

Phases 1 to 4: roughly 13 to 25 weeks of one person, plus phase 0. Wayland on top. The spread is wide because the
two riskiest pieces (frame display in a shared UI, .NET bindings for ScreenCaptureKit and VideoToolbox) are unproven.

## Risks

- **Windows regressions** while splitting the core. The capture and stream code is delicate (see `known-issues.md`
  5a to 5g) and thinly tested. Mitigation: phase 1 changes structure only, with characterization tests first.
- **Privacy rule on new systems.** The product's promise is that unpicked windows never show. Each system needs
  its own proof, not an assumption carried over from Windows.
- **Wayland** may never reach parity.
- **Three systems to test** on every release, with no test machines today.
- **Permissions on macOS** change the first-run experience (two system prompts before anything works).

## Cheaper alternative

Skip phases 1 and 2. Leave the Windows app as it is and write a small separate macOS app that reuses only the
neutral files (profiles, bridge, web viewer) as a shared library. Faster to a first Mac version (estimate 5 to 9
weeks) and no risk to Windows; the price is two UIs and duplicated focus / pause logic to keep in step.

## Not decided

- Whether to do this at all, and in which order of systems.
- Shared UI or one UI per system.
- Which Linux distributions and desktops count as supported.
- Whether the web viewer alone (no native app window) is an acceptable first step on a new system.
