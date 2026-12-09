# Uploading Scarcity & Steel to the Steam Workshop

**Not used.** Since 2026-12-08 players get Scarcity & Steel only through `ScarcityAndSteel-Setup.exe` (the user's
decision, DECISIONS ST13). This page and the `workshop` folder are kept for reference.

The upload uses TaleWorlds' own uploader, `TaleWorlds.MountAndBlade.SteamWorkshop.exe`, which ships with the game.
The item is created with **Friends Only** visibility. Everything below runs on this PC; the paths assume the default
Steam library.

## Before the first upload

1. Steam is running and signed in to the account that will own the item.
2. Steam Cloud is on for Bannerlord: Steam → Library → Mount & Blade II: Bannerlord → Properties → General →
   "Keep game saves in the Steam Cloud". TaleWorlds' uploader needs it.
3. The Steam Workshop legal agreement is accepted for the account
   (<https://steamcommunity.com/sharedfiles/workshoplegalagreement>). Until it is, Steam keeps new items hidden from
   everyone but the owner.

## Build and stage

Run these from the repository folder:

```powershell
dotnet build ScarcityAndSteel.sln -c Release
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\gen-docs.ps1
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\stage-workshop.ps1
```

- The build stages the module to `artifacts\module\ScarcityAndSteel` (the folder that gets uploaded).
- `gen-docs.ps1` writes `workshop\description.bbcode` from `workshop\description.template.bbcode` and the settings
  catalogue. Steam's limit is 8,000 characters.
- `stage-workshop.ps1` checks the module, image and description, then writes:
  - `workshop\WorkshopCreate.xml`: the first upload, with visibility FriendsOnly and the tags Partial Conversion,
    Native, Singleplayer and v1.5.7;
  - `workshop\WorkshopUpdate.xml`: later updates.

## First upload

```powershell
Set-Location "C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord\bin\Win64_Shipping_Client"; .\TaleWorlds.MountAndBlade.SteamWorkshop.exe "C:\Users\USER\Projects\BannerlordOverhaulMod\workshop\WorkshopCreate.xml"
```

- Success prints `Item created. Item ID is <number>`. The number is also in the item's address,
  `https://steamcommunity.com/sharedfiles/filedetails/?id=<number>`.
- Lines like `Status: k_EItemUpdateStatusInvalid 0/0` can repeat while the uploader waits. That is normal and does
  not mean the upload failed; open the item page to check.
- Keep the item id. Updates need it.

## After the first upload

1. Open the item page and check that the description, the preview image and Friends Only visibility are right.
2. Your co-op partner must be on your Steam friends list to see a Friends Only item. Both of you subscribe; Coop
   requires the same module list on every machine.
3. Remove the local test copy so the launcher doesn't find two `ScarcityAndSteel` modules:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 -Remove
   ```

   It only removes a folder carrying the `.sns-dev-deploy` marker that `deploy.ps1` writes.
4. Hosting: the normal way is **Host Co-op Sandbox** from the game's main menu. Coop then starts its server process
   with the host's own module list, so there's nothing extra to install. Its host screen lists existing Sandbox
   saves, so create the campaign in single-player first: Coop can stay enabled, and Scarcity & Steel runs as
   single-player until a Coop session starts. Coop's standalone dedicated server is a
   separate program; its port to game v1.5.x is still in progress, and from v1.5.6 it runs on .NET 8. Scarcity &
   Steel is **untested** there. If you try it anyway: copy the module folder into the server's
   `DedicatedServer\engine\Modules` and add `ScarcityAndSteel` after `Coop` in its module list
   (`server-config.json`). See COMPATIBILITY.md.

## Updating the item

```powershell
dotnet build ScarcityAndSteel.sln -c Release
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\stage-workshop.ps1 -ItemId <item id> -ChangeNotes "What changed"
```

```powershell
Set-Location "C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord\bin\Win64_Shipping_Client"; .\TaleWorlds.MountAndBlade.SteamWorkshop.exe "C:\Users\USER\Projects\BannerlordOverhaulMod\workshop\WorkshopUpdate.xml"
```

The update replaces the uploaded files and adds the change notes. It keeps the description, image and visibility. To
change the description, edit it on the item page, or add an `<ItemDescription Value="..."/>` line to the update file.

Both players must run the same mod version in co-op. After an update, let Steam download it on both PCs before
hosting.

## Changing visibility

Visibility stays Friends Only unless you change it. Do that on the item page (Owner controls → Visibility), or pass
`-Visibility Public` (or `Private`) to `stage-workshop.ps1` before the first upload.
