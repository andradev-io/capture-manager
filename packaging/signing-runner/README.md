# Signing runner

Scripts for the self-hosted GitHub Actions runner (label `signing`) that packs,
signs and publishes a release when the repository variable
`RUNNER_SIGNING=true` (job `sign` of `.github/workflows/release.yml`).

The runner is a small Linux container that only makes outbound connections.
It signs with the owner's Certum "Open Source Code Signing in the cloud"
certificate through [`ssign`](https://github.com/Le-Syl21/ssign), an
unofficial client for Certum's SimplySign service. The private key never
leaves Certum; the container holds a session token for 15 minutes at a time,
in RAM. A session is opened in one of two ways:

- **Hands-off** (`cm-sign-auto`, the owner's choice since 2026-12-14): the
  SimplySign one-time-code seed is stored in the container. A release needs
  the tag push and the approval on GitHub, nothing in the container.
- **By hand** (`sign-login`, when no seed is stored): the owner types the
  e-mail and a one-time code from the phone before approving.

| File | Installed as | Run by | Does |
|------|--------------|--------|------|
| `sign-login` | `/usr/local/bin/sign-login` | owner, as root | asks e-mail and one-time code, opens the session, starts the runner, schedules `sign-logout` after 15 minutes |
| `sign-logout` | `/usr/local/bin/sign-logout` | timer, or owner as root | stops the runner, removes the session |
| `cm-sign` | `/usr/local/bin/cm-sign` | the workflow (`vpk --signTemplate`) | `--check [seconds]`: is a session open; `FILE...`: sign in place |
| `cm-sign-auto` | `/usr/local/sbin/cm-sign-auto` | root | `seed` / `forget`: owner stores or deletes the seed; `open` / `close`: job `sign` through sudo; `watch`: timer |
| `cm-sign-watch.service`, `.timer` | `/etc/systemd/system/` | systemd, every 2 minutes | `cm-sign-auto watch` |
| `cm-sign.sudoers` | `/etc/sudoers.d/cm-sign` (mode 440) | sudo | lets `signer` run `cm-sign-auto open` and `close` only |

## Releasing with it, hands-off

1. Push the tag. Job `release` builds on GitHub; job `sign` waits for approval
   of the `release` environment.
2. Approve it on the run page. Within two minutes the runner comes online,
   the job opens a session, packs, signs, verifies and publishes, and the
   runner goes offline again.

How it works: `cm-sign-auto watch` asks GitHub's public API (no token) every
two minutes whether a run of `release.yml` for a `v*` tag push has a job
`sign` that is queued or running (a job still waiting for approval does not
count). Only then is the runner started; with none, it is stopped.
`cm-sign-auto open` asks the same question before it logs in, so a job that
reached the runner any other way gets no session. The seed is readable only
by the user `cmseed`; the runner's user `signer` gets the session, never the
seed.

Storing the seed (owner, as root in the container): `cm-sign-auto seed`, then
`cm-sign-auto open` to test it and `cm-sign-auto close`. Removing it:
`cm-sign-auto forget`.

## Releasing with it, by hand (no seed stored)

1. Push the tag. Job `release` builds on GitHub; job `sign` waits for approval
   of the `release` environment.
2. In the container, as root: `/usr/local/bin/sign-login`. Type the SimplySign
   e-mail and the current 6-digit code.
3. Approve the `release` environment on the run page, within a few minutes.
   Job `sign` refuses to start with less than 7 minutes of session left.
4. The job packs, signs (4 signatures), verifies and publishes in about two
   minutes. `sign-logout` runs by itself 15 minutes after the login.

If the session ran out, run `sign-login` again and re-run job `sign`.
Fallback without the runner: set `LOCAL_SIGNING=true` and use
`packaging/sign-release.ps1` on a Windows PC.

## Building the container

Debian 13, unprivileged, 2 cores, 2 GB RAM, 8 GB disk, no inbound
connections, outbound to the internet only. As root unless said otherwise:

1. Packages: `apt-get install ca-certificates git curl jq unzip zip
   osslsigncode libicu76 rustup cmake gcc g++ make pkg-config perl`, and a
   user `signer`.
2. `ssign`, built from a pinned tag (as `signer`): `rustup toolchain install
   stable --profile minimal`, `git clone --depth 1 --branch v0.1.12
   https://github.com/Le-Syl21/ssign`, `cargo build --release --locked`, then
   install `target/release/ssign` to `/usr/local/bin/ssign`. Debian 13's own
   `rustc` (1.85) is too old for its lock file.
3. A throwaway Windows exe for the login probe at
   `/usr/local/share/cm-sign/probe.exe` (any small PE file; it is signed in a
   temporary copy at each login and thrown away).
4. `cm-sign`, `sign-login`, `sign-logout` to `/usr/local/bin` (mode 755),
   `cm-sign-auto` to `/usr/local/sbin` (755), `cm-sign.sudoers` to
   `/etc/sudoers.d/cm-sign` (440, package `sudo`), the two units to
   `/etc/systemd/system`, then `systemctl enable --now cm-sign-watch.timer`.
   All with LF line endings.
5. .NET and vpk (as `signer`): `dotnet-install.sh --channel 10.0
   --install-dir ~/.dotnet`, then `dotnet tool install --global vpk --version
   <VPK_VERSION of release.yml>`. Job `sign` fails when the versions differ.
6. GitHub Actions runner (as `signer`, in `~/actions-runner`): download and
   check the SHA256 from the runner's release page, `bin/installdependencies.sh`
   as root, then `./config.sh --url https://github.com/<owner>/<repo> --labels
   signing --name signing --unattended --token <registration token>` (the
   owner types the token), `./svc.sh install signer` as root, and
   `systemctl disable` the created `actions.runner.*.service`: only
   `sign-login` starts it.

## What to know

- `ssign` is not a Certum product. It may stop working when Certum changes
  its service; the Windows fallback above does not depend on it.
- While a session is open, anything that runs as `signer` in the container
  can sign as the owner. The runner is therefore online only around an
  approved `sign` job (or a `sign-login` window), the job runs only for tag
  pushes behind the `release` environment, and nothing else should use the
  label `signing`.
- With the seed stored, root in the container (or on its host) can sign as
  the owner at any time, without the phone. That is the price of hands-off
  releases; `cm-sign-auto forget` takes it back, and a leaked seed is only
  cured by resetting the SimplySign enrolment at Certum.
- A login is good for about 16 minutes (measured once); the scripts use 15.
- The account e-mail is kept out of the job log (`cm-sign` masks it); the
  certificate subject is not printed by the verify step.
