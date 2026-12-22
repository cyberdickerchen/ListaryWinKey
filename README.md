# ListaryWinKey

Open [Listary](https://www.listary.com/) by pressing the **Windows key on its own**, the way you'd open the Start menu. Win+E, Win+D and every other Windows shortcut keep working.

This is a maintained rewrite of [KevinWang15/ListaryWithWinKey](https://github.com/KevinWang15/ListaryWithWinKey), with an installer and fixes for the ways the original could stop working. It's an unofficial helper and isn't affiliated with Listary.

## Install

1. Download `ListaryWinKey-Setup-x.y.z.exe` from [Releases](../../releases/latest) and run it. It needs administrator rights.
2. In Listary, open **Options → Hotkeys** and set the hotkey that shows Listary (**Show Listary**, or **Show Listary toolbar** in older versions) to **Ctrl+Shift+Alt+Win+F** (press all five keys together).
3. Press the Windows key.

ListaryWinKey starts automatically for every user who signs in. To uninstall, use **Settings → Apps**.

> The installer isn't code-signed, so Windows SmartScreen may warn about it. Choose **More info → Run anyway**, or build it yourself (see below). Each release lists SHA-256 checksums in `SHA256SUMS.txt`.

If you used the original ListaryWithWinKey, stop it and remove it from startup first. Otherwise both send the hotkey and cancel each other out. The installer warns you if it finds the original running.

## How it works

A low-level keyboard hook watches for a Windows key that is pressed and released with nothing else in between. When that happens, ListaryWinKey:

1. holds back the key release and sends an unassigned "mask" key, so Windows doesn't open the Start menu, then
2. sends Listary's hotkey, **Ctrl+Shift+Alt+Win+F**.

What happens on a second press is up to Listary. In Listary 6, pressing the hotkey while the launcher is open switches to File Search.

**Changed your mind?** If you press Win once more within 5 seconds without typing anything in File Search, ListaryWinKey closes File Search and brings the launcher back. (This recognises Listary 6's windows by title; with other versions it simply doesn't kick in.)

**Remote Desktop.** While a full-screen Remote Desktop Connection window is active, ListaryWinKey on your own PC does nothing, and the Windows key goes to the remote PC. To open Listary there, install ListaryWinKey on the remote PC too. This assumes Remote Desktop's default keyboard setting, which sends Windows key combinations to the remote PC only in full screen.

ListaryWinKey runs as administrator (through a Task Scheduler task) so that it also works while an elevated window is focused. It doesn't use the network, and it never records keystrokes: it only checks whether each key is a Windows key. The whole program is about 900 lines, including comments, in [`src/`](src).

## Changes from the original

**Reliability**
- **Recovers if Windows drops the hook.** Windows silently removes a keyboard hook whose callback is ever too slow, after which the original keeps running but does nothing. ListaryWinKey reinstalls its hook every 15 seconds and after sleep or unlock. The hook callback does almost nothing, and the process runs at above-normal priority, which makes a timeout less likely in the first place.
- **Startup task for every user.** It covers everyone who signs in, not just the user who set it up, and runs at normal rather than below-normal priority. As with the original, it also starts on battery and has no time limit.
- **Setup errors are logged and retried** instead of leaving a process that silently does nothing.

**Behaviour**
- Both Windows keys work, not just the left one.
- In a full-screen Remote Desktop window, the Windows key is left to the remote PC, so ListaryWinKey can run on both (see above).
- A quick third press undoes an accidental switch to Listary 6's File Search (see above).
- Only key presses count as "something else pressed". The original also counted key releases, so a key you were still letting go of could cancel the Win press.
- Holding Ctrl, Shift or Alt before pressing Win doesn't trigger Listary.
- Keys are sent in one atomic `SendInput` batch with correct scan codes, so other keystrokes can't slip into the middle of the hotkey.
- If sending fails, the Windows key is always released, so it can't get stuck.

**Security**
- Installs to `Program Files`, which only administrators can change. The program starts with admin rights, so a copy in a user-writable folder could be swapped for something else and run as admin at the next sign-in.

## Options

| Option | |
|---|---|
| `--hotkey <keys>` | Hotkey to send, e.g. `--hotkey Ctrl+Alt+Space`. Default `Ctrl+Shift+Alt+Win+F`. To change it permanently, add it to the **ListaryWinKey** task's action in Task Scheduler. |
| `--stop` | Stop the running copy (also in the Start menu). |
| `--version` | Show the version. |

## Troubleshooting

- **The Windows key opens the Start menu.** ListaryWinKey isn't running. Use **Start ListaryWinKey** in the Start menu, or check the **ListaryWinKey** task in Task Scheduler.
- **Nothing happens.** Check that Listary's **Show Listary** hotkey is Ctrl+Shift+Alt+Win+F.
- **Listary opens and closes immediately.** Two copies are sending the hotkey. Usually that's the original ListaryWithWinKey still running.
- **Log:** `%LOCALAPPDATA%\ListaryWinKey\ListaryWinKey.log` records start, stop and errors, never keystrokes.

## Build from source

Windows 10/11 has everything you need to build the program, because it uses the C# compiler included with the .NET Framework. The installer step also needs [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
.\build.ps1 -Version 1.0.0
```

Output goes to `dist\`: the installer, a portable zip and `SHA256SUMS.txt`. Pushing a tag such as `v1.0.1` builds and publishes a release through GitHub Actions.

## Credits and license

MIT License, see [LICENSE](LICENSE). Based on [ListaryWithWinKey](https://github.com/KevinWang15/ListaryWithWinKey) by KevinWang15, whose keyboard hook code came from Scott Hanselman's [BabySmash](https://github.com/shanselman/babysmash).
