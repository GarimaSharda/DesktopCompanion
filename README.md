# Garima Desktop Companion

Garima is a small, silent Windows desktop companion made as a gift. She sits cross-legged and dozes off, or gets up for a short stroll and kicks a pebble. Click her to see her bounce with a **“Yay!”** or blush and say **“I miss you.”**

## Install on Windows

1. If you received `Garima-for-Windows.zip`, extract it.
2. Open `GarimaSetup.exe` and confirm the installation.
3. Garima opens near the bottom-right corner of the desktop on first launch. To reopen her later, search for **Garima** in the Start menu.

The installer is unsigned, so Windows may show a publisher warning. Once installed, Garima runs offline.

## Use Garima

| Action | What to do |
| --- | --- |
| See a reaction | Click Garima. Her two reactions alternate, with a dialogue bubble and no audio. |
| Move her | Drag the character. She remembers where you left her. |
| Hide or show her | Right-click Garima or her Windows system tray icon and choose **Hide** or **Show**. You can also double-click the tray icon. |
| Open at sign-in | Right-click and enable **Start with Windows**. Turn the same setting off to stop automatic launch. |
| Close for now | Right-click and choose **Quit**. Reopen Garima from the Start menu. |
| Uninstall | Quit Garima, then open **Settings → Apps**, find **Garima Desktop Companion**, and choose **Uninstall**. |

Garima pauses her idle animations when hidden, when Windows is locked, or when Windows Energy Saver is on. Click reactions remain available in Energy Saver while she’s visible.

## Build from source

You’ll need 64-bit Windows with the .NET Framework 4.x compiler and WPF assemblies. The scripts use the compiler in the Windows .NET Framework folder. Run these commands from the repository root.

```powershell
# Build and run the standalone app
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
.\DesktopCompanion.exe

# Build the shareable installer
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Package.ps1

# Put the installer in a ZIP for sharing
Compress-Archive -LiteralPath .\GarimaSetup.exe -DestinationPath .\Garima-for-Windows.zip -Force
```

Quit the standalone app before rebuilding it in place. The installer and ZIP are generated files.

## Performance and testing

On the development laptop, the visible app used about **67 MiB of RAM** and averaged **0.78% of total CPU** during a 32-second sample on battery with Energy Saver off. Battery drain was not measured.

Local testing covered installation, Start menu launch, single-instance behavior, running the registered startup command directly, and uninstall cleanup. A fresh Windows sign-in and installation on a second laptop remain untested.
