# Signing runner

Scripts for the self-hosted GitHub Actions runner (label `signing`) that packs,
signs and publishes a release when the repository variable
`RUNNER_SIGNING=true` (job `sign` of `.github/workflows/release.yml`).

The runner is a small Linux container that only makes outbound connections.
It signs with the owner's Certum "Open Source Code Signing in the cloud"
certificate through [`ssign`](https://github.com/Le-Syl21/ssign), an
unofficial client for Certum's SimplySign service. The private key never
leaves Certum; the container holds a session token for 15 minutes at a time,
in RAM, and only after the owner logs in with a one-time code from the phone.

| File | Installed as | Run by | Does |
|------|--------------|--------|------|
| `sign-login` | `/usr/local/bin/sign-login` | owner, as root | asks e-mail and one-time code, opens the session, starts the runner, schedules `sign-logout` after 15 minutes |
| `sign-logout` | `/usr/local/bin/sign-logout` | timer, or owner as root | stops the runner, removes the session |
| `cm-sign` | `/usr/local/bin/cm-sign` | the workflow (`vpk --signTemplate`) | `--check [seconds]`: is a session open; `FILE...`: sign in place |

## Releasing with it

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
4. The three scripts of this folder to `/usr/local/bin`, mode 755, with LF
   line endings.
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
  can sign as the owner. The runner is therefore stopped outside the
  15-minute window, the job runs only for tag pushes behind the `release`
  environment, and nothing else should use the label `signing`.
- A login is good for about 16 minutes (measured once); the scripts use 15.
- The account e-mail is kept out of the job log (`cm-sign` masks it); the
  certificate subject is not printed by the verify step.
