# RWoM: Aetheric Crystalloid

Independent RimWorld 1.7 add-on for **A RimWorld of Magic: Aetheric** (`Torann.ARimworldOfMagic`), using native **Biotech** xenotypes and archogenes (no HAR dependency).

Inspired by **Crystalloid** ([Steam Workshop 1571323744](https://steamcommunity.com/sharedfiles/filedetails/?id=1571323744)) by **AtomicRavioli**. All code, XML definitions, and Aether integrations are a clean-room reimplementation tailored to RWoM's `AetherFlow` ecosystem.

## Status: Stages 0–4 Code Complete (custom 6-variant textures pending)
- **Stage 0–1:** Add-on scaffold (`net10.0`, `TorannMagic.AethericCrystalloid.dll`), 3 Biotech xenotypes (`TM_AC_Crystalloid`, `TM_AC_Biolithic`, `TM_AC_Valkyrie`), 5 Archogenes (`SilicaMatrix`, `AetherResonance`, `LithicBlood`, `PrismShardGraft`, `AetherAscensionSeed`), `AetherFlow` symbiosis (`AmbientAetherInfluenceUtility.Evaluate` postfix + `TM_AC_AetherResonanceHD` + balanced 8-stage `TM_AC_AetherAscensionHD`), bloodfeeder immunity, death crystal shards, `TM_AC_Resonant` racial RWoM advanced magic class with 6 abilities (`Shatter Shard`, `Envelop`, `Infusion`, `Conjure Crystal`, `Detonate Crystal`, `Summon Theta Prism`), and `TM_AC_Disconnected` scenario.
- **Stage 2:** `TM_AC_MineableCrystal`, `TM_AC_Crysteel`, `TM_AC_Crystalsilk`, `TM_AC_EkrianShard`, 10-tech `TM_AC_ResearchTab`, `IAetherPipeConsumer` production/synthesis (`TM_AC_CrysteelRefinery`, `TM_AC_StrandExtractor`, `TM_AC_SynthesisTubes`), `TM_AC_ResonanceGenerator`, `TM_AC_ResonanceSpire`, `TM_AC_ResonanceLens`, `TM_AC_PanelWall`.
- **Stage 3:** All 7 constructs (`MicroPrism`, `Prism`, `AnimaPrism`, `Guardian`, `Specter`, `Preserver`, `Colossus`) + `ThetaPrism`, rewritten `Building_ACConstructHub` (stasis instead of crash/death when unpressurized, fluid aspect infusion, hostile Void Haze emission), `TM_AC_ConstructHub`, `TM_AC_PreserverStation`, `Anima Prism` ecology, and dual cultivation paths (`TM_AC_AnimaCultivator` + peaceful `TM_AC_AnimaIncubator`).
- **Stage 4:** Full Shard & Psicharge/Beam weapon lines (`TM_AC_PsiBeamCaster`, `TM_AC_AnnihilationStaff`, construct weapons), `TM_AC_ShieldBelt` (Aether-accelerated recharge), `TM_AC_Jumpsuit`, `TM_AC_ArmorMantle`, `TM_AC_EkrianCollective` faction + full roster + `TM_AC_CollectiveShipPartCrash` siege hub incident, safe Valkyrie Outlander/Pirate injection, optional Royalty `TM_AC_AnimusCrystal` & `TM_AC_EkrianMonolith`.

## Next Step
- **Stage 5:** Custom 6-variant texture art pass (vanilla + original mod silhouette references), 9-language pack, Wiki/Codex integration, graphical RimWorld acceptance test, and local installation.
