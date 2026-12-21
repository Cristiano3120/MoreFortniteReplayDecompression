# Weapon display names from the Fortnite game files

Task for a new Claude session: build a small console tool that reads the local Fortnite installation and writes a JSON file
that maps every weapon item id to its in-game display name (and rarity). The user's tracker loads that JSON to show
"Pump Shotgun" instead of `WID_Shotgun_Pump_FirePetal_Athena_SR`.

This is a **separate project**, not part of the `MoreFortniteReplayDecompression` package. The user runs it once after every
Fortnite update.

## Background (why this is needed)

- Replays only contain ids, never display texts. Since `MoreFortniteReplayDecompression` 2.1.0 every hit has
  `HitEvent.WeaponItem` (for example `WID_Shotgun_Break_Flintlock_Athena_SR`) and `WeaponShots.Items[].Item`.
- `ItemIds.BaseId(id)` (in the package) strips the rarity: `WID_Shotgun_Break_Flintlock_Athena_SR` -> `WID_Shotgun_Break_Flintlock_Athena`.
  The same weapon in every rarity has the same base id, so the tracker looks names up by **base id** first and by full id second.
- The display name lives in the game files: every item id is an asset (an item definition, class `FortWeaponRangedItemDefinition`,
  `FortWeaponMeleeItemDefinition`, ... all derived from `FortItemDefinition`) whose property **`ItemName`** (an `FText`) is the
  localized display name. The property **`Rarity`** (enum `EFortRarity`) is the rarity; when it is missing the default applies.

## What to build

A .NET console app, for example `FortniteWeaponNames`:

```
FortniteWeaponNames.exe [--language de|en] [--out weapon-names.json]
```

Output (`weapon-names.json`):

```json
{
  "fortniteVersion": "++Fortnite+Release-43.00-CL-...",
  "language": "de",
  "items": {
    "WID_Shotgun_Break_Flintlock_Athena_SR": { "name": "...", "rarity": "Legendary", "baseId": "WID_Shotgun_Break_Flintlock_Athena" },
    "WID_Paprika_ShieldPot": { "name": "...", "rarity": null, "baseId": "WID_Paprika_ShieldPot" }
  },
  "baseNames": {
    "WID_Shotgun_Break_Flintlock_Athena": "..."
  }
}
```

`items` has every item id that was found, `baseNames` one name per base id (take the name of any rarity; they are the same,
if not, log the differences).

## Steps

### 1. Find the Fortnite installation

On the user's PC Fortnite is installed per user, **not** under `C:\Program Files\Epic Games`:

```
C:\Users\Cristiano\Epic Games\Fortnite\FortniteGame\Content\Paks
```

The Epic launcher there also runs per user (`%LOCALAPPDATA%\Epic Games\Launcher`), and the usual
`C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat` **does not exist** on this PC. So find the folder like this:

1. `--paks <folder>` command line option, if given.
2. `%USERPROFILE%\Epic Games\Fortnite\FortniteGame\Content\Paks` (this PC).
3. `C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat` if it exists (JSON, `InstallationList`, entry with
   `"AppName": "Fortnite"`, `InstallLocation` + `\FortniteGame\Content\Paks`), the usual place on other PCs.
4. `C:\Program Files\Epic Games\Fortnite\FortniteGame\Content\Paks`.

Stop with a clear message if none exists. The folder must contain `global.utoc` and the `pakchunk*.utoc` files.

### 2. Get the AES keys

Fortnite's pak/utoc files are encrypted. The keys of the current build are public:

```
GET https://fortnite-api.com/v2/aes
```

Response (check the real format when implementing):
`data.build` (version string), `data.mainKey` (hex, `0x...`), `data.dynamicKeys[]` with `pakFilename`, `pakGuid`, `key`.

Check that `data.build` matches the installed version (see `FortniteGame\Binaries\Win64\...` or the version CUE4Parse reports)
and print a warning if not. Directly after a Fortnite update the API can lag behind for a short time.

### 3. Get the mappings file (.usmap)

Fortnite ships without full type information ("unversioned properties"), so CUE4Parse needs a mappings file for the exact build.
The community publishes them, for example through the Fortnite Central API:

```
GET https://fortnitecentral.genxgames.gg/api/v1/mappings
```

The response lists `.usmap` files with a download url and the build they belong to. **Verify the endpoint and the response
format first**, it is a community service and may have changed; FModel's settings show where FModel currently gets mappings.
Cache the downloaded `.usmap` next to the tool and only download again when the build changes.

### 4. Open the game files with CUE4Parse

