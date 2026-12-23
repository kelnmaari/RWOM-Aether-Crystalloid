using System.Collections.Generic;
using AbilityUser;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

namespace TorannMagic.AethericCrystalloid
{
    public sealed class Building_ConjuredCrystal : Building
    {
        public const int DefaultLifetimeTicks = 60000; // 1 in-game day
        public int remainingTicks = DefaultLifetimeTicks;
        public int impuritySlot = -1;

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned || Destroyed) return;

            remainingTicks -= 250;
            if (remainingTicks <= 0)
            {
                Map map = Map;
                IntVec3 pos = Position;
                if (AetherFlowToggleUtility.IsEnabled && map != null)
                {
                    map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(pos, 0.35f, impuritySlot, impuritySlot >= 0 ? 0.10f : 0f);
                }
                FleckMaker.ThrowDustPuff(pos, map, 1.0f);
                Destroy(DestroyMode.Vanish);
            }
        }

        public void Detonate(Pawn instigator)
        {
            if (!Spawned || Destroyed) return;

            Map map = Map;
            IntVec3 pos = Position;
            int slot = impuritySlot;

            float radius = 2.9f;
            int damage = 32;
            float ap = 0.28f;

            if (slot == TMAetherImpurityRegistry.SlotWildSurge)
            {
                radius = 3.6f;
                damage = 42;
            }
            else if (slot == TMAetherImpurityRegistry.SlotVoidHaze)
            {
                ap = 0.50f;
                damage = 38;
            }

            Destroy(DestroyMode.Vanish);

            GenExplosion.DoExplosion(
                center: pos,
                map: map,
                radius: radius,
                damType: AethericCrystalloidDefOf.TM_AC_PsiBlast ?? DamageDefOf.Bomb,
                instigator: instigator,
                damAmount: damage,
                armorPenetration: ap,
                ignoredThings: instigator != null ? new List<Thing> { instigator } : null);

            if (AetherFlowToggleUtility.IsEnabled)
            {
                map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(pos, 0.45f, slot, slot >= 0 ? 0.15f : 0f);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref remainingTicks, "ac_remainingTicks", DefaultLifetimeTicks);
            Scribe_Values.Look(ref impuritySlot, "ac_impuritySlot", -1);
        }
    }

    public sealed class Verb_AC_ShatterShard : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            if (caster == null || !caster.Spawned || currentTarget == null || !currentTarget.IsValid)
                return false;

            float dmgMult = 1f;
            float apBonus = 0f;

            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out LocalAetherCellSample sample, out int domSlot, out float domStr))
            {
                dmgMult += Mathf.Clamp(sample.Density * 0.12f, 0f, 0.25f);
                if (domSlot == TMAetherImpurityRegistry.SlotWildSurge)
                    dmgMult += 0.20f * domStr;
                else if (domSlot == TMAetherImpurityRegistry.SlotVoidHaze)
                    apBonus += 0.18f * domStr;
            }

            if (currentTarget.HasThing)
            {
                Thing target = currentTarget.Thing;
                DamageDef dmgDef = AethericCrystalloidDefOf.TM_AC_Shard ?? DamageDefOf.Cut;
                float amount = 15f * dmgMult;
                float ap = 0.28f + apBonus;
                target.TakeDamage(new DamageInfo(dmgDef, amount, ap, -1f, caster));
                FleckMaker.ThrowMicroSparks(target.DrawPos, caster.Map);
                return true;
            }

            return false;
        }
    }

    public sealed class Verb_AC_Envelop : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Pawn target = currentTarget.Pawn ?? caster;
            if (caster == null || target == null || target.Dead || target.health?.hediffSet == null)
                return false;

            HediffDef def = AethericCrystalloidDefOf.TM_AC_EnvelopHD;
            if (def == null) return false;

            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
            {
                target.health.RemoveHediff(existing);
            }

            Hediff h = HediffMaker.MakeHediff(def, target);
            if (AethericCrystalloidUtility.TrySampleLocalAether(target, out LocalAetherCellSample sample, out int domSlot, out _))
            {
                int bonusTicks = domSlot == TMAetherImpurityRegistry.SlotAnimaGrace || domSlot < 0
                    ? Mathf.RoundToInt(Mathf.Clamp01(sample.Density) * 1800f)
                    : 0;
                var disappears = h.TryGetComp<HediffComp_Disappears>();
                if (disappears != null)
                    disappears.ticksToDisappear += bonusTicks;
            }

            target.health.AddHediff(h);
            FleckMaker.ThrowLightningGlow(target.DrawPos, target.Map, 1.0f);
            return true;
        }
    }

    public sealed class Verb_AC_Infusion : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Pawn target = currentTarget.Pawn ?? caster;
            if (caster == null || target == null || target.Dead || target.health?.hediffSet == null)
                return false;

            HediffDef def = AethericCrystalloidDefOf.TM_AC_InfusionHD;
            if (def == null) return false;

            float severity = 0.4f;
            if (AethericCrystalloidUtility.TrySampleLocalAether(target, out LocalAetherCellSample sample, out int domSlot, out float domStr))
            {
                if (sample.Density >= 1.0f || (domSlot == TMAetherImpurityRegistry.SlotAnimaGrace && domStr >= 0.15f))
                {
                    severity = 0.9f;
                }
            }

            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
                target.health.RemoveHediff(existing);

            Hediff h = HediffMaker.MakeHediff(def, target);
            h.Severity = severity;
            target.health.AddHediff(h);
            FleckMaker.ThrowLightningGlow(target.DrawPos, target.Map, 0.9f);
            return true;
        }
    }

    public sealed class Verb_AC_ConjureCrystal : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            IntVec3 cell = currentTarget.Cell;
            if (caster == null || map == null || !cell.InBounds(map) || !cell.Standable(map) || cell.GetEdifice(map) != null)
            {
                if (caster != null && caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_Conjure_Blocked".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            ThingDef nodeDef = AethericCrystalloidDefOf.TM_AC_ConjuredCrystal;
            if (nodeDef == null) return false;

            var node = (Building_ConjuredCrystal)GenSpawn.Spawn(nodeDef, cell, map);
            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out _, out int domSlot, out _))
            {
                node.impuritySlot = domSlot;
            }
            if (caster.Faction != null)
            {
                node.SetFaction(caster.Faction);
            }
            FleckMaker.ThrowDustPuff(cell, map, 0.9f);
            return true;
        }
    }

    public sealed class Verb_AC_DetonateCrystal : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            IntVec3 cell = currentTarget.Cell;
            if (caster == null || map == null || !cell.InBounds(map))
                return false;

            Building_ConjuredCrystal node = null;
            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Building_ConjuredCrystal c)
                {
                    node = c;
                    break;
                }
            }

            if (node != null)
            {
                node.Detonate(caster);
                return true;
            }

            // Secondary pulse when targeting a location without a pre-conjured node.
            GenExplosion.DoExplosion(
                center: cell,
                map: map,
                radius: 1.9f,
                damType: AethericCrystalloidDefOf.TM_AC_PsiBlast ?? DamageDefOf.Bomb,
                instigator: caster,
                damAmount: 18,
                armorPenetration: 0.22f,
                ignoredThings: new List<Thing> { caster });
            return true;
        }
    }

    public sealed class Verb_AC_SummonThetaPrism : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            IntVec3 cell = currentTarget.Cell;
            if (caster == null || map == null || !cell.InBounds(map) || !cell.Standable(map))
                return false;

            // Enforce per-caster active cap.
            int activeCount = 0;
            IReadOnlyList<Pawn> allPawns = map.mapPawns.AllPawnsSpawned;
            HediffDef tetherDef = AethericCrystalloidDefOf.TM_AC_PrismTetherHD;
            if (tetherDef != null)
            {
                for (int i = 0; i < allPawns.Count; i++)
                {
                    Hediff h = allPawns[i].health?.hediffSet?.GetFirstHediffOfDef(tetherDef);
                    if (h is Hediff_PrismTether pt && pt.summoner == caster)
                        activeCount++;
                }
            }

            if (activeCount >= AethericCrystalloidUtility.MaxActiveThetaPrismsPerCaster)
            {
                if (caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_Prism_CapReached".Translate(AethericCrystalloidUtility.MaxActiveThetaPrismsPerCaster), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            PawnKindDef kind = AethericCrystalloidDefOf.TM_AC_ThetaPrism;
            if (kind == null) return false;

            Pawn prism = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kind: kind,
                faction: caster.Faction,
                context: PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false));

            GenSpawn.Spawn(prism, cell, map);
            if (tetherDef != null)
            {
                var tether = (Hediff_PrismTether)HediffMaker.MakeHediff(tetherDef, prism);
                tether.summoner = caster;
                prism.health.AddHediff(tether);
            }

            FleckMaker.ThrowLightningGlow(cell.ToVector3Shifted(), map, 1.2f);
            return true;
        }
    }
}
