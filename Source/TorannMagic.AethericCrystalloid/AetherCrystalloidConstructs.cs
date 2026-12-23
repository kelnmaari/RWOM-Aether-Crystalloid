using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace TorannMagic.AethericCrystalloid
{
    public class ModExtension_ACConstructHub : DefModExtension
    {
        public PawnKindDef spawnKind;
        public List<PawnKindDef> extraSpawnKinds = new();
        public float extraSpawnChance = 0.28f;
        public int maxSpawns = 3;
        public int initialSpawnDelayTicks = 600;
        public int spawnIntervalTicks = 18000;
        public int spawnRadius = 3;
        public float defendRadius = 26f;
        public bool isSiegeHub = false;
        public bool usesAetherPipe = true;
        public int ambientImpuritySlot = TMAetherImpurityRegistry.SlotVoidHaze;
        public float siegeEmissionPerPulse = 0.25f;
        public int siegeEmissionIntervalTicks = 600;
    }

    /// <summary>
    /// Clean, save-safe rewrite of Crystalloid's CustomHive.
    /// Eliminates the Faction.OfInsects fallback bug, puts tethered defenders into stasis instead of
    /// killing them when unpressurized, and infuses spawned constructs with the hub's active Aether aspect.
    /// </summary>
    public sealed class Building_ACConstructHub : Building
    {
        private List<Pawn> tetheredPawns = new();
        private Lord siegeLord;
        private int nextSpawnTick = -1;
        private int siegePulseTicks;
        private CompACPipeConsumer cachedPipe;

        public ModExtension_ACConstructHub HubExt => def.GetModExtension<ModExtension_ACConstructHub>();
        public IReadOnlyList<Pawn> TetheredPawns => tetheredPawns;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            cachedPipe = GetComp<CompACPipeConsumer>();
            PruneDeadOrInvalid();

            if (!respawningAfterLoad && nextSpawnTick < 0)
            {
                ModExtension_ACConstructHub ext = HubExt;
                nextSpawnTick = (Find.TickManager?.TicksGame ?? 0) + (ext?.initialSpawnDelayTicks ?? 600);
            }
        }

        public static HediffDef AspectHediffForSlot(int impuritySlot) => impuritySlot switch
        {
            0 => AethericCrystalloidDefOf.TM_AC_AspectNecroticHD,
            1 => AethericCrystalloidDefOf.TM_AC_AspectWildHD,
            2 => AethericCrystalloidDefOf.TM_AC_AspectAnimaHD,
            3 => AethericCrystalloidDefOf.TM_AC_AspectVoidHD,
            _ => null
        };

        private void PruneDeadOrInvalid()
        {
            for (int i = tetheredPawns.Count - 1; i >= 0; i--)
            {
                Pawn p = tetheredPawns[i];
                if (p == null || p.Dead || p.Destroyed)
                {
                    tetheredPawns.RemoveAt(i);
                }
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Destroyed || Map == null) return;
            if (!this.IsHashIntervalTick(250)) return;

            ModExtension_ACConstructHub ext = HubExt;
            if (ext == null) return;

            PruneDeadOrInvalid();

            bool powered = true;
            int activeSlot = ext.isSiegeHub ? ext.ambientImpuritySlot : -1;

            if (ext.usesAetherPipe && cachedPipe != null)
            {
                powered = !AetherFlowToggleUtility.IsEnabled || cachedPipe.ConsumeForTicks(250, true);
                activeSlot = cachedPipe.ActiveImpuritySlot;
            }

            // Hostile siege hubs emit Void Haze / Wild Surge into the surrounding Aether flow.
            if (ext.isSiegeHub && AetherFlowToggleUtility.IsEnabled)
            {
                siegePulseTicks += 250;
                if (siegePulseTicks >= ext.siegeEmissionIntervalTicks)
                {
                    siegePulseTicks = 0;
                    Map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(
                        Position, 0.30f, ext.ambientImpuritySlot, ext.siegeEmissionPerPulse);
                }
            }

            // Apply or clear stasis on tethered constructs instead of crashing/killing them on low pressure.
            HediffDef stasisDef = AethericCrystalloidDefOf.TM_AC_ConstructStasisHD;
            if (stasisDef != null)
            {
                for (int i = 0; i < tetheredPawns.Count; i++)
                {
                    Pawn p = tetheredPawns[i];
                    if (p == null || !p.Spawned || p.Dead) continue;
                    Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(stasisDef);
                    if (!powered && existing == null)
                    {
                        p.health.AddHediff(stasisDef);
                    }
                    else if (powered && existing != null)
                    {
                        p.health.RemoveHediff(existing);
                    }
                }
            }

            if (!powered || ext.spawnKind == null)
                return;

            int now = Find.TickManager?.TicksGame ?? 0;
            if (tetheredPawns.Count < ext.maxSpawns && now >= nextSpawnTick)
            {
                TrySpawnConstruct(ext, activeSlot);
                nextSpawnTick = now + Mathf.Max(600, ext.spawnIntervalTicks);
            }
        }

        private void TrySpawnConstruct(ModExtension_ACConstructHub ext, int activeSlot)
        {
            if (Map == null || ext.spawnKind == null) return;
            if (!CellFinder.TryFindRandomCellNear(Position, Map, ext.spawnRadius,
                    c => c.InBounds(Map) && c.Standable(Map) && !c.Fogged(Map), out IntVec3 spawnCell))
                return;

            Faction ownerFaction = Faction ?? (ext.isSiegeHub
                ? Find.FactionManager.FirstFactionOfDef(AethericCrystalloidDefOf.TM_AC_EkrianCollective)
                : Faction.OfPlayer);

            PawnKindDef chosenKind = ext.spawnKind;
            if (ext.extraSpawnKinds != null && ext.extraSpawnKinds.Count > 0 && Rand.Chance(ext.extraSpawnChance))
            {
                chosenKind = ext.extraSpawnKinds.RandomElement();
            }

            Pawn construct = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kind: chosenKind,
                faction: ownerFaction,
                context: PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false));

            GenSpawn.Spawn(construct, spawnCell, Map);
            HediffDef aspectDef = AspectHediffForSlot(activeSlot);
            if (aspectDef != null)
            {
                construct.health?.AddHediff(aspectDef);
            }

            tetheredPawns.Add(construct);

            if (ext.isSiegeHub && ownerFaction != null && ownerFaction.HostileTo(Faction.OfPlayer))
            {
                if (siegeLord == null || siegeLord.Map != Map || siegeLord.LordJob == null || siegeLord.faction != ownerFaction)
                {
                    siegeLord = LordMaker.MakeNewLord(ownerFaction, new LordJob_AssaultColony(ownerFaction), Map, new[] { construct });
                }
                else
                {
                    siegeLord.AddPawn(construct);
                }
            }

            FleckMaker.ThrowLightningGlow(spawnCell.ToVector3Shifted(), Map, 1.0f);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            // When destroyed in combat, tethered constructs dissolve harmlessly; on deconstruct, clear references cleanly.
            if (mode == DestroyMode.KillFinalize || mode == DestroyMode.Deconstruct)
            {
                for (int i = tetheredPawns.Count - 1; i >= 0; i--)
                {
                    Pawn p = tetheredPawns[i];
                    if (p != null && !p.Dead && p.Spawned)
                    {
                        FleckMaker.ThrowDustPuff(p.Position, p.Map, 0.9f);
                        p.Destroy(DestroyMode.Vanish);
                    }
                }
            }
            tetheredPawns.Clear();
            base.Destroy(mode);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            ModExtension_ACConstructHub ext = HubExt;
            if (ext == null) return baseStr;

            PruneDeadOrInvalid();
            string status = "TM_AC_Hub_Status".Translate(tetheredPawns.Count, ext.maxSpawns);
            return string.IsNullOrEmpty(baseStr) ? status : baseStr + "\n" + status;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref tetheredPawns, "ac_tetheredPawns", LookMode.Reference);
            Scribe_References.Look(ref siegeLord, "ac_siegeLord");
            Scribe_Values.Look(ref nextSpawnTick, "ac_nextSpawnTick", -1);
            Scribe_Values.Look(ref siegePulseTicks, "ac_siegePulseTicks", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && tetheredPawns == null)
                tetheredPawns = new List<Pawn>();
        }
    }

    public class CompProperties_AnimaPrismAether : CompProperties
    {
        public int dropIntervalTicks = 90000;
        public int dropCount = 18;
        public float animaGraceSpeedBonus = 1.40f;

        public CompProperties_AnimaPrismAether()
        {
            compClass = typeof(CompAnimaPrismAether);
        }
    }

    /// <summary>
    /// Living ecology for Anima Prisms: feeds passively on ambient Aether and precipitates Resonant Crystal.
    /// Accelerates growth inside Anima Grace flows.
    /// </summary>
    public sealed class CompAnimaPrismAether : ThingComp
    {
        private int remainingTicks;

        public CompProperties_AnimaPrismAether Props => (CompProperties_AnimaPrismAether)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad && remainingTicks <= 0)
                remainingTicks = Props.dropIntervalTicks;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (parent is not Pawn p || p.Dead || !p.Spawned || p.Map == null) return;

            float mult = 1.0f;
            if (AethericCrystalloidUtility.TrySampleLocalAether(p, out LocalAetherCellSample sample, out int domSlot, out _))
            {
                if (domSlot == TMAetherImpurityRegistry.SlotAnimaGrace)
                    mult = Props.animaGraceSpeedBonus;
                else if (sample.Density < 0.15f)
                    mult = 0.55f;
            }

            remainingTicks -= Mathf.Max(1, Mathf.RoundToInt(GenTicks.TickRareInterval * mult));
            if (remainingTicks <= 0)
            {
                remainingTicks = Props.dropIntervalTicks;
                ThingDef crystalDef = AethericCrystalloidDefOf.TM_AC_Crystal;
                if (crystalDef != null)
                {
                    Thing crystal = ThingMaker.MakeThing(crystalDef);
                    crystal.stackCount = Props.dropCount;
                    GenPlace.TryPlaceThing(crystal, p.Position, p.Map, ThingPlaceMode.Near);
                    FleckMaker.ThrowMicroSparks(p.DrawPos, p.Map);
                }
            }
        }

        public override string CompInspectStringExtra()
        {
            if (remainingTicks <= 0) return null;
            return "TM_AC_AnimaPrism_NextDrop".Translate(GenDate.ToStringTicksToPeriod(remainingTicks));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref remainingTicks, "ac_animaDropTicks", Props.dropIntervalTicks);
        }
    }

    /// <summary>
    /// Classic (dark) Anima Prism cultivation targeter — allows slicing a non-fatal crystal sample
    /// from any living Silica Matrix carrier or Anima Prism.
    /// </summary>
    public sealed class CompTargetable_CrystalloidSample : CompTargetable
    {
        protected override bool PlayerChoosesTarget => true;

        protected override TargetingParameters GetTargetingParameters()
        {
            return new TargetingParameters
            {
                canTargetPawns = true,
                canTargetBuildings = false,
                canTargetItems = false,
                validator = ti => ti.Thing is Pawn p && !p.Dead && IsValidSampleSource(p)
            };
        }

        public static bool IsValidSampleSource(Pawn p)
        {
            if (p == null || p.Dead) return false;
            return AethericCrystalloidUtility.HasSilicaMatrix(p)
                || p.def == AethericCrystalloidDefOf.TM_AC_AnimaPrism;
        }

        public override IEnumerable<Thing> GetTargets(Thing targetChosenByPlayer = null)
        {
            if (targetChosenByPlayer != null)
                yield return targetChosenByPlayer;
        }
    }

    public sealed class CompTargetEffect_CultivateAnimaBud : CompTargetEffect
    {
        public override void DoEffectOn(Pawn user, Thing target)
        {
            if (target is not Pawn p || p.Dead || !p.Spawned || p.Map == null)
                return;

            p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 6f, 0f, -1f, user));
            ThingDef budDef = AethericCrystalloidDefOf.TM_AC_AnimaBud;
            if (budDef != null)
            {
                GenSpawn.Spawn(budDef, p.Position, p.Map);
                FleckMaker.ThrowMicroSparks(p.DrawPos, p.Map);
            }
        }
    }

    /// <summary>
    /// Peaceful Aether cultivation path: incubates an Anima Prism from pressurized Aether and crystal
    /// without harming colonists. Void Haze / Necrotic Miasma risk birthing a hostile Prism instead.
    /// </summary>
    public sealed class Building_ACAnimaIncubator : Building
    {
        public const int IncubationTicks = 120000; // 2 in-game days
        private int progressTicks;
        private CompACPipeConsumer cachedPipe;
        private CompRefuelable cachedFuel;

        public bool IsActive =>
            Spawned && !this.IsBrokenDown() && FlickUtility.WantsToBeOn(this)
            && (!AetherFlowToggleUtility.IsEnabled || (cachedPipe != null && cachedPipe.IsOperatingNow))
            && (cachedFuel != null && cachedFuel.Fuel >= 30f);

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            cachedPipe = GetComp<CompACPipeConsumer>();
            cachedFuel = GetComp<CompRefuelable>();
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null) return;
            if (!this.IsHashIntervalTick(GenTicks.TickRareInterval)) return;
            StepIncubation(GenTicks.TickRareInterval);
        }

        public void StepIncubation(int ticks)
        {
            if (!Spawned || Map == null || ticks <= 0) return;

            bool active = IsActive;
            cachedPipe?.ConsumeForTicks(ticks, active);
            if (!active) return;

            int slot = cachedPipe != null ? cachedPipe.ActiveImpuritySlot : -1;
            float speedMult = slot == TMAetherImpurityRegistry.SlotAnimaGrace ? 1.50f : 1.0f;
            progressTicks += Mathf.RoundToInt(ticks * speedMult);

            if (progressTicks >= IncubationTicks)
            {
                progressTicks = 0;
                cachedFuel?.ConsumeFuel(30f);

                bool corrupted = slot == TMAetherImpurityRegistry.SlotVoidHaze || slot == TMAetherImpurityRegistry.SlotNecrotic;
                PawnKindDef spawnKind = corrupted
                    ? AethericCrystalloidDefOf.TM_AC_Prism
                    : DefDatabase<PawnKindDef>.GetNamedSilentFail("TM_AC_AnimaPrism");
                Faction spawnFaction = corrupted
                    ? Find.FactionManager.FirstFactionOfDef(AethericCrystalloidDefOf.TM_AC_EkrianCollective)
                    : Faction.OfPlayer;

                if (spawnKind != null)
                {
                    Pawn born = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                        kind: spawnKind,
                        faction: spawnFaction,
                        context: PawnGenerationContext.NonPlayer,
                        forceGenerateNewPawn: true));
                    GenSpawn.Spawn(born, Position, Map);
                    if (corrupted && spawnFaction != null)
                    {
                        LordMaker.MakeNewLord(spawnFaction, new LordJob_AssaultColony(spawnFaction), Map, new[] { born });
                    }
                    Messages.Message(
                        (corrupted ? "TM_AC_Incubator_Corrupted" : "TM_AC_Incubator_Hatched").Translate(),
                        born,
                        corrupted ? MessageTypeDefOf.ThreatSmall : MessageTypeDefOf.PositiveEvent);
                }
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            float pct = Mathf.Clamp01((float)progressTicks / IncubationTicks) * 100f;
            string line = "TM_AC_Incubator_Progress".Translate(pct.ToString("F0"));
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref progressTicks, "ac_incubatorProgress", 0);
        }
    }

    /// <summary>
    /// Hostile incident dropping an Ekrian Collective siege hub that leaks Void Haze into AetherFlow.
    /// </summary>
    public sealed class IncidentWorker_ACCollectiveShipPartCrash : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (parms.target is not Map map) return false;
            Faction ekrian = Find.FactionManager.FirstFactionOfDef(AethericCrystalloidDefOf.TM_AC_EkrianCollective);
            if (ekrian == null || !ekrian.HostileTo(Faction.OfPlayer)) return false;
            return TryFindDropCell(map, out _);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (parms.target is not Map map) return false;
            if (!TryFindDropCell(map, out IntVec3 cell)) return false;

            Faction ekrian = Find.FactionManager.FirstFactionOfDef(AethericCrystalloidDefOf.TM_AC_EkrianCollective);
            ThingDef hubDef = AethericCrystalloidDefOf.TM_AC_CollectiveSiegeHub;
            ThingDef skyfallerDef = AethericCrystalloidDefOf.TM_AC_ShipPartIncoming;
            if (hubDef == null || skyfallerDef == null) return false;

            Thing hub = ThingMaker.MakeThing(hubDef);
            hub.SetFaction(ekrian);
            SkyfallerMaker.SpawnSkyfaller(skyfallerDef, hub, cell, map);
            SendStandardLetter(parms, new TargetInfo(cell, map));
            return true;
        }

        private static bool TryFindDropCell(Map map, out IntVec3 cell)
        {
            return CellFinderLoose.TryFindSkyfallerCell(
                AethericCrystalloidDefOf.TM_AC_ShipPartIncoming ?? ThingDefOf.DropPodIncoming,
                map,
                TerrainAffordanceDefOf.Light,
                out cell,
                extraValidator: c => c.DistanceToEdge(map) >= 14 && !c.Roofed(map) && !c.Fogged(map));
        }
    }

    /// <summary>
    /// Psi-Shield Belt comp: vanilla shield behavior whose recharge rate scales up inside dense ambient Aether.
    /// </summary>
    public sealed class CompProperties_ACPsiShield : CompProperties_Shield
    {
        public float maxAetherRechargeBonus = 0.65f;

        public CompProperties_ACPsiShield()
        {
            compClass = typeof(CompACPsiShield);
        }
    }

    public sealed class CompACPsiShield : CompShield
    {
        public override void CompTick()
        {
            base.CompTick();
            if (PawnOwner == null || !PawnOwner.Spawned || ShieldState != ShieldState.Active)
                return;

            if (!PawnOwner.IsHashIntervalTick(60))
                return;

            if (props is CompProperties_ACPsiShield p && AethericCrystalloidUtility.TrySampleLocalAether(PawnOwner, out LocalAetherCellSample sample, out _, out _))
            {
                float maxE = parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax);
                if (Energy < maxE && sample.Density > 0.40f)
                {
                    float bonus = Mathf.Clamp01((sample.Density - 0.40f) / 1.20f) * p.maxAetherRechargeBonus;
                    float recharge = parent.GetStatValue(StatDefOf.EnergyShieldRechargeRate) * bonus;
                    energy = Mathf.Min(maxE, energy + recharge);
                }
            }
        }
    }
}
