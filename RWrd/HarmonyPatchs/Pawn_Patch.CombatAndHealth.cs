using HarmonyLib;
using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Electromagnetic.Core;
using UnityEngine;
using System.Net.NetworkInformation;
using System.Linq;
using Electromagnetic.Abilities;
using Electromagnetic.Setting;
using System.Reflection;
using Unity.Jobs;
using Electromagnetic.ModExtension;
using System.Security.Cryptography;
using static Verse.DamageWorker;
using RimWorld.Planet;

namespace Electromagnetic.HarmonyPatchs
{
    public partial class Pawn_Patch
    {
        //近战中穿插使用技能
        [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.JobTrackerTick))]
        static class PlayerAutoCastPatch
        {
            private sealed class Request
            {
                public Job source;
                public Pawn foe;
                public Job cast;
                public int tick;
            }

            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, Request>
                pending = new System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, Request>();

            private static bool CanPlan(Pawn pawn, out Job cur, out Hediff_RWrd_PowerRoot root)
            {
                cur = pawn?.CurJob;
                root = null;
                if (cur == null || pawn.Faction != Faction.OfPlayer || !pawn.Drafted
                    || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.InMentalState
                    || pawn.abilities == null || pawn.stances == null || pawn.stances.FullBodyBusy
                    || cur.ability != null || pawn.jobs.jobQueue.AnyPlayerForced
                    || pawn.carryTracker?.CarriedThing is Pawn) return false;
                if (cur.def != JobDefOf.Wait_Combat &&
                    ((cur.def != JobDefOf.AttackMelee && cur.def != JobDefOf.AttackStatic)
                        || !cur.def.suspendable)) return false;
                root = pawn.GetPowerRoot();
                return root?.energy != null && !root.SelfDestruction
                    && !WargodDeathUtility.HasDyingHediff(pawn);
            }

            private static bool AllowAttack(Pawn pawn, Job cur)
            {
                return !pawn.WorkTagIsDisabled(WorkTags.Violent)
                    && (cur.def != JobDefOf.Wait_Combat
                        || (cur.canUseRangedWeapon && pawn.drafter?.FireAtWill == true));
            }

            private static Ability HealFor(Pawn pawn, Hediff_RWrd_PowerRoot root)
            {
                if (!root.autoCellInCombat || !pawn.NeedsRWrdSelfHeal()) return null;
                Ability heal = pawn.GetRWrdSelfHealAbility();
                if (heal == null || !heal.CanQueueCast || heal.GizmoDisabled(out _)) return null;
                if (heal is RWrd_AbilityBase rw && rw.mastery < 0f) return null;
                return heal;
            }

            private static bool Ready(RWrd_PsyCastBase skill, Hediff_RWrd_PowerRoot root)
            {
                if (!skill.autoCast || skill.verb == null || skill.outputPower <= 0f) return false;
                var cost = skill.CompOfType<CompAbilityEffect_ReduceEnergy>();
                return cost != null && cost.Props.isAttack && skill.GizmosVisible()
                    && skill.CanQueueCast && !skill.GizmoDisabled(out _)
                    && root.energy.energy >= -Mathf.Floor(cost.EnergyReduce * skill.outputPower);
            }

            private static Job Choose(Pawn pawn, Job cur, Hediff_RWrd_PowerRoot root, Pawn melee)
            {
                bool idle = cur.def == JobDefOf.Wait_Combat;
                Pawn foe = melee ?? (idle ? null : cur.targetA.Thing as Pawn);
                if ((!idle || melee != null) && !ValidEnemy(pawn, foe)) return null;
                if (root.autoCellInCombat && (foe != null || CombatThreat.HasRecentEnemy(pawn)))
                {
                    Job heal = HealFor(pawn, root)?.GetJob(pawn, pawn);
                    if (heal != null) return heal;
                }
                if (!AllowAttack(pawn, cur)) return null;
                List<RWrd_PsyCastBase> ready = null;
                float range = 0f;
                foreach (Ability item in pawn.abilities.abilities)
                {
                    if (!(item is RWrd_PsyCastBase skill) || !Ready(skill, root)) continue;
                    ready ??= new List<RWrd_PsyCastBase>();
                    ready.Add(skill);
                    range = Mathf.Max(range, skill.verb.EffectiveRange);
                }
                if (ready == null) return null;
                return foe != null ? PickJob(pawn, foe, ready) : FindIdleCast(pawn, ready, range);
            }

            public static bool TryReserve(Pawn pawn, Pawn foe)
            {
                if (foe == null || !CanPlan(pawn, out Job cur, out var root)
                    || !ValidEnemy(pawn, foe)) return false;
                if (cur.def != JobDefOf.Wait_Combat && cur.targetA.Thing != foe) return false;
                int now = Find.TickManager.TicksGame;
                if (pending.TryGetValue(pawn, out var old))
                {
                    if (old.tick == now && old.source == cur && old.foe == foe) return true;
                    pending.Remove(pawn);
                }
                Job cast = Choose(pawn, cur, root, foe);
                if (cast == null) return false;
                pending.Add(pawn, new Request { source = cur, foe = foe, cast = cast, tick = now });
                return true;
            }

            private static bool StillValid(Pawn pawn, Job cur, Hediff_RWrd_PowerRoot root, Request req)
            {
                if (cur != req.source || Find.TickManager.TicksGame - req.tick > 1
                    || !ValidEnemy(pawn, req.foe)) return false;
                if (cur.def != JobDefOf.Wait_Combat && cur.targetA.Thing != req.foe) return false;
                Ability a = req.cast.ability;
                if (a == null || !pawn.abilities.abilities.Contains(a)) return false;
                if (req.cast.targetA.Thing == pawn) return HealFor(pawn, root) == a;
                if (!AllowAttack(pawn, cur) || !(a is RWrd_PsyCastBase skill) || !Ready(skill, root))
                    return false;
                LocalTargetInfo target = req.cast.targetA;
                var wind = skill.CompOfType<CompAbilityEffect_WindBlade>();
                if (wind != null && target.Cell != req.foe.Position) return false;
                return skill.verb.CanHitTarget(target) && skill.verb.ValidateTarget(target, false)
                    && skill.CanApplyOn(target) && (wind == null || wind.AICanTargetNow(target));
            }

            [HarmonyPrefix]
            public static void Prefix(Pawn ___pawn)
            {
                Pawn pawn = ___pawn;
                if (pawn == null || pawn.Faction != Faction.OfPlayer) return;
                bool reserved = pending.TryGetValue(pawn, out var req);
                if (reserved) pending.Remove(pawn);
                if (!reserved && (!pawn.Drafted || pawn.stances == null
                    || (!pawn.IsHashIntervalTick(15)
                        && pawn.stances.lastTickFullBodyBusy != Find.TickManager.TicksGame - 1))) return;
                if (!CanPlan(pawn, out Job cur, out var root)) return;
                if (reserved && !StillValid(pawn, cur, root, req)) return;
                Job cast = reserved ? req.cast : Choose(pawn, cur, root, null);
                if (cast == null || pawn.CurJob != cur) return;
                pawn.jobs.StartJob(cast, JobCondition.InterruptForced,
                    resumeCurJobAfterwards: cur.def != JobDefOf.Wait_Combat, cancelBusyStances: false);
            }

            private static bool ValidEnemy(Pawn pawn, Pawn foe)
            {
                return foe != null && foe != pawn && foe.Spawned && foe.Map == pawn.Map
                    && !foe.Dead && !foe.Downed && foe.HostileTo(pawn)
                    && !foe.IsHiddenFromPlayer() && !WargodDeathUtility.HasDyingHediff(foe);
            }

            private static Job FindIdleCast(Pawn pawn, List<RWrd_PsyCastBase> ready, float range)
            {
                var foes = new List<Pawn>();
                foreach (var entry in pawn.Map.attackTargetsCache.GetPotentialTargetsFor(pawn))
                {
                    Pawn foe = entry.Thing as Pawn;
                    if (!ValidEnemy(pawn, foe) || !pawn.Position.InHorDistOf(foe.Position, range)
                        || foe.ThreatDisabled(pawn) || !GenHostility.IsActiveThreatToPlayer(foe)) continue;
                    foes.Add(foe);
                }
                foes.SortBy(f => (f.Position - pawn.Position).LengthHorizontalSquared);
                for (int i = 0; i < foes.Count && i < 8; i++)
                {
                    Job job = PickJob(pawn, foes[i], ready);
                    if (job != null) return job;
                }
                return null;
            }

            private static Job PickJob(Pawn pawn, Pawn foe, List<RWrd_PsyCastBase> ready)
            {
                if (!ValidEnemy(pawn, foe)) return null;
                RWrd_PsyCastBase pick = null;
                LocalTargetInfo aim = LocalTargetInfo.Invalid;
                int count = 0;
                foreach (var skill in ready)
                {
                    var wind = skill.CompOfType<CompAbilityEffect_WindBlade>();
                    LocalTargetInfo target = wind == null
                        ? new LocalTargetInfo(foe) : new LocalTargetInfo(foe.Position);
                    if (!skill.verb.CanHitTarget(target) || !skill.verb.ValidateTarget(target, false)
                        || !skill.CanApplyOn(target) || (wind != null && !wind.AICanTargetNow(target))) continue;
                    if (Rand.Range(0, ++count) != 0) continue;
                    pick = skill;
                    aim = target;
                }
                return pick?.GetJob(aim, aim);
            }
        }
        //NPC近战中穿插使用技能
        [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.JobTrackerTick))]
        class AIUseAbilityInsteadOfMeleePatch
        {
            [HarmonyPrefix]
            public static void Prefix(Pawn ___pawn)
            {
                Pawn pawn = ___pawn;
                Job cur = pawn?.CurJob;
                if (cur == null || (cur.def != JobDefOf.AttackMelee && cur.def != JobDefOf.AttackStatic)
                    || pawn.Faction == Faction.OfPlayer || !pawn.Spawned || pawn.Dead || pawn.Downed
                    || pawn.abilities == null || cur.ability != null || !cur.def.suspendable
                    || pawn.stances == null || pawn.stances.FullBodyBusy) return;
                var root = pawn.GetPowerRoot();
                if (root?.energy == null) return;
                int now = Find.TickManager.TicksGame;
                if (root.nextNpcCastCheck < 0)
                    root.nextNpcCastCheck = now + (pawn.thingIDNumber & int.MaxValue) % 45;
                if (now < root.nextNpcCastCheck) return;
                root.nextNpcCastCheck = now + 45;
                if (WargodDeathUtility.HasDyingHediff(pawn)) return;

                Pawn foe = cur.targetA.Thing as Pawn;
                if (foe == null || !foe.Spawned || foe.Map != pawn.Map || foe.Dead || foe.Downed
                    || !foe.HostileTo(pawn) || WargodDeathUtility.HasDyingHediff(foe)) return;
                Job next = pawn.NeedsRWrdSelfHeal() ? pawn.TryMakeRWrdSelfHealJob() : null;
                if (next == null) next = PickAttack(pawn, foe, root);
                if (next == null || pawn.CurJob != cur) return;
                pawn.jobs.StartJob(next, JobCondition.InterruptForced,
                    resumeCurJobAfterwards: true, cancelBusyStances: false);
            }

            private static Job PickAttack(Pawn pawn, Pawn foe, Hediff_RWrd_PowerRoot root)
            {
                Ability pick = null;
                LocalTargetInfo aim = LocalTargetInfo.Invalid;
                int count = 0;
                foreach (Ability a in pawn.abilities.AICastableAbilities(foe, offensive: true))
                {
                    if (a?.verb == null) continue;
                    bool ours = a is RWrd_PsyCastBase;
                    LocalTargetInfo target = ours && a.CompOfType<CompAbilityEffect_WindBlade>() != null
                        ? new LocalTargetInfo(foe.Position) : new LocalTargetInfo(foe);
                    if (!a.verb.CanHitTarget(target) || !a.verb.ValidateTarget(target, false)
                        || !a.AICanTargetNow(target)) continue;
                    if (!ours)
                    {
                        if (pick == null) return a.GetJob(target, target);
                        continue;
                    }
                    var skill = (RWrd_PsyCastBase)a;
                    var cost = skill.CompOfType<CompAbilityEffect_ReduceEnergy>();
                    if (skill.mastery < 0f || skill.outputPower <= 0f) continue;
                    if (cost != null && root.energy.energy < -Mathf.Floor(cost.EnergyReduce * skill.outputPower))
                        continue;
                    if (Rand.Range(0, ++count) != 0) continue;
                    pick = a;
                    aim = target;
                }
                return pick?.GetJob(aim, aim);
            }
        }
        // 细胞重组AI使用patch
        [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "TryGiveJob")]
        class AICellRecombinationPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn, ref Job __result)
            {
                if (WargodDeathUtility.HasDyingHediff(pawn))
                {
                    __result = null;
                    return false;
                }
                if (!pawn.NeedsRWrdSelfHeal()) return true;

                Ability heal = pawn.GetRWrdSelfHealAbility();
                if (heal == null) return true;

                Job job = heal.GetJob(new LocalTargetInfo(pawn), new LocalTargetInfo(pawn));
                if (job == null) return true;

                __result = job;
                return false;
            }
        }
        // 友军AI使用细胞重组自愈
        [HarmonyPatch(typeof(JobGiver_SelfTend))]
        [HarmonyPatch("TryGiveJob")]
        class JobGiver_SelfTend_TryGiveJob_Patch
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn pawn, ref Job __result)
            {
                if (pawn == null || !pawn.NeedsRWrdSelfHeal()) return;
                if (pawn.Faction == Faction.OfPlayer || pawn.IsColonistPlayerControlled) return;

                Job job = pawn.TryMakeRWrdSelfHealJob();
                if (job != null) __result = job;
            }
        }
        /*[HarmonyPatch(typeof(JobGiver_AIFightEnemy), nameof(JobGiver_AIFightEnemy.GetAbilityJob))]
        class AIBugTest
        {
            public static void Postfix(Pawn pawn, Thing enemyTarget, Job __result)
            {
                if (__result == null) return;
                if (pawn == null) return; if (enemyTarget == null) return;
                if (!pawn.IsHavePowerRoot()) return;
                Ability a = __result.ability;
                if (a == null) return;
                Log.Message($"{pawn}: canCast={a.CanCast} canApply={(a.def.HasAreaOfEffect ? true : a.CanApplyOn((LocalTargetInfo)enemyTarget))} " +
            $"canHit={a.verb.CanHitTarget(enemyTarget)} canReach={pawn.CanReach(enemyTarget, PathEndMode.Touch, Danger.Deadly)} " +
            $"job={(a.def.jobDef != null ? a.def.jobDef.defName : "no JobDef")} warmup={a.def.verbProperties.warmupTime}");
            }
        }*/
        //电弧激发补丁
        [HarmonyPatch(typeof(Projectile), "Impact")]
        class LightningBoltPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Projectile __instance, bool blockedByShield = false)
            {
                if (__instance is TeslaProjectile)
                {
                    if (!blockedByShield && __instance.def.projectile.landedEffecter != null)
                    {
                        __instance.def.projectile.landedEffecter.Spawn(__instance.ExactPosition.ToIntVec3(), __instance.Map, 1f).Cleanup();
                    }
                    __instance.Destroy(DestroyMode.Vanish);
                    return false;
                }
                return true;
            }
        }
        // Pawn伤害patch
        [HarmonyPatch(typeof(Verb_MeleeAttackDamage))]
        [HarmonyPatch("DamageInfosToApply")]
        class DamagePatch
        {
            [HarmonyPrefix]
            public static bool DamageInfosToApply_Prefix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target, ref IEnumerable<DamageInfo> __result)
            {
                try
                {
                    if (__instance.CasterIsPawn && __instance.CasterPawn != null)
                    {
                        Pawn casterPawn = __instance.CasterPawn;

                        Hediff_RWrd_PowerRoot root = casterPawn.GetPowerRoot();
                        if (root != null)
                        {
                            int acr = root.energy.AvailableCompleteRealm();
                            int pff = root.energy.PowerFlowFactor(true);
                            float cr = root.energy.completerealm;
                            /*Log.Message($"[RWrdDamage] enter {casterPawn.LabelShortCap} verb={__instance.GetType().Name} casterIsPawn={__instance.CasterIsPawn}");
                            Log.Message($"[RWrdDamage] acr={acr} pff={pff} level={level} powerflow={root.energy.powerflow} heart={casterPawn.GetHeartHealthPercent():P0} cr={root.energy.completerealm}");*/
                            if (root.energy.Multiplier >= 1)
                            {
                                float num = __instance.verbProps.meleeDamageBaseAmount;
                                bool useNormalTool = false;
                                Tool tool = null;
                                if (casterPawn.Tools.Contains(__instance.tool))
                                {
                                    num = __instance.verbProps.AdjustedMeleeDamageAmount(__instance, __instance.CasterPawn);
                                }
                                else
                                {
                                    useNormalTool = true;
                                    int randomNum = UnityEngine.Random.Range(0, 2);
                                    tool = casterPawn.Tools[Math.Min(randomNum, casterPawn.Tools.Count - 1)];
                                    /*Log.Message($"Random tool: {tool}");*/
                                    num = __instance.verbProps.AdjustedMeleeDamageAmount(tool, casterPawn, __instance.EquipmentSource, __instance.HediffCompSource);
                                }
                                /*string toolTxt = __instance.tool != null ? __instance.tool.label : "null";
                                string equipmentTxt = __instance.EquipmentSource != null ? __instance.EquipmentSource.def.defName : "null";
                                string hediffCompSourceTxt = __instance.HediffCompSource != null ? __instance.HediffCompSource.Def.defName : "null";
                                Log.Message($"Default melee damage: {num}, Tool: {toolTxt}, Equipment: {equipmentTxt}, HediffCompSource: {hediffCompSourceTxt}");*/
                                float armorPenetration = __instance.verbProps.AdjustedArmorPenetration(__instance, __instance.CasterPawn);
                                armorPenetration += cr * 4;
                                num = Rand.Range(num * 0.8f, num * 1.2f);
                                bool socialFight = casterPawn.MentalStateDef == MentalStateDefOf.SocialFighting;
                                bool noFightDeath = socialFight && root.noFightDeath == true;
                                if (!noFightDeath) num = Tools.FinalDamage(root, num);
                                if (useNormalTool && !RWrdSettings.DisabledWeaponDestruction)
                                {
                                    num += tool.AdjustedBaseMeleeDamageAmount(__instance.EquipmentSource, __instance.verbProps.meleeDamageDef);
                                    int hpDown = Mathf.CeilToInt(root.energy.Multiplier);
                                    __instance.EquipmentSource?.TakeDamage(new DamageInfo(DamageDefOf.Crush, hpDown, armorPenetration, -1, casterPawn));
                                }
                                /*Log.Message($"EM melee damage: {num}");*/
                                num *= root.energy.outputPower;
                                bool ReachLimit = root.energy.level == root.energy.LevelMax && root.energy.exp == root.energy.MaxExp;
                                if (target.Thing is Pawn && !ReachLimit)
                                {
                                    root.pendingMeleeExp = true;
                                    root.pendingMeleeExpTick = Find.TickManager.TicksGame;
                                }

                                Need need = casterPawn.needs.TryGetNeed<Need_Training>();
                                if (need != null) need.CurLevel += 0.001f;

                                List<DamageInfo> damageInfos = new List<DamageInfo>();
                                DamageDef def = __instance.verbProps.meleeDamageDef;
                                ThingDef source = __instance.EquipmentSource != null ? __instance.EquipmentSource.def : casterPawn.def;
                                QualityCategory weaponQuality = QualityCategory.Normal;
                                if (__instance.EquipmentSource != null) __instance.EquipmentSource.TryGetQuality(out weaponQuality);
                                BodyPartGroupDef bodyPartGroupDef = __instance.verbProps.AdjustedLinkedBodyPartsGroup(__instance.tool);
                                HediffDef hediffDef = __instance.HediffCompSource != null ? __instance.HediffCompSource.Def : null;
                                Vector3 direction = (target.Thing.Position - casterPawn.Position).ToVector3();
                                DamageInfo damageInfo = new DamageInfo(def, num, armorPenetration, -1f, casterPawn, null, source, DamageInfo.SourceCategory.ThingOrUnknown, null, false, true, QualityCategory.Normal, true);
                                damageInfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
                                damageInfo.SetWeaponBodyPartGroup(bodyPartGroupDef);
                                damageInfo.SetWeaponHediff(hediffDef);
                                damageInfo.SetAngle(direction);
                                damageInfo.SetTool(__instance.tool);
                                damageInfo.SetWeaponQuality(weaponQuality);
                                damageInfos.Add(damageInfo);

                                float radius = 0.7f + (float)Math.Ceiling(root.energy.AvailableLevel / 20f) * 0.5f;
                                if (root.energy.IsUltimate)
                                {
                                    radius += 1.8f;
                                }
                                List<Thing> list = new List<Thing>
                                {
                                    target.Thing
                                };
                                foreach (Pawn pawn2 in casterPawn.MapHeld.mapPawns.AllPawns)
                                {
                                    bool flag = Tools.NotMyEnemy(casterPawn, pawn2);
                                    if (flag)
                                    {
                                        list.Add(pawn2);
                                    }
                                }
                                radius *= RWrdSettings.WaveRangeFactor * root.energy.waveRange;
                                radius = Math.Min(radius, 56);
                                int waveDamage = (int)Math.Floor((root.energy.DamageImmunityThreshold - 5) * root.energy.wavePower);
                                if (radius > 1f && RWrdSettings.PowerfulEnergyWave && root.energy.personalEnergyWave && !socialFight)
                                {
                                    GenExplosion.DoExplosion(target.Thing.PositionHeld, target.Thing.MapHeld, radius, RWrd_DefOf.RWrd_PowerfulWave, casterPawn, waveDamage, 0, null, null, null, null, null, 0, 1, null, null, 0, false, null, 0, 1, 0, false, null, list, null, RWrdSettings.DoVisualWaveEffect, 1, 0, false, null, 0);
                                }

                                if (__instance.tool != null && __instance.tool.extraMeleeDamages != null)
                                {
                                    foreach (ExtraDamage extraDamage in __instance.tool.extraMeleeDamages)
                                    {
                                        if (Rand.Chance(extraDamage.chance))
                                        {
                                            float extraDamageAmount = Rand.Range(extraDamage.amount * 0.8f, extraDamage.amount * 1.2f);
                                            DamageInfo extraDamageInfo = new DamageInfo(extraDamage.def, extraDamageAmount, extraDamage.AdjustedArmorPenetration(__instance, __instance.CasterPawn), -1f, casterPawn, null, source, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true, QualityCategory.Normal, true);
                                            extraDamageInfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
                                            damageInfo.SetWeaponBodyPartGroup(bodyPartGroupDef);
                                            damageInfo.SetWeaponHediff(hediffDef);
                                            damageInfo.SetAngle(direction);
                                            damageInfos.Add(extraDamageInfo);
                                        }
                                    }
                                }
                                bool surpriseAttack = Traverse.Create(__instance).Field("surpriseAttack").GetValue<bool>();
                                if (surpriseAttack)
                                {
                                    IEnumerable<ExtraDamage> surpriseDamages = __instance.verbProps.surpriseAttack?.extraMeleeDamages ?? Enumerable.Empty<ExtraDamage>();
                                    surpriseDamages = surpriseDamages.Concat(__instance.tool?.surpriseAttack?.extraMeleeDamages ?? Enumerable.Empty<ExtraDamage>());

                                    foreach (ExtraDamage extraDamage in surpriseDamages)
                                    {
                                        int surpriseDamageAmount = GenMath.RoundRandom(extraDamage.AdjustedDamageAmount(__instance, __instance.CasterPawn));
                                        DamageInfo surpriseDamageInfo = new DamageInfo(extraDamage.def, surpriseDamageAmount, extraDamage.AdjustedArmorPenetration(__instance, __instance.CasterPawn), -1f, casterPawn, null, source, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true, QualityCategory.Normal, true);
                                        surpriseDamageInfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
                                        surpriseDamageInfo.SetWeaponBodyPartGroup(bodyPartGroupDef);
                                        surpriseDamageInfo.SetWeaponHediff(hediffDef);
                                        surpriseDamageInfo.SetAngle(direction);
                                        damageInfos.Add(surpriseDamageInfo);
                                    }
                                }


                                __result = damageInfos;
                                return false;
                            }
                        }

                    }
                }
                catch (Exception ex)
                {
                    Log.Error($"Exception in Patch_Verb_MeleeAttackDamage: {ex}");
                }

                return true;
            }
        }
        //近战经验补丁
        [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
        static class Thing_TakeDamage_CombatThreatPatch
        {
            private static bool UseOriginalForWindow = false;

            [HarmonyPrefix]
            [HarmonyPriority(1000)]
            public static void Prefix(DamageInfo dinfo, out float __state)
            {
                __state = dinfo.Amount;
            }

            [HarmonyPostfix]
            public static void Postfix(Thing __instance, DamageInfo dinfo,
                DamageResult __result, float __state)
            {
                Pawn victim = __instance as Pawn;
                Pawn attacker = dinfo.Instigator as Pawn;
                if (victim == null || attacker == null || victim == attacker) return;
                bool a = attacker.GetPowerRoot() != null;
                bool v = victim.GetPowerRoot() != null;
                if (!a && !v) return;
                float actual = __result == null ? -1f : __result.totalDamageDealt;
                float pre = UseOriginalForWindow ? __state : dinfo.Amount;
                /*if (Prefs.DevMode)
                    Log.Message($"[RWrdXP] HIT t={Find.TickManager.TicksGame} {attacker.ThingID}->{victim.ThingID} roots={a}/{v} hostile={victim.HostileTo(attacker)}/{attacker.HostileTo(victim)} raw={__state} post={dinfo.Amount} used={pre} actual={actual}");
                */
                if (__result == null) return;
                if (a) CombatThreat.RecordPlayerHit(attacker, victim, dinfo.Amount, actual, pre);
                if (v) CombatThreat.RecordIncomingHit(victim, attacker, dinfo.Amount, actual, pre);
            }
        }
        public static List<string> shellParts = new List<string>()
        {
            "Skull",
            "Ribcage"
        };
        //部位血量加成
        [HarmonyPatch(typeof(BodyPartDef))]
        [HarmonyPatch(nameof(BodyPartDef.GetMaxHealth))]
        class Patch3
        {
            [HarmonyPostfix]
            public static void BodyPartFix(BodyPartDef __instance, Pawn pawn, ref float __result)
            {
                if (pawn.IsHavePowerRoot())
                {
                    Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                    int pff = root.energy.PowerFlowFactor();
                    int level = root.energy.AvailableLevel + root.energy.FinalLevelOffset + 1;
                    int multiplier = pff + level;
                    if (root.energy.IsUltimate)
                    {
                        multiplier *= 2;
                        __result += Mathf.Floor(root.energy.PowerEnergy);
                    }
                    __result *= multiplier;
                    if (root.energy.AvailableLevel >= 50)
                    {
                        if (shellParts.Contains(__instance.defName)) __result *= 10;
                        if (__instance.defName == "Heart") __result *= 5;
                    }
                    /*__result = Tools.IntRestrict(__result);*/
                }
            }
        }
        [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
        [HarmonyPriority(900)]
        public static class Thing_TakeDamage_WargodHitPart
        {
            [ThreadStatic]
            private static Stack<(Pawn attacker, Pawn victim, bool allowed, bool limited, BodyPartRecord limb)> hits;

            [HarmonyPrefix]
            public static void Prefix(Thing __instance, ref DamageInfo dinfo,
                out bool __state)
            {
                __state = false;
                Pawn victim = __instance as Pawn;
                Pawn attacker = dinfo.Instigator as Pawn;
                if (victim == null || attacker == null) return;
                BodyPartRecord limb = MeleeLimbPatch.Consume(attacker, victim);
                bool limited = limb != null;
                bool allowed = !limited && Tools.CanUseHitPartSystem(attacker, victim);
                hits ??= new Stack<(Pawn, Pawn, bool, bool, BodyPartRecord)>();
                hits.Push((attacker, victim, allowed, limited, limb));
                __state = true;
                if (limited)
                {
                    dinfo.SetHitPart(limb);
                    dinfo.SetApplyAllDamage(false);
                    return;
                }
                if (allowed && dinfo.HitPart == null)
                {
                    BodyPartRecord part = Tools.SelectHitPart(attacker, victim);
                    if (part != null) dinfo.SetHitPart(part);
                }
            }

            public static bool Limited(Pawn attacker, Pawn victim, out BodyPartRecord limb)
            {
                limb = null;
                if (hits == null || hits.Count == 0) return false;
                var hit = hits.Peek();
                if (!hit.limited || hit.attacker != attacker || hit.victim != victim) return false;
                limb = hit.limb;
                return true;
            }

            public static bool AllowedForImpact(Pawn attacker, Pawn victim)
            {
                if (hits != null && hits.Count > 0)
                {
                    var hit = hits.Peek();
                    if (hit.attacker == attacker && hit.victim == victim) return hit.allowed;
                }
                return Tools.CanUseHitPartSystem(attacker, victim);
            }

            [HarmonyFinalizer]
            public static void Finalizer(bool __state)
            {
                if (__state) hits.Pop();
            }
        }
        [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "DamageInfosToApply")]
        static class MeleeLimbPatch
        {
            [ThreadStatic]
            private static (Pawn attacker, Pawn victim, BodyPartRecord limb) pending;

            [HarmonyPostfix]
            public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target,
                ref IEnumerable<DamageInfo> __result)
            {
                Pawn attacker = __instance.CasterPawn;
                Pawn victim = target.Pawn;
                if (Tools.TargetLimbsOnly(attacker, victim))
                    __result = LimitPackets(__result, attacker, victim);
            }

            private static IEnumerable<DamageInfo> LimitPackets(IEnumerable<DamageInfo> source,
                Pawn attacker, Pawn victim)
            {
                if (victim.Dead || victim.Downed) yield break;
                BodyPartRecord limb = Tools.PickLimb(victim);
                if (limb == null) yield break;
                foreach (DamageInfo packet in source)
                {
                    if (victim.Dead || victim.Downed || Tools.LimbLimit(victim, limb) <= 0f) yield break;
                    var previous = pending;
                    try
                    {
                        pending = (attacker, victim, limb);
                        yield return packet;
                    }
                    finally
                    {
                        pending = previous;
                    }
                }
            }

            public static BodyPartRecord Consume(Pawn attacker, Pawn victim)
            {
                if (pending.attacker != attacker || pending.victim != victim) return null;
                BodyPartRecord limb = pending.limb;
                pending = default;
                return limb;
            }
        }
        [HarmonyPatch(typeof(DamageWorker_AddInjury), "ApplyToPawn")]
        static class LimbDamagePatch
        {
            [HarmonyPrefix]
            public static void Prefix(Pawn pawn, ref DamageInfo dinfo)
            {
                if (!Thing_TakeDamage_WargodHitPart.Limited(dinfo.Instigator as Pawn, pawn, out var limb)) return;
                dinfo.SetHitPart(limb);
                dinfo.SetApplyAllDamage(false);
                dinfo.SetAmount(Mathf.Min(dinfo.Amount, Tools.LimbLimit(pawn, limb)));
            }
        }
        [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.PostApplyDamage))]
        public static class Pawn_HealthTracker_PostApplyDamage_WargodImpact
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn_HealthTracker __instance, DamageInfo dinfo, float totalDamageDealt)
            {
                Pawn victim = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                Pawn attacker = dinfo.Instigator as Pawn;
                if (victim == null || victim.Dead || attacker == null) return;
                if (!Thing_TakeDamage_WargodHitPart.AllowedForImpact(attacker, victim)) return;

                BodyPartRecord shell = dinfo.HitPart;
                BodyPartRecord vital = Tools.GetImpactVital(victim, shell, out float ratio);
                if (vital == null || Tools.IsPartDestroyed(victim, vital)) return;

                float impact = totalDamageDealt * ratio;
                if (impact <= 0f) return;
                Tools.ApplyTrueDamage(victim, vital, impact, dinfo.Def, attacker);
            }
        }
        //部位血量超过 int 上限时绕开 RoundToInt
        [HarmonyPatch(typeof(HediffSet))]
        [HarmonyPatch(nameof(HediffSet.GetPartHealth))]
        class Patch4
        {
            [HarmonyPrefix]
            public static bool GetPartHealthFloat(HediffSet __instance,
                BodyPartRecord part, ref float __result)
            {
                if (__instance == null || part == null)
                {
                    return true;
                }
                Pawn pawn = __instance.pawn;
                if (pawn == null || !pawn.IsHavePowerRoot())
                {
                    return true;
                }
                float maxHealth = part.def.GetMaxHealth(pawn);
                if (maxHealth <= 2147483000f)
                {
                    return true;
                }
                float num = maxHealth;
                List<Hediff> hediffs = __instance.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff hediff = hediffs[i];
                    if (hediff is Hediff_MissingPart && hediff.Part == part)
                    {
                        __result = 0f;
                        return false;
                    }
                    Hediff_Injury injury = hediff as Hediff_Injury;
                    if (injury != null && injury.Part == part)
                    {
                        num = injury.destroysBodyParts
                            ? num - injury.Severity
                            : Mathf.Max(num - injury.Severity, 1f);
                    }
                }
                num = Mathf.Max(num, 0f);
                if (!part.def.destroyableByDamage)
                {
                    num = Mathf.Max(num, 1f);
                }
                __result = num;
                return false;
            }
        }
        //属性加成
        [HarmonyPatch(typeof(StatExtension))]
        [HarmonyPatch(nameof(StatExtension.GetStatValue))]
        class PawnStatPatch
        {
            [HarmonyPostfix]
            public static void StatFix(Thing thing, StatDef stat, ref float __result)
            {
                if (thing.GetType() != typeof(Pawn)) return;
                Pawn pawn = thing as Pawn;

                bool IsMeleeDodgeChance = stat.ToString() == nameof(StatDefOf.MeleeDodgeChance);
                if (IsMeleeDodgeChance)
                {
                    Pawn attacker = CombatHitContext.Attacker;
                    Pawn defender = CombatHitContext.Defender;
                    if (attacker != null && defender == pawn)
                    {
                        float challenge = CombatThreat.GetChallenge(attacker, defender);
                        if (challenge < 0.5f)
                        {
                            __result = 0f;
                        }
                        else if (challenge < 1f)
                        {
                            __result *= (challenge - 0.5f) / 0.5f;
                        }
                    }
                }

                if (!pawn.IsHavePowerRoot()) return;

                Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                bool IsSharpAR = stat.ToString() == nameof(StatDefOf.ArmorRating_Sharp);
                bool IsBluntAR = stat.ToString() == nameof(StatDefOf.ArmorRating_Blunt);
                bool IsHeatAR = stat.ToString() == nameof(StatDefOf.ArmorRating_Heat);
                bool IsMeleeCooldownFactor = stat.ToString() == nameof(StatDefOf.MeleeCooldownFactor);
                bool socialFight = pawn.MentalStateDef == MentalStateDefOf.SocialFighting;
                bool IsIncomingDamageFactor = stat.ToString() == nameof(StatDefOf.IncomingDamageFactor);

                if (IsSharpAR || IsBluntAR || IsHeatAR)
                {
                    float cr = root.energy.completerealm;
                    __result += cr * 4;
                }
                if (IsMeleeDodgeChance)
                {
                    __result = Math.Min(__result, 0.85f);
                }
                if (IsMeleeCooldownFactor && !socialFight)
                {
                    int lf = root.energy.AvailableLevel + root.energy.FinalLevelOffset + 1;
                    __result += -lf * 0.01f;
                    __result = Math.Max(__result, 0.05f);
                }
                if (IsIncomingDamageFactor)
                {
                    __result = Math.Max(__result, 0.01f);
                }
            }
        }
        //强者不死
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
        [HarmonyPriority(900)]
        public static class Pawn_Kill_WargodDeath
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance, DamageInfo? dinfo)
            {
                return !WargodDeathUtility.TryBlockKill(__instance, dinfo);
            }
            [HarmonyPostfix]
            public static void Postfix(Pawn __instance)
            {
                if (__instance != null && __instance.Dead)
                {
                    WargodDeathUtility.RemoveDyingHediff(__instance);
                }
            }
        }
        //强者不毁
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Destroy))]
        [HarmonyPriority(900)]
        public static class Pawn_Destroy_WargodDeath
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance)
            {
                return !WargodDeathUtility.TryBlockDestroy(__instance);
            }
            [HarmonyPostfix]
            public static void Postfix(Pawn __instance)
            {
                WargodDeathUtility.RemoveDyingHediff(__instance);
            }
        }
        //强者不卡于复活
        [HarmonyPatch(typeof(ResurrectionUtility), nameof(ResurrectionUtility.TryResurrect))]
        public static class ResurrectionUtility_TryResurrect_WargodDying
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn pawn, bool __result)
            {
                if (__result) WargodDeathUtility.RemoveDyingHediff(pawn);
            }
        }
        private static bool HasDeathProtection(Pawn pawn)
        {
            return WargodDeathUtility.HasDefianceHediff(pawn)
                || WargodDeathUtility.HasDyingHediff(pawn);
        }
        //强者清醒离世
        [HarmonyPatch(typeof(PawnCapacityUtility), nameof(PawnCapacityUtility.CalculateTagEfficiency))]
        public static class PawnCapacityUtility_CalculateTagEfficiency
        {
            [HarmonyPostfix]
            public static void Postfix(HediffSet diffSet, BodyPartTagDef tag, ref float __result)
            {
                Pawn pawn = diffSet?.pawn;
                if (pawn == null || !HasDeathProtection(pawn)) return;
                if (tag == BodyPartTagDefOf.ConsciousnessSource
                    || tag == BodyPartTagDefOf.BloodPumpingSource)
                {
                    __result = Mathf.Max(__result, 0.01f);
                }
            }
        }

        /*[HarmonyPatch(typeof(PawnCapacityWorker_Consciousness), nameof(PawnCapacityWorker_Consciousness.CalculateCapacityLevel))]
        public static class PawnCapacityWorker_Consciousness_CalculateCapacityLevel
        {
            [HarmonyPostfix]
            public static void Postfix(HediffSet diffSet, ref float __result)
            {
                Pawn pawn = diffSet?.pawn;
                if (pawn != null && HasDeathProtection(pawn))
                {
                    __result = Mathf.Max(__result, 1f);
                }
            }
        }

        [HarmonyPatch(typeof(PawnCapacityWorker_BloodPumping), nameof(PawnCapacityWorker_BloodPumping.CalculateCapacityLevel))]
        public static class PawnCapacityWorker_BloodPumping_CalculateCapacityLevel
        {
            [HarmonyPostfix]
            public static void Postfix(HediffSet diffSet, ref float __result)
            {
                Pawn pawn = diffSet?.pawn;
                if (pawn != null && HasDeathProtection(pawn))
                {
                    __result = Mathf.Max(__result, 1f);
                }
            }
        }*/
        //强者碎片
        [HarmonyPatch(typeof(Pawn), "Kill")]
        public class PowerfulPersonFragments
        {
            [HarmonyPrefix]
            public static void Prefix(DamageInfo? dinfo, Pawn __instance, ref (Map map, IntVec3 pos) __state)
            {
                __state = (__instance.Map, __instance.Position);
            }

            [HarmonyPostfix]
            public static void Postfix(DamageInfo? dinfo, Pawn __instance, (Map map, IntVec3 pos) __state)
            {
                if (!RWrdSettings.PowerfulPersonFragments) return;
                if (__instance == null || !__instance.Dead) return;
                if (__state.map == null || __instance == null || !__instance.IsHavePowerRoot()) return;
                Hediff_RWrd_PowerRoot root = __instance.GetPowerRoot();
                if (root == null || root.energy == null || root.energy.level < 15) return;

                Tools.SpawnFragment(__state.map, __state.pos.ToVector3Shifted());
                Tools.SpawnFragment(__state.map, __state.pos.ToVector3Shifted());
                Tools.SpawnFragment(__state.map, __state.pos.ToVector3Shifted());

                if (__instance.Corpse != null)
                {
                    __instance.Corpse.Destroy();
                }
            }
        }
        //不打已死之人+已死之人不打人+攻击上下文
        [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
        public static class Patch_Pawn_MeleeVerbs_TryMeleeAttack
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn_MeleeVerbs __instance, Thing target, ref bool __result)
            {
                CombatHitContext.Clear();
                Pawn attacker = __instance.Pawn;
                if (attacker != null && WargodDeathUtility.HasDyingHediff(attacker))
                {
                    if (attacker.jobs != null)
                    {
                        if (attacker.CurJobDef == JobDefOf.AttackMelee ||
                            attacker.CurJobDef == JobDefOf.AttackStatic)
                        {
                            attacker.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
                        }
                        attacker.jobs.ClearQueuedJobs();
                    }
                    return false;
                }

                Pawn targetPawn = target as Pawn;
                if (targetPawn == null || !WargodDeathUtility.HasDyingHediff(targetPawn))
                {
                    if (PlayerAutoCastPatch.TryReserve(attacker, targetPawn))
                    {
                        __result = false;
                        return false;
                    }
                    CombatHitContext.Set(__instance.Pawn, targetPawn);
                    return true;
                }
                return false;
            }

            [HarmonyPostfix]
            public static void Postfix()
            {
                CombatHitContext.Clear();
            }
        }
        //已死之人不打人*2
        [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
        internal static class DyingNoAttackJobPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn_JobTracker __instance, Job newJob)
            {
                if (newJob == null) return true;

                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null || pawn.IsPlayerControlled) return true;
                if (!WargodDeathUtility.HasDyingHediff(pawn)) return true;

                if (newJob.def == JobDefOf.AttackMelee ||
                    newJob.def == JobDefOf.AttackStatic ||
                    newJob.def == JobDefOf.UseVerbOnThing)
                {
                    return false;
                }
                return true;
            }
        }
        //强者不死于斩杀线
        [HarmonyPatch(typeof(Pawn_HealthTracker))]
        [HarmonyPatch(nameof(Pawn_HealthTracker.ShouldBeDeadFromLethalDamageThreshold))]
        internal class HealthPatch
        {
            [HarmonyPostfix]
            public static void LDTCorrection(Pawn_HealthTracker __instance, ref bool __result)
            {
                bool flag = false;
                for (int i = 0; i < __instance.hediffSet.hediffs.Count; i++)
                {
                    if (__instance.hediffSet.hediffs[i] is Hediff_RWrd_PowerRoot)
                    {
                        flag = true;
                    }
                }
                if (flag)
                {
                    __result = false;
                }
            }
        }
        //强者不死于厚岩顶
        [HarmonyPatch(typeof(RoofCollapserImmediate))]
        [HarmonyPatch("DropRoofInCellPhaseOne")]
        class ThickRockRoofPatch
        {
            [HarmonyPrefix]
            public static bool NoThickRockRoofDead_Prefix(IntVec3 c, Map map, List<Thing> outCrushedThings)
            {
                try
                {
                    List<Thing> thingList = c.GetThingList(map);

                    thingList.RemoveAll(thing =>
                    {
                        if (thing is Pawn pawn)
                        {
                            return pawn.IsHavePowerRoot();
                        }
                        return false;
                    });

                    return true;
                }
                catch (Exception ex)
                {
                    Log.Error($"Exception in Patch5: {ex}");
                    return true;
                }
            }
        }
        //强者不死于杂鱼
        [HarmonyPatch(typeof(Thing))]
        [HarmonyPatch("TakeDamage")]
        public class Patch_Thing_TakeDamage
        {
            [HarmonyPrefix]
            public static bool Prefix(ref DamageInfo dinfo, Thing __instance)
            {
                if (__instance is Pawn pawn)
                {
                    if (dinfo.Instigator == pawn) return true;
                    if (pawn.IsHavePowerRoot())
                    {
                        Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                        float num = root.energy.DamageImmunityThreshold;
                        /*Log.Message(pawn.Name.ToStringShort + "'s Damage Immunity Threshold: " + num.ToString() + " Current damage: " + dinfo.Amount.ToString());*/
                        if (dinfo.Amount <= num)
                        {
                            dinfo.SetAmount(0f);
                        }
                        else if (dinfo.Amount <= num * 1.5f)
                        {
                            dinfo.SetAmount(num);
                        }
                        else if (dinfo.Amount <= num * 2)
                        {
                            dinfo.SetAmount(num * 1.25f);
                        }
                        root.beatenCounter++;
                    }
                }
                return true;
            }
        }
        //强者自动开盾
        [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.PreApplyDamage))]
        static class Patch_PreApplyDamage_AutoShield
        {
            [HarmonyPrefix]
            static void Prefix(ThingWithComps __instance, ref DamageInfo dinfo)
            {
                if (!(__instance is Pawn pawn) || !pawn.IsHavePowerRoot()) return;
                if (pawn.Faction != null)
                {
                    if (pawn.Faction.IsPlayer) return;
                }
                var root = pawn.GetPowerRoot();
                if (pawn.NeedsRWrdSelfHeal())
                {
                    float reserve = pawn.GetRWrdSelfHealEnergyCost() + 200;
                    if (reserve > 0f && root.energy.energy <= reserve) return;
                }
                RWrd_PsyCastToggle ab = pawn.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_ProtectiveForce) as RWrd_PsyCastToggle;
                if (dinfo.Instigator == pawn) return;
                if (!DamageSourceContext.IsRangedDamage(dinfo)) return;
                Log.Message($"{pawn.Name} was shot by {dinfo.Def.label}. Current damage: {dinfo.Amount}. Damage Immunity Threshold: {root.energy.DamageImmunityThreshold}");
                if (dinfo.Amount < root.energy.DamageImmunityThreshold) return;
                if (ab == null || ab.isActive) return;
                ab.CompOfType<CompAbilityToggle_ProtectiveForce>()?.Apply();
            }
        }
        //护盾上下文获取
        [HarmonyPatch]
        public static class Patch_AllProjectileImpact_DamageContext
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                Assembly[] assembliesToScan =
                {
                    typeof(Projectile).Assembly,
                    typeof(TeslaProjectile).Assembly
                };

                foreach (Assembly assembly in assembliesToScan)
                {
                    foreach (Type type in assembly.GetTypes())
                    {
                        if (type == null || !typeof(Projectile).IsAssignableFrom(type)) continue;

                        MethodInfo method = type.GetMethod(
                            "Impact",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                            null,
                            new Type[] { typeof(Thing), typeof(bool) },
                            null);

                        if (method != null && !method.IsAbstract)
                        {
                            yield return method;
                        }
                    }
                }
            }

            [HarmonyPrefix]
            public static void Prefix()
            {
                DamageSourceContext.EnterProjectile();
            }

            [HarmonyFinalizer]
            public static void Finalizer()
            {
                DamageSourceContext.ExitProjectile();
            }
        }
        [HarmonyPatch(typeof(GenExplosion), nameof(GenExplosion.DoExplosion))]
        public static class Patch_GenExplosion_DoExplosion_DamageContext
        {
            [HarmonyPrefix]
            public static void Prefix()
            {
                DamageSourceContext.EnterExplosion();
            }

            [HarmonyFinalizer]
            public static void Finalizer()
            {
                DamageSourceContext.ExitExplosion();
            }
        }
        //强者免疫疾病事件
        [HarmonyPatch(typeof(IncidentWorker_Disease))]
        [HarmonyPatch("PotentialVictims")]
        public class Patch_IncidentWorker_Disease_PotentialVictims
        {
            [HarmonyPostfix]
            public static void Postfix(ref IEnumerable<Pawn> __result, IncidentWorker_Disease __instance)
            {
                __result = __result.Where(pawn => !pawn.IsHavePowerRoot());
            }
        }
        //强者免疫地块污染
        [HarmonyPatch(typeof(PollutionUtility))]
        [HarmonyPatch(nameof(PollutionUtility.PawnPollutionTickInterval))]
        public static class Patch_PollutionUtility_PawnPollutionTick
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn, int delta)
            {
                if (pawn.IsHavePowerRoot())
                {
                    return false;
                }
                return true;
            }
        }
        //强者免疫毒气
        [HarmonyPatch(typeof(GasUtility))]
        [HarmonyPatch(nameof(GasUtility.PawnGasEffectsTickInterval))]
        public static class Patch_GasUtility_PawnGasEffectsTick
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn)
            {
                if (pawn.IsHavePowerRoot())
                {
                    return false;
                }
                return true;
            }
        }
        //强者免疫吞噬兽
        [HarmonyPatch(typeof(CompDevourer))]
        [HarmonyPatch(nameof(CompDevourer.StartDigesting))]
        public static class CompDevourer_StartDigesting_Patch
        {
            [HarmonyPrefix]
            private static bool Prefix(LocalTargetInfo target)
            {
                return !target.Pawn.IsDevourImmune();
            }
        }
        //终极强者不死于灵能
        [HarmonyPatch(typeof(MentalStateHandler), nameof(MentalStateHandler.TryStartMentalState))]
        internal static class MentalStateHandler_UltimateBarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(MentalStateHandler __instance, MentalStateDef stateDef,
                bool causedByMood, Pawn otherPawn, bool causedByDamage, bool causedByPsycast)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null || !pawn.IsUltimate() || stateDef == null)
                {
                    return true;
                }
                if (!(stateDef.IsAggro || stateDef.beginLetterDef == LetterDefOf.NegativeEvent))
                {
                    return true;
                }
                if (causedByMood || causedByDamage)
                {
                    return true;
                }
                return otherPawn == null && !causedByPsycast;
            }
        }
        [HarmonyPatch(typeof(CompTargetEffect_Berserk), nameof(CompTargetEffect_Berserk.DoEffectOn))]
        internal static class CompTargetEffect_Berserk_BarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Thing target)
            {
                return !(target is Pawn pawn && pawn.IsUltimate());
            }
        }
        [HarmonyPatch(typeof(CompTargetEffect_Manhunter), nameof(CompTargetEffect_Manhunter.DoEffectOn))]
        internal static class CompTargetEffect_Manhunter_BarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Thing target)
            {
                return !(target is Pawn pawn && pawn.IsUltimate());
            }
        }
        //终极强者不会倒地
        [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.ShouldBeDowned))]
        internal static class Patch_ShouldBeDowned
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn_HealthTracker __instance, ref bool __result)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (__result && pawn != null && pawn.IsUltimate())
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
        internal static class Patch_MakeDowned
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn_HealthTracker __instance)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                return pawn == null || !pawn.IsUltimate();
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Downed), MethodType.Getter)]
        internal static class Patch_Pawn_Downed
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn __instance, ref bool __result)
            {
                if (__result && __instance != null && __instance.IsUltimate())
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.Downed), MethodType.Getter)]
        internal static class Patch_HealthTracker_Downed
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn_HealthTracker __instance, ref bool __result)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (__result && pawn != null && pawn.IsUltimate())
                {
                    __result = false;
                }
            }
        }
        //终极强者不卡于伤口堆叠
        [HarmonyPatch(typeof(HediffMaker), nameof(HediffMaker.MakeHediff))]
        public static class MergedInjuryCreatePatch
        {
            public static bool Prefix(Pawn pawn, HediffDef def, BodyPartRecord partRecord, ref Hediff __result)
            {
                if (pawn == null || def == null || def.hediffClass != typeof(Hediff_Injury)) return true;
                Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                if (root == null || root.energy == null || !root.energy.IsUltimate) return true;

                Hediff_MergedInjury injury = new Hediff_MergedInjury();
                injury.def = def;
                injury.pawn = pawn;
                injury.Part = partRecord;
                injury.loadID = Find.UniqueIDsManager.GetNextHediffID();
                injury.PostMake();
                __result = injury;
                return false;
            }
        }

        [HarmonyPatch(typeof(DamageWorker_AddInjury), "FinalizeAndAddInjury",
            new[] { typeof(Pawn), typeof(Hediff_Injury), typeof(DamageInfo), typeof(DamageResult) })]
        public static class MergedInjuryPatch
        {
            public static bool Prefix(Pawn pawn, Hediff_Injury injury, DamageInfo dinfo, DamageResult result)
            {
                Hediff_MergedInjury incoming = injury as Hediff_MergedInjury;
                if (incoming == null || dinfo.InstantPermanentInjury) return true;
                if (incoming.TryGetComp<HediffComp_GetsPermanent>()?.IsPermanent == true) return true;

                Hediff_MergedInjury existing = pawn.health.hediffSet.hediffs
                    .OfType<Hediff_MergedInjury>()
                    .FirstOrDefault(h => h != incoming
                        && h.Part == incoming.Part
                        && h.def == incoming.def
                        && h.sourceDef == incoming.sourceDef
                        && h.sourceLabel == incoming.sourceLabel
                        && h.sourceBodyPartGroup == incoming.sourceBodyPartGroup
                        && h.sourceHediffDef == incoming.sourceHediffDef
                        && h.sourceToolLabel == incoming.sourceToolLabel
                        && !h.IsTended()
                        && h.TryGetComp<HediffComp_GetsPermanent>()?.IsPermanent != true);
                if (existing == null) return true;

                float add = incoming.Severity;
                if (add <= 0f) return true;
                float partHealth = pawn.health.hediffSet.GetPartHealth(incoming.Part);
                existing.Severity += add;
                existing.mergedCount += incoming.mergedCount;
                result.totalDamageDealt += Mathf.Min(add, partHealth);
                result.wounded = true;
                result.AddPart(pawn, incoming.Part);
                result.AddHediff(existing);
                return false;
            }
        }
    }
}
