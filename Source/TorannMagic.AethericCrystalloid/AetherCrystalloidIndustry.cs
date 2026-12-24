using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;

namespace TorannMagic.AethericCrystalloid
{
    public readonly struct ACFluidProfile
    {
        public readonly int Slot;
        public readonly float SpeedMult;
        public readonly float DrainMult;
        public readonly Color GlowColor;
        public readonly float ImpurityLeakPerPulse;
        public readonly float VoidBonusShardChance;
        public readonly float WildSparkChance;

        public ACFluidProfile(
            int slot,
            float speedMult,
            float drainMult,
            Color glowColor,
            float impurityLeakPerPulse,
            float voidBonusShardChance,
            float wildSparkChance)
        {
            Slot = slot;
            SpeedMult = speedMult;
            DrainMult = drainMult;
            GlowColor = glowColor;
            ImpurityLeakPerPulse = impurityLeakPerPulse;
            VoidBonusShardChance = voidBonusShardChance;
            WildSparkChance = wildSparkChance;
        }
    }

    public static class ACFluidProfiles
    {
        private static readonly ACFluidProfile Pure = new(
            -1, 1.00f, 1.00f, new Color(0.36f, 0.78f, 1.00f), 0f, 0f, 0f);
        private static readonly ACFluidProfile Necrotic = new(
            TMAetherImpurityRegistry.SlotNecrotic, 0.85f, 1.10f, new Color(0.28f, 0.86f, 0.52f), 0.035f, 0f, 0f);
        private static readonly ACFluidProfile Wild = new(
            TMAetherImpurityRegistry.SlotWildSurge, 1.35f, 1.25f, new Color(0.84f, 0.42f, 1.00f), 0.03f, 0f, 0.08f);
        private static readonly ACFluidProfile Anima = new(
            TMAetherImpurityRegistry.SlotAnimaGrace, 1.15f, 0.85f, new Color(0.38f, 0.96f, 0.86f), 0.02f, 0f, 0f);
        private static readonly ACFluidProfile Void = new(
            TMAetherImpurityRegistry.SlotVoidHaze, 1.15f, 1.20f, new Color(0.90f, 0.24f, 0.44f), 0.045f, 0.12f, 0f);

        public static ACFluidProfile Get(int slot) => slot switch
        {
            0 => Necrotic,
            1 => Wild,
            2 => Anima,
            3 => Void,
            _ => Pure
        };
    }

    public class CompProperties_ACPipeConsumer : CompProperties
    {
        public float maxBufferUnits = 40f;
        public float baseDrainPerSecond = 0.10f;
        public float minOperatingUnits = 0.20f;
        public bool suppressGlowerWhenUnpressurized = true;
        public bool emitImpurityWhenActive = true;
        public int impurityPulseIntervalTicks = 500;

        public CompProperties_ACPipeConsumer()
        {
            compClass = typeof(CompACPipeConsumer);
        }
    }

    /// <summary>
    /// Pressurized Aether pipe consumer for Crystalloid industry and synthesis buildings.
    /// Runs without CompPowerTrader so buildings are naturally immune to Solar Flares and EMP.
    /// </summary>
    public sealed class CompACPipeConsumer : ThingComp, IAetherPipeConsumer, IThingGlower
    {
        private const float SwitchTransitionRatio = 0.35f;

        private float bufferedUnits;
        private int activeImpuritySlot = -1;
        private int pulseAccumTicks;
        private int lastGlowerSlot = -99;
        private bool wasOperating;
        private CompGlower cachedGlower;

        public CompProperties_ACPipeConsumer Props => (CompProperties_ACPipeConsumer)props;
        public float BufferedUnits => bufferedUnits;
        public int ActiveImpuritySlot => activeImpuritySlot;
        public ACFluidProfile CurrentProfile => ACFluidProfiles.Get(activeImpuritySlot);

        public bool IsSwitchedOn =>
            parent != null
            && !parent.IsBrokenDown()
            && FlickUtility.WantsToBeOn(parent);

