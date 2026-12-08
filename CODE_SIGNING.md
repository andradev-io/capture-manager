# Code signing policy

## Status

No release is signed yet. Signing is being set up with a Certum Open Source Code Signing certificate, issued to the maintainer as an individual; the certificate is not issued yet, so no release is signed: the release candidate v1.0.0-rc1 is published unsigned. This page describes the policy that will apply once releases are signed.

Signed files will show the publisher "Open Source Developer" followed by the maintainer's name.

A later move to a SignPath Foundation certificate is possible; its terms would then require an attribution line on this page. It is not used today.

## Team roles

This is a one-maintainer project, under the [andradev-io](https://github.com/andradev-io) organisation.

- Committers and reviewers: Vinicius Andrade ([dev-vinicius-andrade](https://github.com/dev-vinicius-andrade))
- Approvers: Vinicius Andrade ([dev-vinicius-andrade](https://github.com/dev-vinicius-andrade))

Outside contributions come by pull request and are reviewed by the maintainer before they are merged.

## What gets signed

Only binaries built by the public GitHub Actions release workflow ([`.github/workflows/release.yml`](.github/workflows/release.yml)) from this repository's source, at the commit of the release tag. The signing key is kept by the certificate authority and can only be used from the maintainer's computer, so the workflow builds and the maintainer signs: [`packaging/sign-release.ps1`](packaging/sign-release.ps1) downloads the workflow's build, checks it comes from the tag's commit, signs, verifies the signatures and publishes the release. Each release is signed and approved by hand.

## Privacy policy

See [PRIVACY.md](PRIVACY.md). In short: no accounts, telemetry or analytics; the program contacts GitHub to check for updates (this can be turned off in Settings); other network use starts only when you press Invite.

## Third-party components

Licences of the components that ship with the program are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The Invite feature (in the release candidate v1.0.0-rc1, unsigned) uses SIPSorcery, whose licence is BSD-3-Clause with an additional use restriction; that licence is not OSI-approved. The README's "Licence notice" describes it.
