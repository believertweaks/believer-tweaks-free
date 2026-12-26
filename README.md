# Believer Tweaks Free

The free Windows optimizer for Fortnite players, with its full source code. Download the ready app at [believertweaks.com](https://believertweaks.com).

This repository is the code of **Believer Tweaks Free**. It is published so anyone can check what the app does with administrator rights before running it.

## What it does

| Page | What it does |
| --- | --- |
| Home | Shows your status and the next step to take. |
| PC Check | Finds setup mistakes that cost FPS: monitor refresh rate, cable, memory speed, graphics driver, disk space. |
| Tweaks | Twelve Windows settings: mouse acceleration off, Sticky Keys pop-ups off, the Believer power plan, Windows Game Mode, Xbox Game Bar recording off, background apps blocked, optimizations for windowed games, hardware-accelerated GPU scheduling, the high-performance GPU for Fortnite, Fortnite without fullscreen optimizations, Windows updates not shared with other PCs and Wi-Fi at maximum performance. The last two also switch together as the network preset "Stable". |
| Tweak Library | 85 more settings, each on its own switch: built-in apps, ads, privacy, Explorer and gaming. |
| Benchmark | Your real FPS in Fortnite (average, 1 % and 0.1 % lows, stutters), read from Windows' own DXGI frame events. Nothing touches the game. |
| Cleanup | Deletes temporary files, Fortnite logs and browser caches (never passwords or history). |
| Startup | Lists the apps that start with Windows, and turns them off or back on. |
| Fixes | One button each for a broken connection, sound, graphics driver, taskbar or damaged Windows files. It also finds settings that other tweak tools left behind. |
| Undo | Every tweak that is on, with the value it had before. Any of them can be undone. |

You can read every setting before you run anything: the twelve tweaks are in `src/BelieverTweaks.cs`, the library is in `src/Catalog.cs` and `src/CatalogMore.cs`. Before a value is changed, the old value is saved on your PC, so the change can be undone.

The app has no aim help, no macros and no input automation. It doesn't read or change the game's memory, and it doesn't touch the anti-cheat.

## What it sends, and what it doesn't

The app needs a free account, and you sign in with Discord or an e-mail and a password in your browser. It sends to `api.believertweaks.com`:

- an **install id**: the SHA-256 hash of a random number made on first start (`Device` in `src/Account.cs`). No hardware serials, no MAC addresses;
- the **PC name**, so you can see your PCs in your account;
- the **nickname** you choose, and a code if you enter one;
- the app's version.

It also loads your Discord picture from `cdn.discordapp.com`, and downloads an update from `believertweaks.com` when you choose to update.

There is no telemetry, no analytics and no ads. The app never uploads your files, and it never touches your browser logins or your Epic account. Your sign-in is stored encrypted for your Windows user (DPAPI).

## Build it yourself

You need Windows 10 or 11, which already includes the C# compiler from .NET Framework 4. You don't need Visual Studio.

1. Download this repository (**Code > Download ZIP**) and unpack it.
2. Double-click `Build.bat`.
3. Run `src\BelieverTweaksFree.exe`. It asks for administrator rights, because the tweaks change system settings.

To check the app without changing your settings, run `BelieverTweaksFree.exe --selftest`. It works on a test registry key and a test folder, and writes a report to `Documents\BelieverTweaks_selftest.txt`.

## Plus and Premium

The paid app has more tweaks, NVIDIA driver settings, a bottleneck analysis, a latency test and Game Mode. Its code isn't in this repository.

## Support

Join the [Discord server](https://discord.gg/Vrp37z7Egp) for help or to report a bug. To report a security problem, write to support@believertweaks.com.

## License

GPL-3.0, see `LICENSE`. The Believer Tweaks name and logo are not part of the license: please give your own version another name.

The Poppins font in `src/fonts` is by the Poppins Project Authors and is licensed under the SIL Open Font License 1.1, see `src/fonts/OFL-Poppins.txt`.

Not affiliated with or endorsed by Epic Games. Fortnite is a trademark of Epic Games, Inc.
