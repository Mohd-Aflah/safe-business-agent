# Changelog

What changed in this project, newest first. The layout follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

No version has been released yet. The earlier entries are taken from the commits and listed by the day of each commit.

## Unreleased

### Added

- Tests for a daily total that is reached exactly, an approval in its last moment, and a copy of a request that arrives while the first is still being paid
- Tests for refund calls at the limits of the reader and just past them, and for text that is trimmed and has a longest length
- A test that a reply the gate refused does not end the turn
- Page tests for the day in India, the wording of each tool and the 95% range
- `CHANGELOG.md`, `CONTRIBUTING.md` and `SECURITY.md`

### Fixed

- An amount followed by a line break is no longer read as an amount

## 2026-12-31

### Added

- A research paper about this project, linked from the documentation

### Changed

- The project has its own look and new pictures

## 2026-12-30

### Changed

- The site is rebuilt as an operations console with its documentation inside
- The site is uploaded and published in separate jobs
- Generated documentation pages are left out of the search for repeated code

## 2026-12-29

### Added

- The refund gate, the attack experiment and the receipt book page

### Changed

- The rule for unreadable calls is named clearly
- The test workflow is read-only, and the page builds are explained
- The packages of the page are installed without scripts
- The links go to the project's own address

### Fixed

- A test
- Every failed request is handled on the page
- Both form buttons have an explicit type
