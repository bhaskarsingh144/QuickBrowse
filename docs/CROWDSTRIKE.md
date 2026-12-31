# CrowdStrike / EDR notes (QuickBrowse)

QuickBrowse is an unsigned WinForms edge app built with `csc.exe` into `bin\`. CrowdStrike often scores that shape. **Do not disable or bypass CrowdStrike.** Authenticode signing plus a Program Files install is the durable fix.

## Allowlist targets

| Item | Why EDR may score it |
| --- | --- |
| `QuickBrowse.exe` from repo `bin\` | Unsigned .NET Framework exe |
| Startup `QuickBrowse.lnk` | Sign-in persistence (off by default; user enables in the app menu) |
| `WmiMonitorBasicDisplayParams` | EDID diagonal for display scaling |

## What this build changed

- Start with Windows defaults **off**. First run no longer writes a Startup shortcut.
- Shortcuts use in-process `IShellLink`, not `WScript.Shell`.
- Relaunch and crash-restart use `Process.Start` of QuickBrowse (`--wait-pid`) instead of hidden `cmd.exe`.

## Expected local APIs

- Per-monitor WinForms, virtual-desktop pin COM, `ShowWindow` restore after Win+D
