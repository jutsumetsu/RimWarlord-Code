using Electromagnetic.Abilities;
using Electromagnetic.ModExtension;
using Electromagnetic.Setting;
using Electromagnetic.UI;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Electromagnetic.Core
{
    public static partial class Tools
    {
        /// <summary>
        /// 在攻击吗
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public static bool IsAttacking(this Pawn pawn)
        {
            if (pawn?.CurJob is Job job)
            {
                var def = job.def;
                if (def == JobDefOf.AttackMelee || def == JobDefOf.AttackStatic)
                {
                    if (job.targetA.HasThing)
                    {
                        Thing t = job.targetA.Thing;
                        if (t != null && !t.Destroyed)
                            return true;
                    }
                }
            }
            if (pawn.stances.curStance is Stance_Busy busy)
                return busy.focusTarg.IsValid && (busy.verb is Verb_MeleeAttack || busy.verb is Verb_CastAbility);
            return false;
        }
        /// <summary>
        /// 打断原地近战状态
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public static bool WantToBreakMeleeAttackForAbility(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.CurJob == null)
            {
                /*Log.Message("Where the job???");*/
                return false;
            }
            Job job = pawn.CurJob;
            if (job.def == null)
            {
                /*Log.Message("Where the JobDef???");*/
                return false;
            }
            /*Log.Message($"{pawn.LabelShort} job={job?.def?.defName ?? "null"} ");*/
            if (job.def != JobDefOf.AttackStatic && job.def != JobDefOf.AttackMelee)
            {
                /*Log.Message("Isn't MeleeAttack");*/
                return false;
            }
            if (job.targetA == null)
            {
                /*Log.Message("Where the target???");*/
                return false;
            }
            /*Log.Message($"target={job?.targetA.Thing?.LabelShort ?? "none"} ");*/
            if (!job.targetA.HasThing) return false;
            if (!(job.targetA.Thing is Pawn)) return false;
            Pawn target = job.targetA.Thing as Pawn;
            if (target.Destroyed || target.Dead || !target.HostileTo(pawn)) return false;
            if (pawn.abilities == null) return false;
            /*Log.Message($"stance={pawn.stances.curStance?.GetType().Name ?? "null"} " +
                $"attackVerbs={pawn.abilities?.AllAbilitiesForReading.Count(a => a.def.aiCanUse) ?? 0}");*/
            return pawn.abilities.AICastableAbilities(target, offensive: true).Count > 0;
        }
        /// <summary>
        /// 最终伤害计算
        /// </summary>
        /// <param name="root">力量之源</param>
        /// <param name="baseDamage">基础伤害</param>
        /// <param name="masteryOffset">精通加成</param>
        /// <returns></returns>
        public static float FinalDamage(Hediff_RWrd_PowerRoot root, float baseDamage, float masteryOffset = 0, bool applyAbilityCorrection = false)
        {
            float damageAmount = 0;
            damageAmount += baseDamage + root.energy.AvailableLevel + root.energy.FinalLevelOffset + masteryOffset;
            /*Log.Warning($"基础伤害: {baseDamage}");*/
            if (root.energy.IsUltimate)
            {
                damageAmount += (int)Math.Floor(root.energy.PowerEnergy);
            }
            damageAmount *= root.energy.Multiplier;
            if (applyAbilityCorrection)
            {
                float MCF = root.pawn.GetStatValue(StatDefOf.MeleeCooldownFactor);
                int APS = (int)Math.Ceiling(1 / (2 * MCF));
                if (APS > 1) damageAmount *= APS;
            }
            /*Log.Warning($"伤害计算结果: {damageAmount}");*/
            return damageAmount;
        }
        /// <summary>
        /// 对单个部位造成绕过护甲/减伤的固定伤害；返回实际扣除量。
        /// </summary>
        public static float ApplyTrueDamage(Pawn pawn, BodyPartRecord part, float amount, DamageDef damageDef, Thing instigator = null)
        {
            if (pawn == null || pawn.Dead || part == null || damageDef == null || amount <= 0f) return 0f;
            if (WargodDeathUtility.HasDyingHediff(pawn)) return 0f;
            if (instigator is Pawn attacker && WargodDeathUtility.HasDyingHediff(attacker)) return 0f;

            float partHealth = pawn.health.hediffSet.GetPartHealth(part);
            if (partHealth <= 0f) return 0f;

            float applied = Mathf.Min(amount, partHealth);
            HediffDef injuryDef = HealthUtility.GetHediffDefFromDamage(damageDef, pawn, part);
            if (injuryDef == null) injuryDef = damageDef.hediff;
            if (injuryDef == null) return 0f;

            Hediff_Injury injury = HediffMaker.MakeHediff(injuryDef, pawn, part) as Hediff_Injury;
            if (injury == null) return 0f;
            injury.Severity = applied;

            DamageInfo dinfo = new DamageInfo(
                def: damageDef,
                amount: applied,
                armorPenetration: 0f,
                instigator: instigator,
                hitPart: part,
                instigatorGuilty: false);
            pawn.health.AddHediff(injury, null, dinfo, null);

            return applied;
        }
        public static bool IsPartDestroyed(Pawn pawn, BodyPartRecord part)
        {
            if (pawn == null || part == null) return true;
            return pawn.health.hediffSet.PartIsMissing(part)
                || pawn.health.hediffSet.GetPartHealth(part) <= 0f;
        }

        private static BodyPartRecord FindBodyPart(Pawn pawn, string defName)
        {
            if (pawn == null || pawn.RaceProps == null || pawn.RaceProps.body == null) return null;
            return pawn.RaceProps.body.AllParts.FirstOrDefault(p => p.def.defName == defName);
        }

        private static BodyPartRecord FindBrain(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || pawn.RaceProps.body == null) return null;
            return pawn.RaceProps.body.AllParts.FirstOrDefault(p =>
                p.def.tags != null && p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource));
        }

        private static BodyPartRecord FindHeart(Pawn pawn)
        {
            return FindBodyPart(pawn, "Heart");
        }

        private static float HandCoverage(Pawn pawn)
        {
            BodyPartRecord hand = pawn?.RaceProps?.body?.AllParts
                .FirstOrDefault(p => p.def == BodyPartDefOf.Hand);
            return hand != null ? hand.coverageAbs : 0.14f;
        }

        private const float RibcageOpenFraction = 0.25f;

        public static bool IsShellOpen(Pawn pawn, BodyPartRecord shell)
        {
            if (pawn == null || shell == null) return true;
            if (IsPartDestroyed(pawn, shell)) return true;

            float max = shell.def.GetMaxHealth(pawn);
            if (max <= 0f) return true;
            float lost = 1f - pawn.health.hediffSet.GetPartHealth(shell) / max;

            float threshold;
            if (shell.def.defName == "Ribcage")
            {
                threshold = RibcageOpenFraction;
            }
            else
            {
                float shellCoverage = shell.coverageAbs;
                if (shellCoverage <= 0f) return true;
                threshold = Mathf.Clamp01(HandCoverage(pawn) / shellCoverage);
            }
            return lost >= threshold;
        }

        private static bool TryGetRegion(Pawn pawn, string shellDefName,
            out BodyPartRecord shell, out BodyPartRecord vital)
        {
            shell = FindBodyPart(pawn, shellDefName);
            vital = shellDefName == "Skull" ? FindBrain(pawn) : FindHeart(pawn);
            if (shell == null || vital == null) return false;
            if (IsPartDestroyed(pawn, vital)) return false;
            return true;
        }
        public static bool TargetLimbsOnly(Pawn attacker, Pawn victim)
        {
            if (attacker == null || victim == null || attacker == victim || victim.Dead || victim.Downed
                || attacker.GetPowerRoot()?.limbsOnly != true
                || attacker.MentalStateDef == MentalStateDefOf.SocialFighting
                || attacker.CurJobDef == JobDefOf.SocialFight) return false;
            return victim.HostileTo(attacker) || attacker.HostileTo(victim);
        }

        public static float LimbLimit(Pawn victim, BodyPartRecord part)
        {
            if (part == null || (part.def != BodyPartDefOf.Arm && part.def != BodyPartDefOf.Leg)
                || victim.health.hediffSet.PartIsMissing(part)) return 0f;
            return Mathf.Max(0f, Mathf.Min(part.def.GetMaxHealth(victim),
                victim.health.hediffSet.GetPartHealth(part)));
        }

        public static BodyPartRecord PickLimb(Pawn victim)
        {
            BodyPartRecord best = null;
            float lowest = float.PositiveInfinity;
            foreach (var part in victim.health.hediffSet.GetNotMissingParts())
            {
                if (part.def != BodyPartDefOf.Leg && part.def != BodyPartDefOf.Arm) continue;
                if (best != null && best.def == BodyPartDefOf.Leg && part.def == BodyPartDefOf.Arm) continue;

                float hp = LimbLimit(victim, part);
                if (!(hp > 0f)) continue;
                float fraction = hp / part.def.GetMaxHealth(victim);
                if (best != null && best.def == part.def && fraction >= lowest) continue;
                lowest = fraction;
                best = part;
            }
            return best;
        }

        public static bool LimitLimbInjury(Pawn victim, Hediff_Injury injury)
        {
            float limit = LimbLimit(victim, injury.Part);
            if (!(limit > 0f) || !(injury.Severity > 0f)) return false;
            injury.Severity = Mathf.Min(injury.Severity, limit);
            return !victim.health.WouldDieAfterAddingHediff(injury);
        }
        public static bool CanUseHitPartSystem(Pawn attacker, Pawn victim)
        {
            if (attacker == null || victim == null || victim.Dead || attacker == victim) return false;
            if (!attacker.IsHavePowerRoot()) return false;
            Hediff_RWrd_PowerRoot root = attacker.GetPowerRoot();
            if (root?.energy == null) return false;
            if (attacker.MentalStateDef == MentalStateDefOf.SocialFighting && root.noFightDeath)
                return false;
            return victim.IsHavePowerRoot() || CombatThreat.HighChallengeHuman(attacker, victim);
        }
        /// <summary>
        /// 精准命中率：MeleeHitChance + 双方 level/complete realm 差值修正。
        /// </summary>
        public static bool ShouldPreciseHit(Pawn attacker, Pawn victim)
        {
            if (!CanUseHitPartSystem(attacker, victim)) return false;
            Hediff_RWrd_PowerRoot aRoot = attacker.GetPowerRoot();
            if (aRoot?.energy == null) return false;
            int levelDifference = 0;
            int crDifference = 0;
            if (victim.IsHavePowerRoot())
            {
                Hediff_RWrd_PowerRoot vRoot = victim.GetPowerRoot();
                if (vRoot?.energy == null) return false;
                levelDifference = aRoot.energy.AvailableLevel + aRoot.energy.FinalLevelOffset
                    - vRoot.energy.AvailableLevel - vRoot.energy.FinalLevelOffset;
                crDifference = aRoot.energy.AvailableCompleteRealm() - vRoot.energy.AvailableCompleteRealm();
            }
            float levelGap = Mathf.Clamp(levelDifference, -20f, 20f);
            float realmGap = Mathf.Clamp(crDifference, -40f, 40f);

            StatDef stat = StatDefOf.MeleeHitChance;
            float baseScore = attacker.GetStatValue(stat, false);
            float adjustedBase = baseScore + levelGap + realmGap;
            float chance = stat.postProcessCurve != null
                ? Mathf.Clamp01(stat.postProcessCurve.Evaluate(adjustedBase))
                : Mathf.Clamp01(adjustedBase / 100f);
            return Rand.Chance(chance);
        }

        /// <summary>
        /// 磁场强者对磁场强者时返回当前应命中的外层或已开壳内层；返回 null 表示保持原版随机。
        /// forcePrecise=true 用于一百万匹，跳过命中率掷骰。
        /// </summary>
        public static BodyPartRecord SelectHitPart(Pawn attacker, Pawn victim, bool forcePrecise = false)
        {
            if (forcePrecise)
            {
                if (!CanUseHitPartSystem(attacker, victim)) return null;
            }
            else if (!ShouldPreciseHit(attacker, victim)) return null;

            bool hasFace = TryGetRegion(victim, "Skull", out BodyPartRecord skull, out BodyPartRecord brain);
            bool hasChest = TryGetRegion(victim, "Ribcage", out BodyPartRecord ribcage, out BodyPartRecord heart);
            if (!hasFace && !hasChest) return null;

            if (hasFace && hasChest)
            {
                bool faceOpen = IsShellOpen(victim, skull);
                bool chestOpen = IsShellOpen(victim, ribcage);
                if (faceOpen && chestOpen) return Rand.Chance(0.5f) ? brain : heart;
                if (faceOpen) return brain;
                if (chestOpen) return heart;
                return Rand.Chance(0.5f) ? skull : ribcage;
            }
            if (hasFace) return IsShellOpen(victim, skull) ? brain : skull;
            return IsShellOpen(victim, ribcage) ? heart : ribcage;
        }

        /// <summary>
        /// 外壳对应的内层和冲击传导比例：Skull→Brain 0.1%~1%，Ribcage→Heart 5%~15%。
        /// </summary>
        public static BodyPartRecord GetImpactVital(Pawn victim, BodyPartRecord shell, out float ratio)
        {
            ratio = 0f;
            if (victim == null || shell == null) return null;

            if (shell.def.defName == "Skull")
            {
                ratio = Rand.Range(0.001f, 0.01f);
                return FindBrain(victim);
            }
            if (shell.def.defName == "Ribcage")
            {
                ratio = Rand.Range(0.05f, 0.15f);
                return FindHeart(victim);
            }
            return null;
        }
        /// <summary>
        /// 近战一次命中的预期伤害；不含 0.8~1.2 随机浮动
        /// </summary>
        public static float ExpectedMeleeDamage(Pawn pawn)
        {
            if (pawn == null)
            {
                return 0f;
            }
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null)
            {
                return 0f;
            }
            Verb_MeleeAttackDamage verb = pawn.verbTracker.AllVerbs
                .OfType<Verb_MeleeAttackDamage>().FirstOrDefault();
            if (verb == null)
            {
                return 0f;
            }
            float baseDamage = verb.verbProps.AdjustedMeleeDamageAmount(verb, pawn);
            float damage = Tools.FinalDamage(root, baseDamage);
            return damage * root.energy.outputPower;
        }
        public static int ExpectedWaveDamage(Pawn pawn)
        {
            if (pawn == null) return 0;
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return 0;
            return Mathf.FloorToInt((root.energy.DamageImmunityThreshold - 5f) * root.energy.wavePower);
        }
        public static float ExpectedWaveRange(Pawn pawn)
        {
            if (pawn == null) return 0;
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return 0;
            float radius = 0.7f + (float)Math.Ceiling(root.energy.AvailableLevel / 20f) * 0.5f;
            radius *= RWrdSettings.WaveRangeFactor * root.energy.waveRange;
            radius = Math.Min(radius, 56);
            return radius;
        }
        /// <summary>
        /// 技能一次命中的预期伤害；直接伤害部分
        /// </summary>
        public static float ExpectedAbilityDamage(Pawn pawn, RWrd_AbilityBase ability)
        {
            if (pawn == null || ability == null)
            {
                return 0f;
            }
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null)
            {
                return 0f;
            }
            float baseDamage = 0f;
            int masteryOffset = 0;
            List<AbilityComp> comps = ability.comps;
            if (comps != null)
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    CompAbilityEffect_Electromagnetic comp = comps[i] as CompAbilityEffect_Electromagnetic;
                    if (comp != null)
                    {
                        if (comp.baseDamage > 0f) baseDamage += comp.baseDamage;
                        if (comp.masteryOffset > 0f) masteryOffset += comp.masteryOffset;
                    }
                }
            }
            if (baseDamage <= 0f)
            {
                return 0f;
            }
            float damage = Tools.FinalDamage(root, baseDamage, masteryOffset, true);
            return damage * ability.outputPower;
        }
        /// <summary>
        /// 一百万匹力量
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="victim"></param>
        public static void MillionHp(Pawn caster, Pawn victim, DamageInfo? dinfo = null)
        {
            Hediff_RWrd_PowerRoot Croot = caster.GetPowerRoot();
            bool VPowerful = victim.IsHavePowerRoot();
            bool CUltimate = Croot.energy.IsUltimate;

            if (VPowerful)
            {
                Hediff_RWrd_PowerRoot Vroot = victim.GetPowerRoot();
                bool VUltimate = Vroot != null && Vroot.energy != null && Vroot.energy.IsUltimate;

                if (dinfo != null)
                {
                    MHPTakeDamage((DamageInfo)dinfo, caster, victim);
                }
                if (!victim.Dead && (!VUltimate || CUltimate))
                {
                    WargodDeathUtility.ForceDying(victim);
                }
            }
            else
            {
                if (dinfo != null)
                {
                    MHPTakeDamage((DamageInfo)dinfo, caster, victim);
                }
                if (!victim.Dead)
                {
                    victim.Kill(dinfo);
                }
            }

            if (CUltimate)
            {
                int reduceEnergy = Croot.energy.MaxEnergy >= 5000 ? Mathf.CeilToInt(Croot.energy.MaxEnergy * 0.25f) : 1000;
                Croot.energy.SetEnergy(-reduceEnergy);
                Croot.SDTolerance += 1;
                Croot.SDRecharge = true;
                Croot.SDRechargeTime = 60;
            }
            else
            {
                int rrMin = 1 + Mathf.FloorToInt(Croot.SDTolerance / 60);
                int rrMax = 6 - Mathf.CeilToInt(Croot.SDTolerance / 25);
                int fateDice = UnityEngine.Random.Range(1, 101);
                int bonus = RimpsycheBridge.GetMillionHpBonus(caster);
                int tolerence = Mathf.Clamp(RWrdSettings.SDDefaultSuccessRate + Croot.SDTolerance + bonus, 0, 100);
                if (Croot.SDTolerance < 90)
                {
                    if (fateDice <= tolerence)
                    {
                        Tools.ExplodeBack(caster);
                        Croot.SDTolerance += 1;
                    }
                    else
                    {
                        Tools.ExplodeBack(caster);
                        WargodDeathUtility.ForceDying(caster);
                    }
                }
                else
                {
                    Croot.energy.SetPowerFlow(100000);
                }
                Croot.energy.level -= UnityEngine.Random.Range(rrMin, rrMax);
                Croot.energy.Oexp = Croot.energy.Exp;
                Croot.SDWeak = true;
            }
            Croot.SelfDestruction = false;
        }
        private static void MHPTakeDamage(DamageInfo dinfo, Pawn caster, Pawn victim)
        {
            DamageInfo value = (DamageInfo)dinfo;
            BodyPartRecord part = Tools.SelectHitPart(caster, victim, true);
            if (part != null)
            {
                float applied = Tools.ApplyTrueDamage(victim, part, value.Amount, value.Def, caster);
                BodyPartRecord vital = Tools.GetImpactVital(victim, part, out float ratio);
                if (vital != null && !Tools.IsPartDestroyed(victim, vital))
                {
                    Tools.ApplyTrueDamage(victim, vital, applied * ratio, value.Def, caster);
                }
            }
            else
            {
                victim.TakeDamage(value);
            }
        }
        /// <summary>
        /// 爆背
        /// </summary>
        /// <param name="pawn"></param>
        public static void ExplodeBack(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health == null || pawn.health.hediffSet == null) return;

            BodyPartRecord[] backParts = pawn.RaceProps.body.AllParts
                .Where(part => part.def.defName == "Spine"
                    || part.def.defName == "Ribcage"
                    || part.def.defName == "Pelvis")
                .ToArray();

            for (int i = 0; i < backParts.Length; i++)
            {
                BodyPartRecord part = backParts[i];
                if (pawn.health.hediffSet.PartIsMissing(part)) continue;

                float health = pawn.health.hediffSet.GetPartHealth(part);
                if (health > 0f)
                {
                    Tools.ApplyTrueDamage(pawn, part, health * 0.5f, DamageDefOf.Bomb, pawn);
                }
            }
        }
        [Obsolete("一百万匹自伤已改用 ExplodeBack 真伤，不再使用随机伤势。")]
        public static void DamageUntilSI(Pawn p, bool allowBleedingWounds = true, ThingDef sourceDef = null, BodyPartGroupDef bodyGroupDef = null)
        {
            if (p.Downed)
            {
                return;
            }
            HediffSet hediffSet = p.health.hediffSet;
            p.health.forceDowned = true;
            IEnumerable<BodyPartRecord> source = from x in Tools.HittablePartsViolence(hediffSet)
                                                 where !p.health.hediffSet.hediffs.Any((Hediff y) => y.Part == x && y.CurStage != null && y.CurStage.partEfficiencyOffset < 0f)
                                                 select x;
            int num = 0;
            bool seriousInjury = p.health.summaryHealth.SummaryHealthPercent <= 0.3;
            while (num < 100 && !seriousInjury && source.Any<BodyPartRecord>())
            {
                num++;
                BodyPartRecord bodyPartRecord = source.RandomElementByWeight((BodyPartRecord x) => x.coverageAbs);
                int num2 = Mathf.RoundToInt(UnityEngine.Random.Range(p.GetPowerRoot().energy.DamageImmunityThreshold, hediffSet.GetPartHealth(bodyPartRecord) / 10));
                float statValue = p.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1);
                if (statValue > 0f)
                {
                    num2 = (int)((float)num2 / statValue);
                }
                num2 -= 3;
                if (num2 > 0 && (num2 >= 8 || num >= 250))
                {
                    if (num > 275)
                    {
                        num2 = Rand.Range(1, 8);
                    }
                    DamageDef damageDef = DamageDefOf.Bomb;
                    int num3 = Rand.RangeInclusive(Mathf.RoundToInt((float)num2 * 0.65f), num2);
                    HediffDef hediffDefFromDamage = HealthUtility.GetHediffDefFromDamage(damageDef, p, bodyPartRecord);
                    if (!p.health.WouldDieAfterAddingHediff(hediffDefFromDamage, bodyPartRecord, (float)num3 * p.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1)))
                    {
                        DamageInfo dinfo = new DamageInfo(damageDef, (float)num3, 999f, -1f, null, bodyPartRecord, null, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true, QualityCategory.Normal, false);
                        dinfo.SetAllowDamagePropagation(false);
                        DamageWorker.DamageResult damageResult = p.TakeDamage(dinfo);
                        if (damageResult.hediffs != null)
                        {
                            foreach (Hediff hediff in damageResult.hediffs)
                            {
                                if (sourceDef != null)
                                {
                                    hediff.sourceDef = sourceDef;
                                }
                                if (bodyGroupDef != null)
                                {
                                    hediff.sourceBodyPartGroup = bodyGroupDef;
                                }
                            }
                        }
                    }
                }
            }
            if (p.Dead && !p.kindDef.forceDeathOnDowned)
            {
                StringBuilder stringBuilder = new StringBuilder();
                stringBuilder.AppendLine(p + " died during GiveInjuriesToForceDowned");
                for (int i = 0; i < p.health.hediffSet.hediffs.Count; i++)
                {
                    stringBuilder.AppendLine("   -" + p.health.hediffSet.hediffs[i]);
                }
                Log.Error(stringBuilder.ToString());
            }
            p.health.forceDowned = false;
        }
    }
}
