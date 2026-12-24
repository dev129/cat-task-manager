# Cat Task Manager

A small Windows task manager with a pixel cat that feels your PC.

![Cat Task Manager demo](https://raw.githubusercontent.com/dev129/cat-task-manager/media/demo.gif)

| When your PC... | the cat... |
|---|---|
| sits idle (CPU under 10% for a minute) | falls asleep |
| works hard (CPU over 80% for 5 s) | sweats and pants |
| runs out of RAM (over 85%) | puffs up, too full |
| you end a task | eats a fish snack |
| opens a full-screen game | runs off screen, comes back after |
| browser / code editor / music / chat in front | watches, types, wears headphones, waves |

- Process list with search, sort and **End task** (Windows' own processes are greyed out and refused).
- Tray icon whose face follows the mood, CPU/RAM on hover, optional "Start with Windows" (off by default).
- Follows the Windows light/dark setting.
- No internet, no telemetry, no admin needed.

| Light | Dark |
|---|---|
| ![light](https://raw.githubusercontent.com/dev129/cat-task-manager/media/screenshot-light.png) | ![dark](https://raw.githubusercontent.com/dev129/cat-task-manager/media/screenshot-dark.png) |

Windows 10/11 x64. Built with C# / .NET 8 WPF. Pixel cat art from [Feline UI](https://github.com/dev129/feline-ui)'s CatPet, same author.

## Build

```
dotnet test tests/CatTaskManager.Tests
dotnet publish src/CatTaskManager -c Release -o out/publish
```

CI (`.github/workflows/build.yml`) runs the unit tests and real checks of the app on Windows: CPU stress makes the cat sweat, ending a real app makes it eat, a full-screen window makes it run away, plus setup.exe and MSI install/uninstall tests.

## Licence

MIT
