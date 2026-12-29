# Believer Tweaks Free

The free Windows optimizer for Fortnite players, with its full source code. Download the ready app at [believertweaks.com](https://believertweaks.com).

This repository is the code of **Believer Tweaks Free**. It is published so anyone can check what the app does with administrator rights before running it.

## What it does

| Page | What it does |
| --- | --- |
| Home | Shows your status and the next step to take. |
| PC Check | Finds setup mistakes that cost FPS: monitor refresh rate, cable, memory speed, graphics driver, disk space. |
| Tweaks | Every setting on its own card with a switch. Twelve basic ones: mouse acceleration off, Sticky Keys pop-ups off, the Believer power plan, Windows Game Mode, Xbox Game Bar recording off, background apps blocked, optimizations for windowed games, hardware-accelerated GPU scheduling, the high-performance GPU for Fortnite, Fortnite without fullscreen optimizations, Windows updates not shared with other PCs and Wi-Fi at maximum performance. The last two also switch together as the network preset "Stable". |
| Tweaks, more | 88 more settings on the same page: built-in apps, ads, privacy, Explorer and gaming. |
| Game Mode | While Fortnite runs, background apps get a lower processor priority and the game a higher one (that part has its own switch). Everything is put back when the game closes. |
| Benchmark | Your real FPS in Fortnite (average, 1 % and 0.1 % lows, stutters), read from Windows' own DXGI frame events. Nothing touches the game. |
| Cleanup | Deletes temporary files, Fortnite logs and browser caches (never passwords or history). |
| Startup | Lists the apps that start with Windows, and turns them off or back on. |
| Fixes | One button each for a broken connection, sound, graphics driver, taskbar or damaged Windows files. It also finds settings that other tweak tools left behind. |
| DNS | Measures how fast seven public DNS servers and your own one answer, switches with one click and puts your old servers back with another. |
| Resources | Opens tools of Windows, and the download pages of driver and app makers in your browser. The app downloads nothing from there itself. |
| Undo | Every tweak that is on, with the value it had before. Any of them can be undone. |

You can read every setting before you run anything: the twelve tweaks are in `src/BelieverTweaks.cs`, the library is in `src/Catalog.cs` and `src/CatalogMore.cs`. Before a value is changed, the old value is saved on your PC, so the change can be undone.

The app has no aim help, no macros and no input automation. It doesn't read or change the game's memory, and it doesn't touch the anti-cheat.

## What it sends, and what it doesn't

The app needs a free account, and you sign in with Discord or an e-mail and a password in your browser. It sends to `api.believertweaks.com`:

- an **install id**: the SHA-256 hash of a random number made on first start (`Device` in `src/Account.cs`). No hardware serials, no MAC addresses;
- the **PC name**, so you can see your PCs in your account;
- the **nickname** you choose, and a code if you enter one;
- the app's version;
- your **stars and words**, only when you rate the app and press the button.

It also loads your Discord picture from `cdn.discordapp.com`, and downloads an update from `believertweaks.com` when you choose to update.

When you open the page DNS, the app asks Cloudflare, Google, Quad9, NextDNS, OpenDNS, AdGuard, Control D and your own DNS server for the same six well-known names, to measure the answer time. We don't receive these requests or the results.

There is no telemetry, no analytics and no ads. The app never uploads your files, and it never touches your browser logins or your Epic account. Your sign-in is stored encrypted for your Windows user (DPAPI).

## Build it yourself

You need Windows 10 or 11, which already includes the C# compiler from .NET Framework 4. You don't need Visual Studio.

1. Download this repository (**Code > Download ZIP**) and unpack it.
2. Double-click `Build.bat`.
3. Run `src\BelieverTweaksFree.exe`. It asks for administrator rights, because the tweaks change system settings.

To check the app without changing your settings, run `BelieverTweaksFree.exe --selftest`. It works on a test registry key and a test folder, and writes a report to `Documents\BelieverTweaks_selftest.txt`.

## Plus and Premium

The paid app has more tweaks, Game Mode for other games, NVIDIA driver settings, a bottleneck analysis and a latency test. Its code isn't in this repository. The names of the paid settings are shown in the free app (they come from the list on our website), their code is not.

## Support

Join the [Discord server](https://discord.gg/Vrp37z7Egp) for help or to report a bug. To report a security problem, write to support@believertweaks.com.

## License

GPL-3.0, see `LICENSE`. The Believer Tweaks name and logo are not part of the license: please give your own version another name.

The Poppins font in `src/fonts` is by the Poppins Project Authors and is licensed under the SIL Open Font License 1.1, see `src/fonts/OFL-Poppins.txt`.

Not affiliated with or endorsed by Epic Games. Fortnite is a trademark of Epic Games, Inc.
