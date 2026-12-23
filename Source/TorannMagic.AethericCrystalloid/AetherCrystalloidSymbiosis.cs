using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

namespace TorannMagic.AethericCrystalloid
{
    public struct CrystalloidAetherModifiers
    {
        public bool FlowActive;
        public float Density;
        public int DominantSlot;
        public float DominantStrength;
        public float ResonanceSeverity;
        public float ManaRegenMultiplier;
        public float SpellPowerOffset;
        public float HealingMultiplier;
        public float AscensionGainPerCheck;
        public int SafeDensityLimitPct;
    }

    public static class AetherCrystalloidSymbiosis
    {
        /// <summary>
        /// Pure calculation of how RWoM's 5 Aether states affect an Aetheric Crystalloid.
        /// Easily unit-tested without needing a full graphical map.
        /// </summary>
        public static CrystalloidAetherModifiers ComputeModifiers(
            bool flowActive,
            float density,
            int dominantSlot,
            float dominantStrength,
            bool hasLithicBlood,
            bool hasAscensionSeed,
            float baseSafeLimitPct)
        {
            var m = new CrystalloidAetherModifiers
            {
                FlowActive = flowActive,
                Density = Mathf.Max(0f, density),
                DominantSlot = dominantSlot,
                DominantStrength = Mathf.Clamp01(dominantStrength),
                SafeDensityLimitPct = Mathf.RoundToInt(baseSafeLimitPct + AethericCrystalloidUtility.ResonanceSafeDensityBonus * 100f),
                ManaRegenMultiplier = 1f,
                SpellPowerOffset = 0f,
                HealingMultiplier = 1f,
                ResonanceSeverity = 0.25f,
                AscensionGainPerCheck = 0f
            };

            if (!flowActive)
            {
                // Keep neutral, non-punitive baseline when Aether Flow is turned off in mod options.
                return m;
            }

            // Map density (0..2.0+) cleanly onto the 5 hediff stages (0.01..1.0).
            m.ResonanceSeverity = Mathf.Clamp(m.Density * 0.50f, 0.01f, 1.0f);

            if (m.Density < 0.15f)
            {
                // Aether-starved dead zone: lithic ichor knits sluggishly.
                m.ManaRegenMultiplier = 0.85f;
                m.HealingMultiplier = hasLithicBlood ? 0.80f : 1f;
                return m;
            }

            // Baseline crystalline bonus proportional to ambient density.
            float normDensity = Mathf.Clamp01(m.Density / 1.5f);
            m.ManaRegenMultiplier = 1.0f + 0.18f * normDensity;
            m.SpellPowerOffset = 0.04f * normDensity;

            if (dominantSlot == TMAetherImpurityRegistry.SlotAnimaGrace)
            {
                m.ManaRegenMultiplier += 0.12f * m.DominantStrength;
                m.HealingMultiplier = hasLithicBlood ? (1.15f + 0.30f * m.DominantStrength) : 1.08f;
            }
            else if (dominantSlot == TMAetherImpurityRegistry.SlotWildSurge)
            {
                m.SpellPowerOffset += 0.12f * m.DominantStrength;
                m.ManaRegenMultiplier += 0.08f * m.DominantStrength;
            }
            else if (dominantSlot == TMAetherImpurityRegistry.SlotNecrotic)
            {
                // Harsh for living crystalloids unless specialized later via Ekrian path.
                m.HealingMultiplier = hasLithicBlood ? 0.90f : 0.95f;
            }
            else if (dominantSlot == TMAetherImpurityRegistry.SlotVoidHaze)
            {
                m.SpellPowerOffset += 0.10f * m.DominantStrength;
                if (hasAscensionSeed)
                {
                    m.AscensionGainPerCheck += 0.008f * (0.4f + m.DominantStrength);
                }
            }

            // Extreme pure/dense exposure also steadily advances the Ascension Seed (slower than Void Haze).
            if (hasAscensionSeed && m.Density >= 1.25f)
            {
                m.AscensionGainPerCheck += 0.0025f * Mathf.Clamp01((m.Density - 1.0f) / 1.0f);
            }

            return m;
        }
    }

    public sealed class Hediff_AetherResonance : HediffWithComps
    {
        private const int SyncIntervalTicks = 250;
        private int lastDomSlot = -1;
        private int lastDensityPct;
        private int lastSafeLimitPct = 295;
        private bool lastFlowActive;

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null)
                return;

            if (!pawn.IsHashIntervalTick(SyncIntervalTicks, delta))
                return;

            bool flowActive = AethericCrystalloidUtility.TrySampleLocalAether(
                pawn,
                out LocalAetherCellSample sample,
                out int domSlot,
                out float domStrength);

            float density = flowActive ? sample.Density : 0.5f;
            bool hasLithic = AethericCrystalloidUtility.HasLithicBlood(pawn);
            bool hasSeed = AethericCrystalloidUtility.HasAscensionSeed(pawn);

