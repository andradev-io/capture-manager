# Code signing policy

## Status

Releases up to and including v2.0.0 are not signed. Code signing is being set up and the signing service is not chosen yet (candidates: SignPath Foundation, Azure Artifact Signing); this page describes the policy that will apply once releases are signed.

## Attribution

If the SignPath Foundation certificate is used, its terms require this line, and it will then appear here and on the project's home page:

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

It is not yet true of any release.

## Team roles

This is a one-maintainer project, under the [andradev-io](https://github.com/andradev-io) organisation.

- Committers and reviewers: Vinicius Andrade ([dev-vinicius-andrade](https://github.com/dev-vinicius-andrade))
- Approvers: Vinicius Andrade ([dev-vinicius-andrade](https://github.com/dev-vinicius-andrade))

Outside contributions come by pull request and are reviewed by the maintainer before they are merged.

## What gets signed

Only binaries built by the public GitHub Actions release workflow ([`.github/workflows/release.yml`](.github/workflows/release.yml)) from this repository's source. Each release signing request is approved by hand.

## Privacy policy

See [PRIVACY.md](PRIVACY.md). In short: no accounts, telemetry or analytics; the program contacts GitHub to check for updates (this can be turned off in Settings); other network use starts only when you press Invite.

## Third-party components

Licences of the components that ship with the program are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The Invite feature (not in any release yet) uses SIPSorcery, whose licence is BSD-3-Clause with an additional use restriction; that licence is not OSI-approved. The README's "Licence notice" describes it.
