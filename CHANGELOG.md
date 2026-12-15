# Changelog

All notable changes to Wakeful are listed here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.1.1] - 2026-12-15

### Added

- Turn on / Turn off button next to the status in the settings window. It works at once, without Save.
- Apply button in the settings window: saves without closing, so the status updates straight away.
- The tray menu marks the running "Keep awake for" choice and shows the time left, for example "Active (12 min left)".

### Fixed

- Changing the mode from the tray menu while the settings window was open could be undone by saving the window.

## [0.1.0] - 2026-12-12

First version.

### Added

- Three modes: System only, System + display, and Simulate activity.
- Simulate activity presses F15 or nudges the mouse 1 pixel, only while you're idle.
- Quick timers from 15 minutes to 4 hours, plus "Until a specific time".
- Weekly schedule with weekdays and start and end times, including overnight.
- Optional pause when the battery is low.
- Tray icon that shows active, waiting and idle, with a countdown in the tooltip.
- Settings window with a live status line.
- Start with Windows, start minimized, activate on launch, and notifications.
- Per-user installer that never needs admin rights. It offers to close a running copy and keeps
  your settings and startup choice.