            float baseLimit = 215f;
            if (flowActive && AmbientAetherInfluenceUtility.Evaluate(pawn, out PawnAmbientAetherReport report))
            {
                // Evaluate already receives our Postfix (+80), so store final safe limit directly.
                lastSafeLimitPct = report.SafeDensityLimitPct;
                baseLimit = report.SafeDensityLimitPct - AethericCrystalloidUtility.ResonanceSafeDensityBonus * 100f;
            }
            else
            {
                lastSafeLimitPct = Mathf.RoundToInt(baseLimit + AethericCrystalloidUtility.ResonanceSafeDensityBonus * 100f);
            }

            CrystalloidAetherModifiers mods = AetherCrystalloidSymbiosis.ComputeModifiers(
                flowActive,
                density,
                domSlot,
                domStrength,
                hasLithic,
                hasSeed,
                baseLimit);

            lastFlowActive = flowActive;
            lastDomSlot = domSlot;
            lastDensityPct = Mathf.RoundToInt(density * 100f);
            Severity = mods.ResonanceSeverity;

            if (hasSeed && mods.AscensionGainPerCheck > 0f && AethericCrystalloidDefOf.TM_AC_AetherAscensionHD != null)
            {
                Hediff asc = pawn.health.hediffSet.GetFirstHediffOfDef(AethericCrystalloidDefOf.TM_AC_AetherAscensionHD);
                if (asc == null)
                {
                    asc = HediffMaker.MakeHediff(AethericCrystalloidDefOf.TM_AC_AetherAscensionHD, pawn);
                    asc.Severity = 1.0f;
                    pawn.health.AddHediff(asc);
                }
                else if (asc.Severity < AethericCrystalloidDefOf.TM_AC_AetherAscensionHD.maxSeverity)
                {
                    asc.Severity = Mathf.Min(
                        AethericCrystalloidDefOf.TM_AC_AetherAscensionHD.maxSeverity,
                        asc.Severity + mods.AscensionGainPerCheck);
                }
            }
        }

        public override string TipStringExtra
        {
            get
            {
                if (!lastFlowActive)
                    return base.TipStringExtra;

                var sb = new StringBuilder();
                sb.AppendLine("TM_AC_Resonance_TipHeader".Translate(lastDensityPct));
                string fluidLabel = AetherFluidUtility.GetSlotLabel(lastDomSlot);
                sb.AppendLine("TM_AC_Resonance_Fluid".Translate(fluidLabel));

                if (lastDensityPct < 15)
                    sb.AppendLine("TM_AC_Resonance_Dead".Translate());
                else if (lastDomSlot == TMAetherImpurityRegistry.SlotAnimaGrace)
                    sb.AppendLine("TM_AC_Resonance_Anima".Translate());
                else if (lastDomSlot == TMAetherImpurityRegistry.SlotWildSurge)
                    sb.AppendLine("TM_AC_Resonance_Wild".Translate());
                else if (lastDomSlot == TMAetherImpurityRegistry.SlotNecrotic)
                    sb.AppendLine("TM_AC_Resonance_Necrotic".Translate());
                else if (lastDomSlot == TMAetherImpurityRegistry.SlotVoidHaze)
                    sb.AppendLine("TM_AC_Resonance_Void".Translate());
                else
                    sb.AppendLine("TM_AC_Resonance_Pure".Translate());

                sb.Append("TM_AC_Resonance_OverloadLimit".Translate(lastSafeLimitPct));
                return sb.ToString();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastDomSlot, "ac_lastDomSlot", -1);
            Scribe_Values.Look(ref lastDensityPct, "ac_lastDensityPct", 0);
            Scribe_Values.Look(ref lastSafeLimitPct, "ac_lastSafeLimitPct", 295);
            Scribe_Values.Look(ref lastFlowActive, "ac_lastFlowActive", false);
        }
    }

    public sealed class Hediff_PrismTether : HediffWithComps
    {
        public Pawn summoner;

        public override void PostRemoved()
        {
            base.PostRemoved();
            if (pawn != null && !pawn.Dead && pawn.Spawned)
            {
                Map map = pawn.Map;
                IntVec3 pos = pawn.Position;
                if (AetherFlowToggleUtility.IsEnabled && map != null)
                {
                    map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(pos, 0.25f);
                }
                FleckMaker.ThrowLightningGlow(pos.ToVector3Shifted(), map, 0.8f);
                pawn.Destroy(DestroyMode.Vanish);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref summoner, "ac_summoner");
        }
    }

    // ==================== HARMONY PATCHES ====================

    [HarmonyPatch(typeof(AmbientAetherInfluenceUtility), nameof(AmbientAetherInfluenceUtility.Evaluate))]
    public static class Patch_AmbientAetherInfluence_Evaluate
    {
        public static void Postfix(Pawn pawn, ref PawnAmbientAetherReport r, ref bool __result)
        {
            if (!__result || pawn == null || !AethericCrystalloidUtility.HasAetherResonance(pawn))
                return;

            bool hasLithic = AethericCrystalloidUtility.HasLithicBlood(pawn);
            bool hasSeed = AethericCrystalloidUtility.HasAscensionSeed(pawn);
            CrystalloidAetherModifiers mods = AetherCrystalloidSymbiosis.ComputeModifiers(
                flowActive: true,
                density: r.Sample.Density,
                dominantSlot: r.DominantSlot,
                dominantStrength: r.DominantStrength,
                hasLithicBlood: hasLithic,
                hasAscensionSeed: hasSeed,
                baseSafeLimitPct: r.SafeDensityLimitPct);

            r.SafeDensityLimitPct = mods.SafeDensityLimitPct;

            if (r.IsMage)
            {
                r.ManaRegenMultiplier = Mathf.Max(r.ManaRegenMultiplier, mods.ManaRegenMultiplier);
                r.SpellPowerOffset += mods.SpellPowerOffset;
            }

            if (mods.HealingMultiplier > 1f)
            {
                r.InjuryHealingOffset += (mods.HealingMultiplier - 1f) * 0.5f;
            }

            if (r.DominantSlot == TMAetherImpurityRegistry.SlotAnimaGrace)
            {
                r.MentalBreakOffset -= 0.02f * r.DominantStrength;
            }

            float safeLimit = r.SafeDensityLimitPct / 100f;
            bool wildOver = !r.HasAnimaBelt && !r.HasClarityImmunity && r.Sample.Impurity1 > 0.35f;
            bool pressOver = r.Sample.Density > safeLimit;
            r.IsBuildingOverload = !r.IsUndead && (wildOver || pressOver);
        }
    }

    [HarmonyPatch(typeof(CompAbilityEffect_BloodfeederBite), nameof(CompAbilityEffect_BloodfeederBite.Valid), new[] { typeof(LocalTargetInfo), typeof(bool) })]
    public static class Patch_BloodfeederBite_SilicaMatrix
    {
        public static void Postfix(LocalTargetInfo target, bool throwMessages, ref bool __result)
        {
            if (!__result) return;
            Pawn pawn = target.Pawn;
            if (pawn != null && AethericCrystalloidUtility.HasSilicaMatrix(pawn))
            {
                if (throwMessages)
                {
                    Messages.Message(
                        "TM_AC_NoHemogenFeed".Translate(pawn.Named("PAWN")),
                        pawn,
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                }
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_GetHemogen), "CanFeedOnPrisoner")]
    public static class Patch_GetHemogen_CanFeedOnSilicaPrisoner
    {
        public static void Postfix(Pawn prisoner, ref AcceptanceReport __result)
        {
            if (!__result.Accepted || prisoner == null) return;
            if (AethericCrystalloidUtility.HasSilicaMatrix(prisoner))
            {
                __result = new AcceptanceReport("TM_AC_NoHemogenFeed".Translate(prisoner.Named("PAWN")));
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    public static class Patch_Pawn_SpawnSetup_RacialClass
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance == null || __instance.Dead) return;
            AethericCrystalloidUtility.EnsureRacialClassAndResonance(__instance);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill_SilicaShards
    {
        public struct DeathShardState
        {
            public bool ShouldDrop;
            public IntVec3 Position;
            public Map Map;
        }

        public static void Prefix(Pawn __instance, out DeathShardState __state)
        {
            __state = default;
            if (__instance == null || __instance.Dead || !__instance.Spawned || __instance.Map == null)
                return;

            if (AethericCrystalloidUtility.HasSilicaMatrix(__instance))
            {
                __state = new DeathShardState
                {
                    ShouldDrop = true,
                    Position = __instance.Position,
                    Map = __instance.Map
                };
            }
        }

        public static void Postfix(Pawn __instance, DeathShardState __state)
        {
            if (!__state.ShouldDrop || __instance == null || !__instance.Dead || __state.Map == null)
                return;

            ThingDef crystalDef = AethericCrystalloidDefOf.TM_AC_Crystal;
            if (crystalDef == null) return;

            Thing shards = ThingMaker.MakeThing(crystalDef);
            shards.stackCount = Rand.RangeInclusive(4, 8);
            GenPlace.TryPlaceThing(shards, __state.Position, __state.Map, ThingPlaceMode.Near);
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_PawnGenerator_ValkyrieGender
    {
        public static void Postfix(Pawn __result)
        {
            if (__result == null) return;
            if (AethericCrystalloidUtility.IsValkyrieXenotype(__result) && __result.gender != Gender.Female)
            {
                __result.gender = Gender.Female;
            }
            AethericCrystalloidUtility.EnsureRacialClassAndResonance(__result);
        }
    }
}
