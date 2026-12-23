using RimWorld;
using Verse;

namespace TorannMagic.AethericCrystalloid
{
    [DefOf]
    public static class AethericCrystalloidDefOf
    {
        public static GeneDef TM_AC_Gene_SilicaMatrix;
        public static GeneDef TM_AC_Gene_AetherResonance;
        public static GeneDef TM_AC_Gene_LithicBlood;
        public static GeneDef TM_AC_Gene_PrismShardGraft;
        public static GeneDef TM_AC_Gene_AetherAscensionSeed;

        public static XenotypeDef TM_AC_Crystalloid;
        public static XenotypeDef TM_AC_Biolithic;
        public static XenotypeDef TM_AC_Valkyrie;

        public static TraitDef TM_AC_Attunement;
        public static TraitDef TM_AC_Resonant;
        public static TraitDef TM_AC_Ekris;
        public static TraitDef TM_AC_Biolith;

        public static HediffDef TM_AC_AetherResonanceHD;
        public static HediffDef TM_AC_AetherAscensionHD;
        public static HediffDef TM_AC_EnvelopHD;
        public static HediffDef TM_AC_InfusionHD;
        public static HediffDef TM_AC_SunderedArmorHD;
        public static HediffDef TM_AC_PrismTetherHD;
        public static HediffDef TM_AC_ConstructStasisHD;
        public static HediffDef TM_AC_AspectAnimaHD;
        public static HediffDef TM_AC_AspectWildHD;
        public static HediffDef TM_AC_AspectNecroticHD;
        public static HediffDef TM_AC_AspectVoidHD;

        // Ekris hediffs
        public static HediffDef TM_AC_PsychicSecretsHD;
        public static HediffDef TM_AC_CommuneRecoilHD;
        public static HediffDef TM_AC_EmpowerHD;

        // Biolith hediffs
        public static HediffDef TM_AC_ExsanguinateHD;
        public static HediffDef TM_AC_TourniquetHD;
        public static HediffDef TM_AC_RegenerationHD;
        public static HediffDef TM_AC_RapidRefreshHD;
        public static HediffDef TM_AC_DiminishHD;
        public static HediffDef TM_AC_WitherHD;

        public static DamageDef TM_AC_Shard;
        public static DamageDef TM_AC_PsiBlast;
        public static DamageDef TM_AC_PsiBeam;
        public static DamageDef TM_AC_Singularity;

        public static ThingDef TM_AC_Crystal;
        public static ThingDef TM_AC_MineableCrystal;
        public static ThingDef TM_AC_Crysteel;
        public static ThingDef TM_AC_Crystalsilk;
        public static ThingDef TM_AC_EkrianShard;
        public static ThingDef TM_AC_ConjuredCrystal;
        public static ThingDef TM_AC_AnimaBud;
        public static ThingDef TM_AC_AnimaPrism;
        public static ThingDef TM_AC_CollectiveSiegeHub;
        public static ThingDef TM_AC_ShipPartIncoming;

        public static PawnKindDef TM_AC_ThetaPrism;
        public static PawnKindDef TM_AC_MicroPrism;
        public static PawnKindDef TM_AC_Prism;
        public static PawnKindDef TM_AC_Guardian;
        public static PawnKindDef TM_AC_Specter;
        public static PawnKindDef TM_AC_Preserver;
        public static PawnKindDef TM_AC_Colossus;

        public static FactionDef TM_AC_EkrianCollective;

        // Resonant (Crystalpath) abilities
        public static TMAbilityDef TM_AC_ShatterShard;
        public static TMAbilityDef TM_AC_Envelop;
        public static TMAbilityDef TM_AC_Infusion;
        public static TMAbilityDef TM_AC_ConjureCrystal;
        public static TMAbilityDef TM_AC_DetonateCrystal;
        public static TMAbilityDef TM_AC_SummonThetaPrism;

        // Ekris (Ekrispath) abilities
        public static TMAbilityDef TM_AC_Sacrifice;
        public static TMAbilityDef TM_AC_EkrianCommune;
        public static TMAbilityDef TM_AC_Empower;
        public static TMAbilityDef TM_AC_Genesis;
        public static TMAbilityDef TM_AC_Devastate;
        public static TMAbilityDef TM_AC_Obliterate;

        // Biolith abilities
        public static TMAbilityDef TM_AC_Exsanguinate;
        public static TMAbilityDef TM_AC_Tourniquet;
        public static TMAbilityDef TM_AC_Regeneration;
        public static TMAbilityDef TM_AC_RapidRefresh;
        public static TMAbilityDef TM_AC_Diminish;
        public static TMAbilityDef TM_AC_Wither;

        static AethericCrystalloidDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(AethericCrystalloidDefOf));
        }
    }
}
