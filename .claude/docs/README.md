# Docs index

Source of truth for agents. Update when code changes.

| Doc | Content |
|-----|---------|
| [architecture-map.md](architecture-map.md) | Projects, components, runtime flows, threading, DI, interop |
| [known-issues.md](known-issues.md) | Bugs, fragilities, resilience gaps, ordered by priority |
| [decisions.md](decisions.md) | Design decisions and rationale (append-only log) |
| [release-and-distribution.md](release-and-distribution.md) | CI, tag-driven release, winget/choco packaging, auto-update status |
| [web-ui.md](web-ui.md) | React web UI (`src/Web`), served by the app; focus-bridge protocol, build, limits |
| [profiles.md](profiles.md) | Saved window profiles: rule model, storage, service, privacy |
| [logging.md](logging.md) | File log (`AppLog`, rotation, privacy rule) and crash handlers |
| [stream-testing.md](stream-testing.md) | Stream rig (`.claude/scripts/streamrig`): how latency / fps / viewers / encoders are measured, results, open points |
| [site.md](site.md) | Product site (`site/`, GitHub Pages): stack, identity, structure, content files, publishing steps |
| [e2e-testing.md](e2e-testing.md) | UI-Automation e2e script (`.claude/scripts/e2e-focus.ps1`) for focus/fallback behaviour, gotchas |
| [remote-share-poc.md](remote-share-poc.md) | Proofs of concept for sharing by link (`.claude/scripts/remote-share-poc`): web viewer behind a tunnel, and WebRTC peer to peer (chosen direction); what was measured, what is missing |
| [invite.md](invite.md) | Invite (share by link, WebRTC), app side: components, flow, settings, environment, policy, logging, tests |
| [invite-worker.md](invite-worker.md) | Invite hand-shake Worker and viewer page (`src/Remote/invite-worker`): routes, storage / logging rules, limits, local run, deploy steps |
| [roadmap.md](roadmap.md) | Larger planned work, one row per item with status and a link to its plan in `.claude/plans/` |

## Maintenance rule
Each feature/change: check these docs, edit or add. New topic -> new file + row here. Keep `known-issues.md` current: remove items when fixed (note in `decisions.md` if the fix changed design).
