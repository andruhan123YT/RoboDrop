# RoboDrop

![Demo](demo.gif)

Move 12,000 files between drives in just 8 seconds instead of 45 seconds.

Right-drag folders and files, pick **Move here (RoboDrop)** or **Copy here (RoboDrop)** from the context menu. Same gesture you already use.

## How it works

Explorer's copy engine doesn't parallelize. RoboDrop wraps `robocopy /MT` (the tool Windows admins use for bulk transfers) in a progress window with the same drag-and-drop UX.

**Measured on NVMe → NVMe:**

| Files | Size | Explorer | RoboDrop | 
|-------|------|----------|----------|
| 40,000 | 1.3 GB | 255s | 33s |
| 12,000 | 3.0 GB | 45s | 8s |
| 8 | 3.0 GB | 4s | 4s |

Speed gain comes from file count. Large files hit the disk either way.

## When to use it

**Between drives:** 7-8x faster on many small files.  
**Same drive (move):** Instant for both — RoboDrop detects this and uses direct rename.  
**Few large files:** No difference.

## Install

Grab the installer or portable `.zip` from [Releases](../../releases).

Portable: extract and run `INSTALL.cmd`.

## Build from source

Requires Visual Studio 2019+ or [Build Tools](https://visualstudio.microsoft.com/downloads/) with "Desktop development with C++" workload.

```cmd
build.cmd
regsvr32 RoboDropShell.dll
```

Compiles both the C# executable and C++ shell extension.

## Uninstall

`UNINSTALL.cmd` or use Windows Settings.

## License

Apache 2.0
