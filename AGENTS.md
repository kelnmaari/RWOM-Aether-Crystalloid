# AGENTS.md — RWoM: Aetheric Crystalloid (`RWOM-Aether-Crystalloid`)

Contributor and AI-agent guide for developing **RWoM: Aetheric Crystalloid** on **RimWorld 1.7 (.NET 10)**.

## 1. Architecture

Add-on introducing the Crystalloid race/xenotype mechanics, crystal industry, constructs, symbiosis, and optional Royalty shrines:

- `Source/TorannMagic.AethericCrystalloid/AethericCrystalloidStartup.cs` — initialization & Harmony patches.
- `Source/TorannMagic.AethericCrystalloid/AethericCrystalloidDefOf.cs` — cached Def references.
- `Source/TorannMagic.AethericCrystalloid/AetherCrystalloidIndustry.cs` — pipe-fed crystalloid industry & impurity handling.
- `Source/TorannMagic.AethericCrystalloid/AetherCrystalloidConstructs.cs` — construct units, hubs & ambient emission.
- `Source/TorannMagic.AethericCrystalloid/AetherCrystalloidSymbiosis.cs` — symbiosis mechanics.
- `Source/TorannMagic.AethericCrystalloid/CrystalloidAbilities.cs` — custom abilities (`AbilityUser.dll`).
- `v1.7/Defs/ThingDefs_Buildings/TM_AC_Royalty.xml` — optional Royalty meditation shrines (`TM_AC_AnimusCrystal`, `TM_AC_EkrianMonolith`, gated with `MayRequire="Ludeon.RimWorld.Royalty"`, using vanilla `Artistic` / `Natural` focus types).

## 2. Performance rules

- **Use `AethericCrystalloidDefOf`** rather than calling `DefDatabase<T>.GetNamedSilentFail` inside ticks, abilities, or UI.
- **Cache pipe/comp references** (`cachedPipe`, etc.) in `PostSpawnSetup` and refresh only when dirty or null.
- **Throttle industry & construct ticks:** prefer `CompTickRare` (250 ticks) or staggered intervals instead of per-tick cell/pawn scans.
- **Zero-alloc inspect & draw paths:** avoid LINQ and repeated string builders inside `CompInspectStringExtra()` and rendering hooks.
- **Harmony patch guards:** exit immediately when a pawn/building isn't Crystalloid-related or when optional features are disabled.
- **Use `Log.ErrorOnce`** with `GenText.StableStringHash(...)` inside repeating code paths.

## 3. Compatibility & save invariants

- Keep optional DLC content (Royalty shrines, titles, permits) strictly gated by `MayRequire="Ludeon.RimWorld.Royalty"` and runtime `ModsConfig.RoyaltyActive` checks.
- Preserve existing `Scribe` field names (`ac_activeImpuritySlot`, etc.) so existing saves upgrade cleanly.
- If adding custom classes/abilities, follow [`custom-class-progression.md`](https://github.com/kelnmaari/RWoM/blob/main/docs/custom-class-progression.md) and attach `SpellIdentityExtension` with `MayRequire="huginn.rwom.core"`.
- Note this addon depends on `AbilityUser.dll` in addition to `TorannMagic.dll`, `TorannMagic.Core.dll`, and `0Harmony.dll`.

## 4. Building & headless testing

Override `-p:OutputPath` and `-p:BaseIntermediateOutputPath` so local builds don't dirty tracked `v1.7/Assemblies/`:

```powershell
dotnet build Source/TorannMagic.AethericCrystalloid/TorannMagic.AethericCrystalloid.csproj -c Release `
  "-p:GameDir=<RimWorldDir>" `
  "-p:HarmonyPath=<Harmony17AssembliesDir>/0Harmony.dll" `
  "-p:AbilityUserPath=<AbilityUser17AssembliesDir>/AbilityUser.dll" `
  "-p:ModAssemblyPath=<TorannMagicDll>" `
  "-p:CoreAssemblyPath=<TorannMagicCoreDll>" `
  "-p:OutputPath=<OutDir>/crystalloid/out/" `
  "-p:BaseIntermediateOutputPath=<OutDir>/crystalloid/obj/" `
  -p:NuGetAudit=false
```

**Headless verification:**
- Verify Release build succeeds cleanly against target RWoM, Core, Harmony, and AbilityUser assemblies.
- Validate XML syntax for every edited file in `v1.7/Defs/` and `v1.7/Patches/` (`[xml](Get-Content -Raw <file>)`).
- For headless unit tests (impurity routing, symbiosis math, `Scribe` round-trips), run a small `net10.0` harness referencing `Assembly-CSharp.dll` + `UnityStubs.dll` + your built DLL (`COMPlus_JitNoInline=1`, `COMPlus_TieredCompilation=0` if using temporary Harmony patches).
- **In-game check:** test cold load both **with** and **without** Royalty, verify pipe-connected industry & constructs, save/reload, and check `Player.log`.

## 5. Hygiene

- Never delete or overwrite `About/PublishedFileId.txt` (ASCII, no BOM).
- Keep `obj/` and `bin/` untracked.
- Only bump `modVersion` in `About/About.xml` when preparing a release.
