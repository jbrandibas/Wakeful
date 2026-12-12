---
name: Bug report
about: Something doesn't work the way it should
title: ""
labels: bug
---

**What happened?**

**What did you expect to happen?**

**Steps to reproduce it**

1.
2.
3.

**Your setup**

- Wakeful version (right-click the tray icon, then About):
- Which download (installer, standalone zip, or the one that needs .NET 10):
- Windows version (press Win+R and run `winver`):
- Mode (System only, System + display, or Simulate activity):
- Laptop or desktop, and plugged in or on battery:

**If the PC went to sleep or the screen turned off**

While Wakeful is active, run `powercfg /requests` in PowerShell as administrator and paste the
result here.

**Log**

Paste the lines from around the time it happened. The log is at
`%LOCALAPPDATA%\Wakeful\logs\wakeful.log`. It can include folder paths with your Windows user name,
so check it before you post.
