using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.AetherFlow;
using TorannMagic.ClassProgression;
using TorannMagic.Compatibility;
using TorannMagic.Utils;
using Verse;

namespace TorannMagic.AethericCrystalloid
{
    public sealed class AethericCrystalloidMod : Mod
    {
        public AethericCrystalloidMod(ModContentPack content) : base(content)
        {
        }
    }

    [StaticConstructorOnStartup]
    public static class AethericCrystalloidStartup
    {
        public static readonly string[] RegisteredDefNames =
        {
            "TM_AC_ConjuredCrystal",
            "TM_AC_CrysteelRefinery",
            "TM_AC_StrandExtractor",
            "TM_AC_SynthesisTubes",
            "TM_AC_ResonanceGenerator",
            "TM_AC_ResonanceSpire",
            "TM_AC_ResonanceLens",
            "TM_AC_ConstructHub",
            "TM_AC_PreserverStation",
            "TM_AC_AnimaIncubator",
            "TM_AC_CollectiveSiegeHub"
        };

        private static bool initialized;
        private static Harmony harmony;

        static AethericCrystalloidStartup()
        {
            EnsureInitialized();
        }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            try
            {
                for (int i = 0; i < RegisteredDefNames.Length; i++)
                {
                    AetherFlowToggleUtility.RegisterExternalAetherDef(RegisteredDefNames[i]);
                }

                // Ensure the custom class registry picks up all 3 racial classes if startup ordering ran earlier.
                TM_ClassUtility.LoadCustomClasses();

                harmony = new Harmony("huginn.rwom.aethericcrystalloid");
                harmony.PatchAll(typeof(AethericCrystalloidStartup).Assembly);
            }
            catch (Exception ex)
            {
                Log.Error("[RWoM: Aetheric Crystalloid] Initialization failed: " + ex);
            }
        }
    }

    public static class AethericCrystalloidUtility
    {
        public const float ResonanceSafeDensityBonus = 0.80f;
        public const int MaxActiveThetaPrismsPerCaster = 2;

        public static bool HasActiveGene(Pawn pawn, GeneDef gene)
        {
            if (pawn == null || gene == null || !ModsConfig.BiotechActive)
                return false;
            return pawn.genes != null && pawn.genes.HasActiveGene(gene);
        }

        public static bool HasSilicaMatrix(Pawn pawn) =>
            HasActiveGene(pawn, AethericCrystalloidDefOf.TM_AC_Gene_SilicaMatrix);

        public static bool HasAetherResonance(Pawn pawn) =>
            HasActiveGene(pawn, AethericCrystalloidDefOf.TM_AC_Gene_AetherResonance);

        public static bool HasLithicBlood(Pawn pawn) =>
            HasActiveGene(pawn, AethericCrystalloidDefOf.TM_AC_Gene_LithicBlood);

        public static bool HasPrismShardGraft(Pawn pawn) =>
            HasActiveGene(pawn, AethericCrystalloidDefOf.TM_AC_Gene_PrismShardGraft);

        public static bool HasAscensionSeed(Pawn pawn) =>
            HasActiveGene(pawn, AethericCrystalloidDefOf.TM_AC_Gene_AetherAscensionSeed);

        public static bool IsValkyrieXenotype(Pawn pawn)
        {
            if (pawn == null || !ModsConfig.BiotechActive || pawn.genes == null)
                return false;
            return pawn.genes.Xenotype == AethericCrystalloidDefOf.TM_AC_Valkyrie;
        }

        public static TraitDef[] GetRacialClassPool()
        {
            var list = new List<TraitDef>(3);
            if (AethericCrystalloidDefOf.TM_AC_Resonant != null) list.Add(AethericCrystalloidDefOf.TM_AC_Resonant);
            if (AethericCrystalloidDefOf.TM_AC_Ekris != null) list.Add(AethericCrystalloidDefOf.TM_AC_Ekris);
            if (AethericCrystalloidDefOf.TM_AC_Biolith != null) list.Add(AethericCrystalloidDefOf.TM_AC_Biolith);
            return list.ToArray();
        }

        public static TraitDef GetExistingRacialClassTrait(Pawn pawn)
        {
            if (pawn?.story?.traits == null) return null;
            TraitDef[] pool = GetRacialClassPool();
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pawn.story.traits.HasTrait(pool[i]))
                    return pool[i];
            }
            return null;
        }

        public static TMAbilityDef[] GetInnateAbilitiesFor(TraitDef classTrait)
        {
            if (classTrait == null)
                return Array.Empty<TMAbilityDef>();

            if (classTrait == AethericCrystalloidDefOf.TM_AC_Ekris)
            {
                return new[]
                {
                    AethericCrystalloidDefOf.TM_AC_Sacrifice,
                    AethericCrystalloidDefOf.TM_AC_EkrianCommune,
                    AethericCrystalloidDefOf.TM_AC_Empower,
                    AethericCrystalloidDefOf.TM_AC_Genesis,
                    AethericCrystalloidDefOf.TM_AC_Devastate,
                    AethericCrystalloidDefOf.TM_AC_Obliterate
                };
            }

            if (classTrait == AethericCrystalloidDefOf.TM_AC_Biolith)
            {
                return new[]
                {
                    AethericCrystalloidDefOf.TM_AC_Exsanguinate,
                    AethericCrystalloidDefOf.TM_AC_Tourniquet,
                    AethericCrystalloidDefOf.TM_AC_Regeneration,
                    AethericCrystalloidDefOf.TM_AC_RapidRefresh,
                    AethericCrystalloidDefOf.TM_AC_Diminish,
                    AethericCrystalloidDefOf.TM_AC_Wither
                };
            }

            // Default: Resonant (Crystalpath)
            return new[]
            {
                AethericCrystalloidDefOf.TM_AC_ShatterShard,
                AethericCrystalloidDefOf.TM_AC_Envelop,
                AethericCrystalloidDefOf.TM_AC_Infusion,
                AethericCrystalloidDefOf.TM_AC_ConjureCrystal,
                AethericCrystalloidDefOf.TM_AC_DetonateCrystal,
                AethericCrystalloidDefOf.TM_AC_SummonThetaPrism
            };
        }

        public static TraitDef ChooseRandomRacialClass()
        {
            TraitDef[] pool = GetRacialClassPool();
            if (pool.Length == 0) return null;
            return pool[Rand.RangeInclusive(0, pool.Length - 1)];
        }

        /// <summary>
        /// Guarantees that any living pawn carrying TM_AC_Gene_AetherResonance holds one of the
        /// three racial magic class traits (Resonant, Ekris, or Biolith — rolled once with equal
        /// probability, preserving existing traits in older saves), the companion resonance hediff,
        /// initialized RWoM magic state (supporting both Classic and Beta Class Progression), and
        /// all 6 innate spells for that class. Safe to call repeatedly (idempotent).
        /// </summary>
        public static void EnsureRacialClassAndResonance(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !HasAetherResonance(pawn))
                return;

            TraitDef classTrait = null;
            if (pawn.story?.traits != null)
            {
                classTrait = GetExistingRacialClassTrait(pawn);
                if (classTrait == null)
                {
                    classTrait = ChooseRandomRacialClass();
                    if (classTrait != null)
                    {
                        pawn.story.traits.GainTrait(new Trait(classTrait, 0, forced: true));
                    }
                }
            }

            if (pawn.health?.hediffSet != null && AethericCrystalloidDefOf.TM_AC_AetherResonanceHD != null
                && !pawn.health.hediffSet.HasHediff(AethericCrystalloidDefOf.TM_AC_AetherResonanceHD))
            {
                pawn.health.AddHediff(AethericCrystalloidDefOf.TM_AC_AetherResonanceHD);
            }

            if (Scribe.mode != LoadSaveMode.Inactive || pawn.needs == null || pawn.health == null || classTrait == null)
                return;

            TM_PawnTracker.EnsureClassComps(pawn);
            var compMagic = pawn.GetCompAbilityUserMagic();
            if (compMagic == null) return;

            TMAbilityDef[] innateAbilities = GetInnateAbilitiesFor(classTrait);

            if (ClassProgressionFeature.Enabled)
            {
                var cpComp = ClassIdentity.Component(pawn);
                var cls = CustomClassProgression.FindClassByTrait(classTrait);
                var profile = CustomClassProgression.ProfileForTrait(classTrait);
                if (cpComp != null && cls != null && profile != null)
                {
                    if (cpComp.State == null)
                    {
                        cpComp.BeginNewProgression(Vocation.Mage);
                    }
                    if (cpComp.State != null && cpComp.State.Find(profile.profileId) == null)
                    {
                        cpComp.State.TryAddFoundation(profile.profileId, profile.domain);
                    }

                    TraitDef mageVocation = DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage");
                    if (mageVocation != null && pawn.story?.traits != null && !pawn.story.traits.HasTrait(mageVocation))
                    {
                        pawn.story.traits.GainTrait(new Trait(mageVocation, 0, forced: true));
                    }

                    if (compMagic.MagicData == null)
                    {
                        AccessTools.Field(typeof(CompAbilityUserMagic), "magicData")?.SetValue(compMagic, new MagicData(compMagic));
                    }
                    if (compMagic.AdvancedClasses != null && !compMagic.AdvancedClasses.Contains(cls))
                    {
                        compMagic.AdvancedClasses.Add(cls);
                    }

                    compMagic.Initialize();
                    compMagic.ResolveMagicPowers();
                    compMagic.magicPowersInitialized = true;
                    EnsureInnateAbilitiesGranted(compMagic, innateAbilities);
                    TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
                    cpComp.SynchronizeHealthDisplay();
                    return;
                }
            }

            // Classic RWoM path (and fallback)
            compMagic.SetIsMagicUser();
            compMagic.Initialize();
            compMagic.ResolveMagicTab();
            compMagic.ResolveMagicPowers();
            compMagic.ResolveMana();
            EnsureInnateAbilitiesGranted(compMagic, innateAbilities);
        }

        private static void EnsureInnateAbilitiesGranted(CompAbilityUserMagic compMagic, TMAbilityDef[] innateAbilities)
        {
            if (compMagic == null || innateAbilities == null) return;
            for (int i = 0; i < innateAbilities.Length; i++)
            {
                TMAbilityDef abil = innateAbilities[i];
                if (abil == null) continue;
                var power = compMagic.MagicData?.AllMagicPowers?.FirstOrDefault(p => p?.abilityDef == abil);
                if (power != null) power.learned = true;
                bool alreadyHas = compMagic.AbilityData?.Powers?.Any(p => p?.Def == abil) == true;
                if (!alreadyHas)
                {
                    compMagic.AddPawnAbility(abil);
                }
            }
        }

        public static bool TrySampleLocalAether(Pawn pawn, out LocalAetherCellSample sample, out int dominantSlot, out float dominantStrength)
        {
            sample = default;
            dominantSlot = -1;
            dominantStrength = 0f;

            if (pawn == null || !pawn.Spawned || pawn.Map == null || !AetherFlowToggleUtility.IsEnabled)
                return false;

            var flow = pawn.Map.GetComponent<MapComponent_AetherFlow>();
            if (flow == null)
                return false;

            sample = flow.SampleCell(pawn.Position);
            float maxVal = 0f;
            int maxSlot = -1;

            if (sample.Impurity0 > maxVal) { maxVal = sample.Impurity0; maxSlot = TMAetherImpurityRegistry.SlotNecrotic; }
            if (sample.Impurity1 > maxVal) { maxVal = sample.Impurity1; maxSlot = TMAetherImpurityRegistry.SlotWildSurge; }
            if (sample.Impurity2 > maxVal) { maxVal = sample.Impurity2; maxSlot = TMAetherImpurityRegistry.SlotAnimaGrace; }
            if (sample.Impurity3 > maxVal) { maxVal = sample.Impurity3; maxSlot = TMAetherImpurityRegistry.SlotVoidHaze; }

            if (maxSlot >= 0 && maxVal >= 0.02f)
            {
                dominantSlot = maxSlot;
                dominantStrength = maxVal;
            }
            return true;
        }
    }
}
