# Code signing policy

## Status

Releases are signed since v1.0.0 (2026-12-14) with a Certum Open Source Code Signing certificate, issued to the maintainer as an individual and valid until 2027-12-09. The release candidate v1.0.0-rc3 is signed too; v1.0.0-rc1 is not.

Signed files show the publisher "Open Source Developer" followed by the maintainer's name.

A later move to a SignPath Foundation certificate is possible; its terms would then require an attribution line on this page. It is not used today.

## Team roles

This is a one-maintainer project, under the [andradev-io](https://github.com/andradev-io) organisation.

- Committers and reviewers: Vinicius Andrade ([dev-vinicius-andrade](https://github.com/dev-vinicius-andrade))
- Approvers: Vinicius Andrade ([dev-vinicius-andrade](https://github.com/dev-vinicius-andrade))

Outside contributions come by pull request and are reviewed by the maintainer before they are merged.

## What gets signed

Only binaries built by the public GitHub Actions release workflow ([`.github/workflows/release.yml`](.github/workflows/release.yml)) from this repository's source, at the commit of the release tag. The signing key is kept by the certificate authority (Certum's cloud signing service); it is never in the repository or in GitHub. The workflow builds on a GitHub-hosted runner, then its job `sign` runs on a self-hosted runner that the maintainer operates and that only takes jobs of this repository: it packs the build of the tag's commit, signs, verifies every signature and timestamp, and publishes the release. That job runs only for a pushed release tag, never for a pull request, and waits in the GitHub environment `release` until the maintainer approves it: each release is approved by hand. The runner logs in to the signing service by itself for an approved job; how it is built is described in [`packaging/signing-runner/README.md`](packaging/signing-runner/README.md). [`packaging/sign-release.ps1`](packaging/sign-release.ps1), which signs on the maintainer's computer instead, is kept as a fallback.

## Privacy policy

See [PRIVACY.md](PRIVACY.md). In short: no accounts, telemetry or analytics; the program contacts GitHub to check for updates (this can be turned off in Settings); other network use starts only when you press Invite.

## Third-party components

Licences of the components that ship with the program are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The Invite feature (a preview, in the program since v1.0.0) uses SIPSorcery, whose licence is BSD-3-Clause with an additional use restriction; that licence is not OSI-approved. The README's "Licence notice" describes it.