        public bool IsOperatingNow =>
            AetherFlowToggleUtility.IsEnabled
            && parent != null
            && parent.Spawned
            && IsSwitchedOn
            && bufferedUnits >= Props.minOperatingUnits;

        public bool CanAcceptFromPipe =>
            AetherFlowToggleUtility.IsEnabled
            && parent != null
            && parent.Spawned
            && !parent.IsBrokenDown()
            && bufferedUnits < Props.maxBufferUnits - 0.05f;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            cachedGlower = parent.GetComp<CompGlower>();
            SyncGlower(force: true);
        }

        public float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits)
        {
            if (!CanAcceptFromPipe || offeredPipeUnits <= 0.0001f) return 0f;
            if (bufferedUnits > 0.5f && activeImpuritySlot != impuritySlot)
            {
                if (bufferedUnits > Props.maxBufferUnits * SwitchTransitionRatio)
                    return 0f;
            }
            activeImpuritySlot = impuritySlot;
            float space = Mathf.Max(0f, Props.maxBufferUnits - bufferedUnits);
            float take = Mathf.Min(offeredPipeUnits, space);
            bufferedUnits += take;
            SyncGlower(force: false);
            return take;
        }

        public void SetBufferForTesting(float units, int impuritySlot = -1)
        {
            bufferedUnits = Mathf.Clamp(units, 0f, Props.maxBufferUnits);
            activeImpuritySlot = impuritySlot;
            SyncGlower(force: true);
        }

        public bool ConsumeForTicks(int ticks, bool activeWork, MapComponent_AetherFlow flowOverride = null)
        {
            if (ticks <= 0) return IsOperatingNow;
            if (!AetherFlowToggleUtility.IsEnabled || !IsSwitchedOn || bufferedUnits < Props.minOperatingUnits)
            {
                SyncGlower(force: false);
                return false;
            }

            ACFluidProfile profile = CurrentProfile;
            float drainFactor = activeWork ? 1.0f : 0.12f;
            float drain = Props.baseDrainPerSecond * (ticks / 60f) * profile.DrainMult * drainFactor;
            bufferedUnits = Mathf.Max(0f, bufferedUnits - drain);

            if (activeWork && Props.emitImpurityWhenActive && activeImpuritySlot >= 0 && profile.ImpurityLeakPerPulse > 0f)
            {
                pulseAccumTicks += ticks;
                if (pulseAccumTicks >= Props.impurityPulseIntervalTicks)
                {
                    pulseAccumTicks = 0;
                    MapComponent_AetherFlow flow = flowOverride ?? parent?.Map?.GetComponent<MapComponent_AetherFlow>();
                    flow?.InjectAetherAt(parent.Position, 0f, activeImpuritySlot, profile.ImpurityLeakPerPulse);
                }
            }

            SyncGlower(force: false);
            return bufferedUnits >= Props.minOperatingUnits;
        }

        public bool ShouldBeLitNow() => !Props.suppressGlowerWhenUnpressurized || IsOperatingNow;

        private void SyncGlower(bool force)
        {
            if (cachedGlower == null) return;
            bool op = IsOperatingNow;
            if (!force && op == wasOperating && lastGlowerSlot == activeImpuritySlot)
                return;

            wasOperating = op;
            lastGlowerSlot = activeImpuritySlot;
            Color c = CurrentProfile.GlowColor;
            cachedGlower.GlowColor = new ColorInt(
                Mathf.RoundToInt(c.r * 255f),
                Mathf.RoundToInt(c.g * 255f),
                Mathf.RoundToInt(c.b * 255f),
                0);
            if (parent?.Map != null)
            {
                parent.Map.glowGrid?.DirtyCell(parent.Position);
            }
        }

        public override string CompInspectStringExtra()
        {
            if (!AetherFlowToggleUtility.IsEnabled)
                return "TM_AC_Status_FlowDisabled".TranslateSimple();

            string fluid = AetherFluidUtility.GetSlotLabel(activeImpuritySlot);
            string status = IsOperatingNow
                ? "TM_AC_Status_Pressurized".Translate(bufferedUnits.ToString("F1"), Props.maxBufferUnits.ToString("F0"), fluid)
                : "TM_AC_Status_Unpressurized".Translate(bufferedUnits.ToString("F1"), Props.maxBufferUnits.ToString("F0"));
            return status;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref bufferedUnits, "ac_bufferedUnits", 0f);
            Scribe_Values.Look(ref activeImpuritySlot, "ac_activeImpuritySlot", -1);
            Scribe_Values.Look(ref pulseAccumTicks, "ac_pulseAccumTicks", 0);
        }
    }

    public class CompProperties_ACRefiner : CompProperties
    {
        public ThingDef thingToSpawn;
        public int spawnCount = 2;
        public IntRange spawnIntervalRange = new(5000, 5600);
        public bool requiresAetherPipe = true;
        public bool requiresFuel = false;
        public float fuelCostPerBatch = 10f;
        public ThingDef bonusVoidThingDef;
        public int bonusVoidCount = 1;
        public float bonusVoidChance = 0.12f;

        public CompProperties_ACRefiner()
        {
            compClass = typeof(CompACRefiner);
        }
    }

    /// <summary>
    /// Clean, bug-free replacement for Crystalloid's CompRefiner.
    /// Fixes the original power/fuel OR bug, only drains crystal fuel when completing a batch,
    /// and scales output speed/side-effects directly from the piped Aether fluid aspect.
    /// </summary>
    public sealed class CompACRefiner : ThingComp
    {
        private int progressRemainingTicks;
        private CompACPipeConsumer cachedPipe;
        private CompRefuelable cachedFuel;

        public CompProperties_ACRefiner Props => (CompProperties_ACRefiner)props;
        public int ProgressRemainingTicks => progressRemainingTicks;

        public bool CanRunNow()
        {
            if (parent == null || !parent.Spawned || parent.IsBrokenDown())
                return false;
            if (!FlickUtility.WantsToBeOn(parent))
                return false;
            if (Props.requiresAetherPipe && (cachedPipe == null || !cachedPipe.IsOperatingNow))
                return false;
            if (Props.requiresFuel && (cachedFuel == null || cachedFuel.Fuel < Props.fuelCostPerBatch))
                return false;
            return true;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            cachedPipe = parent.GetComp<CompACPipeConsumer>();
            cachedFuel = parent.GetComp<CompRefuelable>();
            if (!respawningAfterLoad && progressRemainingTicks <= 0)
            {
                ResetCountdown();
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (parent == null || !parent.Spawned || parent.Map == null) return;
            if (parent.IsHashIntervalTick(60))
            {
                StepRefining(60);
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (parent == null || !parent.Spawned || parent.Map == null) return;
            if (parent.def.tickerType == TickerType.Rare)
            {
                StepRefining(GenTicks.TickRareInterval);
            }
        }

        /// <summary>
        /// Pure step method callable from unit tests and ticks.
        /// Returns true if a batch completed and spawned output.
        /// </summary>
        public bool StepRefining(int ticks)
        {
            if (ticks <= 0) return false;
            bool running = CanRunNow();
            cachedPipe?.ConsumeForTicks(ticks, running);
            if (!running) return false;

            float speedMult = cachedPipe != null ? cachedPipe.CurrentProfile.SpeedMult : 1f;
            int effectiveStep = Mathf.Max(1, Mathf.RoundToInt(ticks * speedMult));
            progressRemainingTicks -= effectiveStep;

            if (progressRemainingTicks <= 0)
            {
                return TryCompleteBatch();
            }
            return false;
        }

        public bool TryCompleteBatch()
        {
            if (Props.thingToSpawn == null || parent == null || !parent.Spawned || parent.Map == null)
            {
                ResetCountdown();
                return false;
            }

            if (Props.requiresFuel && (cachedFuel == null || cachedFuel.Fuel < Props.fuelCostPerBatch))
            {
                return false;
            }

            // Consume crystal fuel ONLY on an actual completed batch (no wasted fuel while idle/full).
            if (Props.requiresFuel && cachedFuel != null)
            {
                cachedFuel.ConsumeFuel(Props.fuelCostPerBatch);
            }

            Thing output = ThingMaker.MakeThing(Props.thingToSpawn);
            output.stackCount = Props.spawnCount;
            GenPlace.TryPlaceThing(output, parent.Position, parent.Map, ThingPlaceMode.Near);

            int slot = cachedPipe != null ? cachedPipe.ActiveImpuritySlot : -1;
            ACFluidProfile profile = ACFluidProfiles.Get(slot);

            // Synthesis bonus: Void Haze can crystallize an extra Ekrian Shard at the cost of a Void leak.
            if (Props.bonusVoidThingDef != null
                && slot == TMAetherImpurityRegistry.SlotVoidHaze
                && Rand.Chance(Mathf.Max(Props.bonusVoidChance, profile.VoidBonusShardChance)))
            {
                Thing bonus = ThingMaker.MakeThing(Props.bonusVoidThingDef);
                bonus.stackCount = Props.bonusVoidCount;
                GenPlace.TryPlaceThing(bonus, parent.Position, parent.Map, ThingPlaceMode.Near);
                parent.Map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(parent.Position, 0f, TMAetherImpurityRegistry.SlotVoidHaze, 0.15f);
            }

            // Wild Surge spark discharge risk.
            if (slot == TMAetherImpurityRegistry.SlotWildSurge && Rand.Chance(profile.WildSparkChance))
            {
                parent.Map.GetComponent<MapComponent_AetherFlow>()?.InjectAetherAt(parent.Position, 0.10f, TMAetherImpurityRegistry.SlotWildSurge, 0.08f);
                FleckMaker.ThrowMicroSparks(parent.DrawPos, parent.Map);
            }

            ResetCountdown();
            return true;
        }

        private void ResetCountdown()
        {
            progressRemainingTicks = Props.spawnIntervalRange.RandomInRange;
        }

        public override string CompInspectStringExtra()
        {
            if (Props.thingToSpawn == null) return null;
            if (!CanRunNow())
            {
                if (Props.requiresFuel && (cachedFuel == null || cachedFuel.Fuel < Props.fuelCostPerBatch))
                    return "TM_AC_Refiner_NeedFuel".Translate(Props.fuelCostPerBatch.ToString("F0"));
                return null;
            }

            float speedMult = cachedPipe != null ? cachedPipe.CurrentProfile.SpeedMult : 1f;
            int estTicks = Mathf.Max(1, Mathf.RoundToInt(progressRemainingTicks / Mathf.Max(0.1f, speedMult)));
            string itemLabel = GenLabel.ThingLabel(Props.thingToSpawn, null, Props.spawnCount);
            return "TM_AC_Refiner_NextBatch".Translate(itemLabel, GenDate.ToStringTicksToPeriod(estTicks))
                + $" ({Mathf.RoundToInt(speedMult * 100f)}%)";
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref progressRemainingTicks, "ac_refinerRemainingTicks", 0);
        }
    }

    public class CompProperties_ACResonancePower : CompProperties_Power
    {
        public float passiveFraction = 0.50f;
        public float activeFraction = 0.50f;

        public CompProperties_ACResonancePower()
        {
            compClass = typeof(CompPowerPlantACResonance);
        }
    }

    /// <summary>
    /// Replaces Crystalloid's CompPowerPlantPsionicField.
    /// Reads live ambient Aether density directly from MapComponent_AetherFlow (no hidden duplicate grid).
    /// Also boosts output slightly when connected to a pressurized Aether conduit.
    /// </summary>
    public sealed class CompPowerPlantACResonance : CompPowerPlant
    {
        private float cachedOutput;
        private int lastDensityPct = 50;
        private CompACPipeConsumer cachedPipe;
        private MapComponent_AetherFlow cachedFlow;

        protected override float DesiredPowerOutput => cachedOutput;

        public static float ComputeOutputWatts(
            float basePowerConsumptionNeg,
            float passiveFraction,
            float activeFraction,
            bool flowActive,
            float avgDensity,
            bool pipeBoostActive)
        {
            float baseWatts = Mathf.Abs(basePowerConsumptionNeg);
            if (!flowActive)
            {
                // Neutral 75% output when Aether Flow is disabled.
                return baseWatts * 0.75f;
            }

            float norm = Mathf.Clamp01(avgDensity / 1.50f);
            float bonus = pipeBoostActive ? 0.25f : 0f;
            return baseWatts * (passiveFraction + activeFraction * Mathf.Clamp01(norm + bonus));
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            cachedPipe = parent.GetComp<CompACPipeConsumer>();
            cachedFlow = parent.Map?.GetComponent<MapComponent_AetherFlow>();
            Recalculate();
        }

        public override void CompTick()
        {
            base.CompTick();
            if (parent == null || !parent.Spawned) return;
            if (!PowerOn)
            {
                cachedOutput = 0f;
                return;
            }
            if (parent.IsHashIntervalTick(200))
            {
                Recalculate();
            }
        }

        private void Recalculate()
        {
            if (parent?.Map == null || props is not CompProperties_ACResonancePower rp)
            {
                cachedOutput = 0f;
                return;
            }

            bool flowEnabled = AetherFlowToggleUtility.IsEnabled;
            float avgDensity = 0.5f;
            if (flowEnabled)
            {
                var flow = cachedFlow ?? (cachedFlow = parent.Map.GetComponent<MapComponent_AetherFlow>());
                if (flow != null)
                {
                    CellRect rect = parent.OccupiedRect();
                    float sum = 0f;
                    int count = 0;
                    foreach (IntVec3 c in rect)
                    {
                        if (c.InBounds(parent.Map))
                        {
                            sum += flow.SampleCell(c).Density;
                            count++;
                        }
                    }
                    avgDensity = count > 0 ? sum / count : 0f;
                }
            }

            var pipe = cachedPipe ?? (cachedPipe = parent.GetComp<CompACPipeConsumer>());
            bool pipeBoost = pipe != null && pipe.ConsumeForTicks(200, true);
            lastDensityPct = Mathf.RoundToInt(avgDensity * 100f);

            cachedOutput = ComputeOutputWatts(
                Props.PowerConsumption,
                rp.passiveFraction,
                rp.activeFraction,
                flowEnabled,
                avgDensity,
                pipeBoost);
        }

        public override string CompInspectStringExtra()
        {
            string baseStr = base.CompInspectStringExtra();
            string extra = "TM_AC_Power_AmbientReadout".Translate(lastDensityPct);
            return string.IsNullOrEmpty(baseStr) ? extra : baseStr + "\n" + extra;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref cachedOutput, "ac_cachedOutput", 0f);
            Scribe_Values.Look(ref lastDensityPct, "ac_lastDensityPct", 50);
        }
    }

    /// <summary>
    /// Compact crystalline Aether sensor replacing Crystalloid's PsionicFieldScanner.
    /// Reports live local Aether density, dominant fluid, and pressure without fabricating free energy.
    /// </summary>
    public sealed class Building_ACResonanceLens : Building
    {
        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            if (!AetherFlowToggleUtility.IsEnabled || !Spawned || Map == null)
                return baseStr;

            var flow = Map.GetComponent<MapComponent_AetherFlow>();
            if (flow == null) return baseStr;

            LocalAetherCellSample s = flow.SampleCell(Position);
            int pct = Mathf.RoundToInt(s.Density * 100f);
            int domSlot = -1;
            float maxVal = 0f;
            if (s.Impurity0 > maxVal) { maxVal = s.Impurity0; domSlot = 0; }
            if (s.Impurity1 > maxVal) { maxVal = s.Impurity1; domSlot = 1; }
            if (s.Impurity2 > maxVal) { maxVal = s.Impurity2; domSlot = 2; }
            if (s.Impurity3 > maxVal) { maxVal = s.Impurity3; domSlot = 3; }
            if (maxVal < 0.02f) domSlot = -1;

            string line = "TM_AC_Lens_Readout".Translate(pct, AetherFluidUtility.GetSlotLabel(domSlot));
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }
}
