using System.Collections.Generic;
using AbilityUser;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

namespace TorannMagic.AethericCrystalloid
{
    internal static class CrystalloidAbilityHelpers
    {
        public static bool TryConsumeEkrianShard(Pawn caster, LocalTargetInfo target, out IntVec3 shardPos)
        {
            shardPos = caster?.Position ?? IntVec3.Invalid;
            ThingDef shardDef = AethericCrystalloidDefOf.TM_AC_EkrianShard;
            if (shardDef == null) return false;

            // 1. Direct target is an Ekrian Shard stack
            if (target.HasThing && target.Thing.def == shardDef && target.Thing.Spawned && target.Thing.stackCount > 0)
            {
                shardPos = target.Thing.Position;
                ConsumeOne(target.Thing);
                return true;
            }

            // 2. Any Ekrian Shard stack sitting on the targeted cell
            if (caster?.Map != null && target.Cell.InBounds(caster.Map))
            {
                List<Thing> things = target.Cell.GetThingList(caster.Map);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i].def == shardDef && things[i].stackCount > 0)
                    {
                        shardPos = things[i].Position;
                        ConsumeOne(things[i]);
                        return true;
                    }
                }
            }

            // 3. Fallback: shard carried in caster's inventory
            if (caster?.inventory?.innerContainer != null)
            {
                for (int i = 0; i < caster.inventory.innerContainer.Count; i++)
                {
                    Thing t = caster.inventory.innerContainer[i];
                    if (t.def == shardDef && t.stackCount > 0)
                    {
                        shardPos = caster.Position;
                        ConsumeOne(t);
                        return true;
                    }
                }
            }

            return false;
        }

        private static void ConsumeOne(Thing stack)
        {
            if (stack.stackCount <= 1)
                stack.Destroy(DestroyMode.Vanish);
            else
                stack.SplitOff(1).Destroy(DestroyMode.Vanish);
        }

        public static void RefreshHediff(Pawn target, HediffDef def, int bonusTicks = 0)
        {
            if (target == null || target.Dead || def == null || target.health?.hediffSet == null)
                return;

            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
                target.health.RemoveHediff(existing);

            Hediff h = HediffMaker.MakeHediff(def, target);
            if (bonusTicks > 0)
            {
                var disappears = h.TryGetComp<HediffComp_Disappears>();
                if (disappears != null)
                    disappears.ticksToDisappear += bonusTicks;
            }
            target.health.AddHediff(h);
        }
    }

    // ==================== RESONANT (CRYSTALPATH) ====================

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

            int bonusTicks = 0;
            if (AethericCrystalloidUtility.TrySampleLocalAether(target, out LocalAetherCellSample sample, out int domSlot, out _))
            {
                bonusTicks = domSlot == TMAetherImpurityRegistry.SlotAnimaGrace || domSlot < 0
                    ? Mathf.RoundToInt(Mathf.Clamp01(sample.Density) * 1800f)
                    : 0;
            }

            CrystalloidAbilityHelpers.RefreshHediff(target, def, bonusTicks);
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

    // ==================== EKRIS (EKRISPATH) ====================

    public sealed class Verb_AC_Sacrifice : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Pawn victim = currentTarget.Pawn;
            Map map = caster?.Map;
            if (caster == null || map == null || victim == null || victim == caster || victim.Dead
                || victim.RaceProps == null || !victim.RaceProps.Humanlike)
            {
                if (caster != null && caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_Sacrifice_Invalid".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            ThingDef shardDef = AethericCrystalloidDefOf.TM_AC_EkrianShard;
            if (shardDef == null) return false;

            IntVec3 pos = victim.Position;
            int shardCount = 1;
            int injectSlot = TMAetherImpurityRegistry.SlotVoidHaze;

            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out _, out int domSlot, out float domStr))
            {
                if ((domSlot == TMAetherImpurityRegistry.SlotVoidHaze || domSlot == TMAetherImpurityRegistry.SlotNecrotic) && domStr >= 0.40f)
                {
                    shardCount = 2;
                    injectSlot = domSlot;
                }
            }

            DamageInfo dinfo = new DamageInfo(
                AethericCrystalloidDefOf.TM_AC_Singularity ?? DamageDefOf.ExecutionCut,
                999f,
                999f,
                -1f,
                caster);

            if (victim.Faction != null && victim.Faction != caster.Faction && !victim.Faction.HostileTo(caster.Faction))
            {
                victim.Faction.TryAffectGoodwillWith(caster.Faction, -45, reason: HistoryEventDefOf.MemberKilled);
            }

            victim.Kill(dinfo);

            Thing shard = ThingMaker.MakeThing(shardDef);
            shard.stackCount = shardCount;
            GenPlace.TryPlaceThing(shard, pos, map, ThingPlaceMode.Near);

            if (AetherFlowToggleUtility.IsEnabled)
            {
                map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(pos, 0.55f, injectSlot, 0.22f);
            }
            FleckMaker.ThrowLightningGlow(pos.ToVector3Shifted(), map, 1.4f);
            return true;
        }
    }

    public sealed class Verb_AC_EkrianCommune : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Thing target = currentTarget.Thing;
            Map map = caster?.Map;
            if (caster == null || map == null || target == null || caster.health?.hediffSet == null)
                return false;

            bool isMonolith = target.def.defName == "TM_AC_EkrianMonolith"
                || (!ModsConfig.RoyaltyActive && target.def.defName == "TM_AC_ResonanceSpire");

            if (!isMonolith)
            {
                if (caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_Commune_NeedMonolith".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            HediffDef secretsDef = AethericCrystalloidDefOf.TM_AC_PsychicSecretsHD;
            if (secretsDef == null) return false;

            Hediff existing = caster.health.hediffSet.GetFirstHediffOfDef(secretsDef);
            if (existing != null && existing.Severity >= secretsDef.maxSeverity)
            {
                if (caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_Commune_MaxStacks".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            if (existing == null)
            {
                existing = HediffMaker.MakeHediff(secretsDef, caster);
                existing.Severity = 1f;
                caster.health.AddHediff(existing);
            }
            else
            {
                existing.Severity = Mathf.Min(secretsDef.maxSeverity, existing.Severity + 1f);
            }

            if (AethericCrystalloidDefOf.TM_AC_CommuneRecoilHD != null)
            {
                CrystalloidAbilityHelpers.RefreshHediff(caster, AethericCrystalloidDefOf.TM_AC_CommuneRecoilHD);
            }

            if (existing.Severity >= 4f && Rand.Chance(0.12f) && caster.mindState?.mentalStateHandler != null)
            {
                caster.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Wander_Psychotic, forced: false);
            }

            FleckMaker.ThrowLightningGlow(target.DrawPos, map, 1.8f);
            return true;
        }
    }

    public sealed class Verb_AC_Empower : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            if (caster == null || caster.health?.hediffSet == null)
                return false;

            if (!CrystalloidAbilityHelpers.TryConsumeEkrianShard(caster, currentTarget, out IntVec3 pos))
            {
                if (caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_NeedEkrianShard".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            CrystalloidAbilityHelpers.RefreshHediff(caster, AethericCrystalloidDefOf.TM_AC_EmpowerHD);
            if (caster.Map != null)
                FleckMaker.ThrowLightningGlow(pos.ToVector3Shifted(), caster.Map, 1.5f);
            return true;
        }
    }

    public sealed class Verb_AC_Genesis : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            if (caster == null || map == null)
                return false;

            if (!CrystalloidAbilityHelpers.TryConsumeEkrianShard(caster, currentTarget, out IntVec3 pos))
            {
                if (caster.IsColonistPlayerControlled)
                    Messages.Message("TM_AC_NeedEkrianShard".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }

            PawnKindDef kind = PawnKindDefOf.Colonist;
            Pawn newborn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kind: kind,
                faction: caster.Faction,
                context: PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false,
                canGeneratePawnRelations: false,
                fixedBiologicalAge: Rand.Range(18f, 26f),
                fixedChronologicalAge: Rand.Range(18f, 26f),
                forcedXenotype: AethericCrystalloidDefOf.TM_AC_Crystalloid));

            IntVec3 spawnCell = pos.InBounds(map) && pos.Standable(map) ? pos : caster.Position;
            GenSpawn.Spawn(newborn, spawnCell, map);
            AethericCrystalloidUtility.EnsureRacialClassAndResonance(newborn);

            FleckMaker.ThrowLightningGlow(spawnCell.ToVector3Shifted(), map, 2.0f);
            if (caster.IsColonistPlayerControlled)
            {
                Find.LetterStack.ReceiveLetter(
                    "TM_AC_Genesis_LetterLabel".Translate(),
                    "TM_AC_Genesis_LetterText".Translate(caster.Named("CASTER"), newborn.Named("PAWN")),
                    LetterDefOf.PositiveEvent,
                    newborn);
            }
            return true;
        }
    }

    public sealed class Verb_AC_Devastate : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            IntVec3 cell = currentTarget.Cell;
            if (caster == null || map == null || !cell.InBounds(map))
                return false;

            float radius = 6.5f;
            int damage = 36;
            float ap = 0.38f;

            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out LocalAetherCellSample sample, out int domSlot, out float domStr))
            {
                if (domSlot == TMAetherImpurityRegistry.SlotWildSurge || domSlot == TMAetherImpurityRegistry.SlotVoidHaze)
                {
                    radius += 1.5f * domStr;
                    damage += Mathf.RoundToInt(12f * domStr);
                    ap += 0.12f * domStr;
                }
                else
                {
                    radius += Mathf.Clamp(sample.Density * 0.4f, 0f, 0.8f);
                }
            }

            GenExplosion.DoExplosion(
                center: cell,
                map: map,
                radius: radius,
                damType: AethericCrystalloidDefOf.TM_AC_PsiBlast ?? DamageDefOf.Bomb,
                instigator: caster,
                damAmount: damage,
                armorPenetration: ap,
                ignoredThings: new List<Thing> { caster });

            FleckMaker.ThrowLightningGlow(cell.ToVector3Shifted(), map, 2.4f);
            return true;
        }
    }

    public sealed class Verb_AC_Obliterate : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            Thing target = currentTarget.Thing;
            if (caster == null || map == null || target == null || target == caster || target.Destroyed)
                return false;

            float dmg = 65f;
            float ap = 0.65f;
            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out _, out int domSlot, out float domStr))
            {
                if (domSlot == TMAetherImpurityRegistry.SlotVoidHaze)
                {
                    dmg += 23f * domStr;
                    ap += 0.20f * domStr;
                }
            }

            DamageDef dmgDef = AethericCrystalloidDefOf.TM_AC_Singularity ?? DamageDefOf.Cut;
            target.TakeDamage(new DamageInfo(dmgDef, dmg, ap, -1f, caster));

            // Execute weakened pawns / damaged non-indestructible structures cleanly without unconditional boss deletion.
            if (!target.Destroyed)
            {
                if (target is Pawn targetPawn && !targetPawn.Dead && targetPawn.health.summaryHealth.SummaryHealthPercent <= 0.22f)
                {
                    targetPawn.TakeDamage(new DamageInfo(dmgDef, 120f, 1.0f, -1f, caster));
                }
                else if (target is Building b && b.def.useHitPoints && b.HitPoints <= b.MaxHitPoints * 0.30f)
                {
                    b.TakeDamage(new DamageInfo(dmgDef, 120f, 1.0f, -1f, caster));
                }
            }

            FleckMaker.ThrowLightningGlow(target.DrawPos, map, 1.6f);
            return true;
        }
    }

    // ==================== BIOLITH ====================

    public sealed class Verb_AC_Exsanguinate : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            IntVec3 center = currentTarget.Cell;
            HediffDef def = AethericCrystalloidDefOf.TM_AC_ExsanguinateHD;
            if (caster == null || map == null || !center.InBounds(map) || def == null)
                return false;

            int bonusTicks = 0;
            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out _, out int domSlot, out float domStr)
                && domSlot == TMAetherImpurityRegistry.SlotNecrotic)
            {
                bonusTicks = Mathf.RoundToInt(1000f * domStr);
            }

            float radius = 5.0f;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p == caster || p.RaceProps == null || p.RaceProps.IsMechanoid)
                    continue;
                if (p.Faction != null && caster.Faction != null && !p.HostileTo(caster))
                    continue;
                if (p.Position.DistanceTo(center) > radius)
                    continue;

                CrystalloidAbilityHelpers.RefreshHediff(p, def, bonusTicks);
                FleckMaker.ThrowMicroSparks(p.DrawPos, map);
            }

            FleckMaker.ThrowDustPuff(center, map, 1.5f);
            return true;
        }
    }

    public sealed class Verb_AC_Tourniquet : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Pawn target = currentTarget.Pawn ?? caster;
            if (caster == null || target == null || target.Dead || target.health?.hediffSet == null)
                return false;
            if (target.RaceProps != null && target.RaceProps.IsMechanoid)
                return false;

            Hediff bleed = AethericCrystalloidDefOf.TM_AC_ExsanguinateHD != null
                ? target.health.hediffSet.GetFirstHediffOfDef(AethericCrystalloidDefOf.TM_AC_ExsanguinateHD)
                : null;
            if (bleed != null)
                target.health.RemoveHediff(bleed);

            CrystalloidAbilityHelpers.RefreshHediff(target, AethericCrystalloidDefOf.TM_AC_TourniquetHD);
            FleckMaker.ThrowLightningGlow(target.DrawPos, target.Map, 0.9f);
            return true;
        }
    }

    public sealed class Verb_AC_Regeneration : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Pawn target = currentTarget.Pawn ?? caster;
            if (caster == null || target == null || target.Dead || target.health?.hediffSet == null)
                return false;
            if (target.RaceProps != null && target.RaceProps.IsMechanoid)
                return false;

            int bonusTicks = 0;
            if (AethericCrystalloidUtility.TrySampleLocalAether(target, out _, out int domSlot, out float domStr)
                && domSlot == TMAetherImpurityRegistry.SlotAnimaGrace)
            {
                bonusTicks = Mathf.RoundToInt(3500f * domStr);
            }

            CrystalloidAbilityHelpers.RefreshHediff(target, AethericCrystalloidDefOf.TM_AC_RegenerationHD, bonusTicks);
            FleckMaker.ThrowLightningGlow(target.DrawPos, target.Map, 1.1f);
            return true;
        }
    }

    public sealed class Verb_AC_RapidRefresh : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            if (caster == null || caster.Dead || caster.health?.hediffSet == null)
                return false;

            CrystalloidAbilityHelpers.RefreshHediff(caster, AethericCrystalloidDefOf.TM_AC_RapidRefreshHD);
            FleckMaker.ThrowLightningGlow(caster.DrawPos, caster.Map, 1.0f);
            return true;
        }
    }

    public sealed class Verb_AC_Diminish : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Map map = caster?.Map;
            IntVec3 center = currentTarget.Cell;
            HediffDef def = AethericCrystalloidDefOf.TM_AC_DiminishHD;
            if (caster == null || map == null || !center.InBounds(map) || def == null)
                return false;

            float radius = 6.5f;
            int affected = 0;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p == caster)
                    continue;
                if (p.Faction != null && caster.Faction != null && !p.HostileTo(caster))
                    continue;
                if (p.Position.DistanceTo(center) > radius)
                    continue;

                if (p.RaceProps != null && p.RaceProps.IsMechanoid)
                {
                    p.stances?.stunner?.StunFor(120, caster);
                }
                else
                {
                    CrystalloidAbilityHelpers.RefreshHediff(p, def);
                    if (p.needs?.food != null)
                        p.needs.food.CurLevel = Mathf.Max(0f, p.needs.food.CurLevel - 0.12f);
                    if (p.needs?.rest != null)
                        p.needs.rest.CurLevel = Mathf.Max(0f, p.needs.rest.CurLevel - 0.12f);
                }
                affected++;
                FleckMaker.ThrowDustPuff(p.Position, map, 0.9f);
            }

            if (affected > 0)
            {
                var compMagic = caster.GetCompAbilityUserMagic();
                if (compMagic?.Mana != null)
                {
                    compMagic.Mana.CurLevel = Mathf.Min(compMagic.Mana.MaxLevel, compMagic.Mana.CurLevel + Mathf.Min(0.25f, affected * 0.05f));
                }
            }

            FleckMaker.ThrowLightningGlow(center.ToVector3Shifted(), map, 1.4f);
            return true;
        }
    }

    public sealed class Verb_AC_Wither : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = CasterPawn;
            Pawn target = currentTarget.Pawn;
            if (caster == null || target == null || target == caster || target.Dead || target.health?.hediffSet == null)
                return false;
            if (target.RaceProps != null && target.RaceProps.IsMechanoid)
                return false;

            int bonusTicks = 0;
            if (AethericCrystalloidUtility.TrySampleLocalAether(caster, out _, out int domSlot, out float domStr)
                && (domSlot == TMAetherImpurityRegistry.SlotNecrotic || domSlot == TMAetherImpurityRegistry.SlotVoidHaze))
            {
                bonusTicks = Mathf.RoundToInt(1500f * domStr);
            }

            CrystalloidAbilityHelpers.RefreshHediff(target, AethericCrystalloidDefOf.TM_AC_WitherHD, bonusTicks);
            FleckMaker.ThrowDustPuff(target.Position, target.Map, 1.2f);
            return true;
        }
    }
}
