# Beaver Library

Beaver Library is a Timberborn mod that adds libraries where workers read, schools where kits learn and schools where grown-ups retrain, for Folktails and Iron Teeth.

[Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3865763618) · [mod.io page](https://mod.io/g/timberborn/m/beaver-library) · [All my Timberborn mods](https://github.com/IsaacMujica/timberborn-mods)

![A Folktails Library beside an Academy with its wings](pictures/01-library-and-academy.jpg)

## What it does for players

- Beavers read in a Library, for more wellbeing and to build up experience in their job.
- Kits go to school and begin their first jobs with some experience.
- Folktails build an Academy that grows with wings, up to the third floor.
- Iron Teeth print Technical Manuals and train their kits in powered halls.
- Grown-ups retrain in a Trade Lodge (Folktails) or a Retraining Line (Iron Teeth), so their next new job starts at up to level 4.

![The Academy from behind, with wings around it and on its roof](pictures/02-academy-wings.jpg)

![The four Iron Teeth buildings in a row](pictures/03-iron-teeth.jpg)

## Requirements

- Timberborn 1.1.2.9 or newer
- [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=3284904751) 2.4.1 or newer
- [Package Beaver](https://steamcommunity.com/sharedfiles/filedetails/?id=3865357342) 0.8.2.0 or newer
- Optional: [Mod Settings](https://steamcommunity.com/sharedfiles/filedetails/?id=3283831040) 1.1.1 or newer, to change the settings

## The buildings

| Building | Faction | Size | Kits | Teachers | Power | Science |
|---|---|---|---|---|---|---|
| Library | Both | 3 × 3 × 3 | | | | 500 |
| Schoolhouse | Folktails | 2 × 2 × 2 | 6 | 1 | | 600 |
| Academy | Folktails | 3 × 3 × 2 | 12 | 2 | | 1,200 |
| Five Academy wings | Folktails | 2 × 2 × 2 | see below | see below | | 300 to 600 |
| Manual Press | Iron Teeth | 2 × 2 × 3 | | 1 worker | 150 hp | 400 |
| Training Hall | Iron Teeth | 3 × 3 × 3 | 6 | 1 | 150 hp | 600 |
| Large Training Hall | Iron Teeth | 4 × 4 × 3 | 18 | 3 | 300 hp | 3,400 |
| Trade Lodge | Folktails | 4 × 3 × 2 | 8 adults | 1 | | 3,000 |
| Retraining Line | Iron Teeth | 4 × 3 × 3 | 12 adults | 1 | 300 hp | 4,000 |

Folktails use the game's Books. Iron Teeth use Technical Manuals: the Manual Press makes one from two planks in three hours. A Training Hall without power gives no study day.

### Academy wings

A wing touches a side of the Academy or stands on its roof. Four fit on the ground and four above, up to the third floor. A wing belongs to one Academy.

| Wing | What it adds |
|---|---|
| Classroom | 6 kit places and one teacher |
| Reading room | Books last 25% longer |
| Trade workshop | The head start covers four first jobs instead of three |
| Playground | Kits fill their Campfire need at school |
| Teachers' lounge | Teachers gain 25% more practice |

The Large Training Hall has all of these built in.

## How it works

### Learning a job
A beaver has a level from 0 to 10 in each job. Level 1 takes 100 points, and each level after it takes 35% more than the one before.

- **Practice:** a full shift gives 15 points, up to level 3.
- **Study:** an hour in a Library gives 12 points. One Book or Technical Manual is worth 150 points. Without books there is no study.
- **Mentors:** a reader of the same job at level 7 or higher in the same Library adds 25%.
- **Age:** study gives half from day 35, and a quarter from day 45.
- **Forgetting:** an hour without the job costs 1 point. It stops at level 7 or at day 30, and a beaver never falls below level 1 once it was reached.

The points are paid out at the start and end of the shift and at dawn. At first a level is only shown. It changes the work when you turn on **Experts clock off early** in the settings: at level 10 a worker does the same work in 20% less time, and goes home when it is done.

### School
Kits who spend at least 6 hours of a day at school earn a school day. Four days start the kit's first three jobs at level 1. All six days, or five with an experienced teacher, start them at level 2 and add one stat point. With a longer or shorter childhood these numbers grow or shrink with it.

### Schools for grown-ups
Adults come in their free hours and take lessons of 4 hours. The building needs its teacher, and the Retraining Line needs power too. One Book (Trade Lodge) or one Technical Manual (Retraining Line) is enough for two lessons. After 6 lessons the beaver holds a credit: its next new job starts at half its best level, but never above level 4. A credit is used once, and a beaver who holds one takes no more lessons.

### Stats
Every beaver has points from 0 to 3 in Intelligence, Strength and Stamina. They come from the beaver's own id and the settlement, so loading again gives the same ones. The points always show in the beaver's window. They give bonuses only when you turn that on in the settings.

### The Skills box
A beaver's window has a Skills box. It shows the job and rank, a bar with the points so far and the points for the next level, and the three stats side by side. From level 7 the bar is full and says "Top level". A beaver without a job shows only the stats.

![The Skills box with job, points and stats](pictures/04-skills-box.jpg)

### What it saves
Each beaver's levels, stats, school days, lessons and credit, and each building's open book, are saved in the settlement.

## Settings

With Mod Settings installed:

| Setting | At first |
|---|---|
| Expertise tracking | On |
| Library study gives expertise | On |
| Schools | On |
| School study-day hours (1 to 24) | 6 |
| Experts clock off early: higher levels work faster and go home earlier | Off |
| Stats give bonuses | Off |
| Injury scaling: better and stronger workers get hurt less | Off |
| Keystone title: a mark for beavers with six stat points or more | Off |
| Debug log | Off |

**Full shift** in a workplace's window keeps its workers for the whole shift when experts clock off early.

## Works with other mods

- **[Better Settlement Stats](https://github.com/IsaacMujica/timberborn-settlement-stats)** (formerly Settlement Stats) shows the levels of your town in its Knowledge tab, as soon as the town has loaded.
- **Better Toolbar** 0.6.8 or newer groups the buttons into Library and study, and Schools.
- **Package Beaver** gives teachers and press workers a hat.
- **[Last Farewell](https://github.com/IsaacMujica/timberborn-last-farewell)**: its Elders' Porch and Old Hands' Club work as small schools, where kits can earn up to four school days.

### For modders
`BeaverLibrary.Api.BeaverStats` in [BeaverStatsApi.cs](code/src/BeaverStatsApi.cs) returns a beaver's three stats. A building becomes a school with a `BL_SchoolSpec` in its blueprint, see [SchoolSpec.cs](code/src/SchoolSpec.cs).

## Removing the mod

Save once with the mod installed, then remove it. In that save, a stock building is written in the place of each building of the mod, so the settlement still loads without it. The list is in [removal/standins.txt](removal/standins.txt). Keep a copy of your save.

## Build it yourself

You need the .NET SDK, your own copy of Timberborn, and Harmony, Package Beaver and Mod Settings from the Workshop. Their files are not included here. The mod is three small projects that target .NET Standard 2.1. Point them at the Steam library that holds the game:

```
dotnet build code/BeaverLibrary.Code.csproj -c Release -o out -p:SteamLibrary="C:/Program Files (x86)/Steam" -p:BeaverKitDirectory="<folder with BeaverKit.dll>"
dotnet build code/optional/BeaverLibrary.ModSettings.csproj -c Release -o out/settings -p:SteamLibrary="C:/Program Files (x86)/Steam" -p:BeaverLibraryAssembly="<full path>/out/BeaverLibrary.dll" -p:ModSettingsDirectory="<folder with ModSettings.Core.dll>"
dotnet build removal/SafeRemoval.csproj -c Release -o out/removal -p:SteamLibrary="C:/Program Files (x86)/Steam" -p:AssemblyName=BeaverLibrary.SafeRemoval -p:StandInMap=standins.txt
```

Copy the `BeaverLibrary` folder to `Documents/Timberborn/Mods` and put these into it: `BeaverLibrary.dll`, `BeaverLibrary.SafeRemoval.dll`, and `BeaverLibrary.ModSettings.dll` renamed to `BeaverLibrary.ModSettings.bin`. Without that last file the mod works, but it has no settings page.

`dotnet run --project code/tests` checks the rules without starting the game.

## Report a problem

Post in the Discussions tab of the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3865763618) and attach your full log:

1. Close the game right after the problem happens, because the log is replaced each time the game starts.
2. Press Win+R, paste `%USERPROFILE%\AppData\LocalLow\Mechanistry\Timberborn` and press Enter.
3. Take `Player.log`, or `Player-prev.log` if you already restarted the game.
4. If the game showed an error window, also take the newest zip from `Documents\Timberborn\Error reports`.
5. Upload the files to a file host and paste the link in your post, with what you were doing and your mod list.

## About

- Version described: 1.1.3. The version history is in the Workshop page's Change Notes.
- Made with the help of AI: AI tools were used to write, test and document this mod.
- Licence: [MIT](LICENSE). You may reuse and change this code if you keep the copyright notice. It covers this repository only, not the game or other mods.
- This is a fan-made mod. It is not made or endorsed by Mechanistry.
