# ADR-0020 — Anonymous daily update check

**Status:** Accepted
**Date:** 2027-01-01
**Related:** ADR-0010 (privacy), ADR-0016 (distribution)

## Context

Beam ships through GitHub releases and has no store that updates it. Users had no way to learn
about a fix except by visiting the repository. Until now Beam made no network request at all.

## Decision

- One minute after start and then once a day, ask GitHub's public API for the latest release.
  After a failure, try again in an hour.
- When it is newer, show one line in the tray menu. No balloon: the user may be presenting.
- The line opens the releases page. Beam never downloads or installs anything by itself.
- On by default, with a switch under *Settings → General* (`CheckForUpdates`). Off means Beam
  makes no network request.

## Consequences

- GitHub sees the user's IP address, as with any visit to the site. The request carries nothing
  else about the user: no version, settings, or machine details. This is not telemetry, so
  ADR-0010 still holds.
- The address that opens is fixed in the code. The response only supplies a version number, and
  anything that is not a plain `x.y.z` is ignored.

## Alternatives considered

| Alternative | Why rejected |
|---|---|
| Off by default | Those who need the fix most would never find the switch |
| Automatic download and install | Releases are unsigned, and a restart could interrupt a talk |