NuGet package: `CUE4Parse` (the library behind FModel, https://github.com/FabianFG/CUE4Parse). Its API changes from time to
time; **read the README / samples of the current version** before writing the code. The flow is roughly:

```csharp
// Oodle is needed for Fortnite's compressed files; CUE4Parse can download the dll
await OodleHelper.DownloadOodleDllAsync(oodlePath);   // name may differ in the current version
OodleHelper.Initialize(oodlePath);

var provider = new DefaultFileProvider(paksFolder, SearchOption.TopDirectoryOnly, isCaseInsensitive: true,
    new VersionContainer(EGame.GAME_UE5_LATEST));
provider.MappingsContainer = new FileUsmapTypeMappingsProvider(usmapPath);
provider.Initialize();

provider.SubmitKey(new FGuid(), new FAesKey(mainKey));
foreach (var dynamicKey in dynamicKeys)
    provider.SubmitKey(new FGuid(dynamicKey.PakGuid), new FAesKey(dynamicKey.Key));

provider.PostMount();
provider.LoadLocalization(ELanguage.German);   // or English
```

Use the newest `EGame` value that matches the Fortnite build (`GAME_UE5_LATEST` normally works).

### 5. Find the item definitions and read the name

- Go through `provider.Files` and take every package whose file name (without extension and folder) starts with `WID_`.
  Many weapons live in plugins (`FortniteGame/Plugins/GameFeatures/...`), so do not filter by folder.
- Also accept the other ids that show up as weapons in replays and do not start with `WID_` (for example
  `Athena_PurpleStuff_VR`, `Weapon_Pickaxe_...`): build a name -> path index of **all** packages, then the tracker or a
  `--ids` option can resolve any id.
- Load the package, take the export with the same name as the file, read `ItemName` as `FText` and use its localized
  text (`FText.Text`). Read `Rarity` if present.
- Skip assets without `ItemName` and count them in the log.

### 6. Write the JSON

Use `System.Text.Json` with indentation. Sort the keys so the file diffs nicely between Fortnite versions.

## How the tracker uses it

```csharp
using MoreFortniteReplayDecompression.Players;

WeaponNameFile names = JsonSerializer.Deserialize<WeaponNameFile>(File.ReadAllText("weapon-names.json"))!;

string DisplayName(HitEvent hit)
{
    if (hit.WeaponItem is { } item)
    {
        if (names.Items.TryGetValue(item, out var entry)) return entry.Name;
        if (names.BaseNames.TryGetValue(ItemIds.BaseId(item), out var baseName)) return baseName;
    }

    return hit.Weapon ?? "Unknown";   // fall back to the weapon class
}
```

The rarity for the color comes from `hit.WeaponRarity` (package) or from the JSON.

## Acceptance check

These ids were read from the user's replays (Fortnite 42.40 / 43.00). The tool must find a display name for all of them
(the replays are in `C:\Users\Cristiano\Desktop\FCS\MatchReplay\`, the ids can also be read again with the package:
`HitEvent.WeaponItem` / `WeaponShots.Items`):

```
WID_Assault_Flintlock_Athena_UC / _R / _VR / _SR
WID_Assault_Heavy_Recoil_Athena_C / _UC / _R / _VR / _SR
WID_Shotgun_Break_Flintlock_Athena_UC / _R / _VR / _SR
WID_Shotgun_CoreDPS_Athena_C / _UC / _R / _SR
WID_Shotgun_Pump_FirePetal_Athena_C / _UC / _R / _VR / _SR
WID_Shotgun_FirePetal_Flavor_Athena_UR
WID_Pistol_CorePistol_Athena_C / _UC / _R
WID_Pistol_Flintlock_Athena_C / _UC / _R
WID_Pistol_Machine_Athena_C / _UC / _VR
WID_Pistol_Scavenger_Athena_UC_Ore_T03 / _R_Ore_T03 / _VR_Ore_T03 / _SR_Ore_T03
WID_Delilah_Slingshot_HarmlessThrift_Athena_UC / _UR
WID_GraftedCrunchy_Alt
WID_Paprika_ShieldPot, WID_Paprika_ShieldSmall, WID_Paprika_MedBox, WID_Paprika_Bandage, WID_AgileChug
Athena_PurpleStuff_VR, Athena_Stimpulse, WID_Athena_Flopper, WID_Athena_FloppingRabbit, WID_Athena_Pepper_UC
```

Print a summary at the end: how many ids were found, how many have a name, and which of the ids above are missing.
Also check whether the rarity in the game file matches the suffix of the id (`_UR` in particular: the package maps it to
`Mythic`, the game file tells what it really is; same for exotic weapons, whose id format is not confirmed yet).
Report differences to the user so the package's `ItemIds.RarityOf` can be corrected.

## Rules for the session

- The user writes German; answer in German. Code, comments and the README of the tool in English.
- Run the tool against the real installation before saying it works, and show the summary.
- Ask before downloading anything besides the AES keys, the `.usmap` and the Oodle dll, and never commit secrets or the
  downloaded files.
