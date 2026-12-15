using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Electromagnetic.Abilities;
using Electromagnetic.Setting;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Electromagnetic.Core
{
    [StaticConstructorOnStartup]
    public class Pawn_EnergyTracker : IExposable
    {
        /// <summary>
        /// 判断是否满级
        /// </summary>
        public bool OnMaxLevel
        {
            get
            {
                return this.level == this.LevelMax;
            }
        }
        /// <summary>
        /// 是否是终极强者
        /// </summary>
        public bool IsUltimate
        {
            get
            {
                return this.PowerEnergy >= 1;
            }
        }
        public int FinalLevel
        {
            get
            {
                if (this.AvailableLevel != this.LevelMax)
                {
                    return 0;
                }

                if (this.exp >= 9999)
                {
                    return 4;
                }
                if (this.exp >= 9990)
                {
                    return 3;
                }
                if (this.exp >= 9900)
                {
                    return 2;
                }
                if (this.exp >= 9000)
                {
                    return 1;
                }
                return 0;
            }
        }
        public int FinalLevelOffset
        {
            get
            {
                int num = 0;
                if (this.FinalLevel > 0)
                {
                    int level = this.FinalLevel;
                    num = (1 + level) * level * level / 2;
                }
                return num;
            }
        }
        /// <summary>
        /// 兆级修为
        /// </summary>
        public float PowerEnergy
        {
            get
            {
                float EMPower;
                if (this.level == LevelMax && FinalLevel > 0)
                {
                    EMPower = 1000000;
                }
                else if (this.level == 0)
                {
                    EMPower = 0;
                }
                else
                {
                    EMPower = this.level * 10000 + this.exp;
                }
                int cr = (int)Math.Floor(this.completerealm);
                float preEnergy = EMPower * cr * this.powerflow / 1000000000000;
                return (float)Math.Floor(preEnergy);
            }
        }
        public float Multiplier
        {
            get
            {
                int acr = this.AvailableCompleteRealm();
                int pff = this.PowerFlowFactor(true);
                if (!this.IsUltimate)
                {
                    return (int)Math.Floor((acr + pff) / 2f);
                }
                else
                {
                    return acr + pff;
                }
            }
        }
        /// <summary>
        /// 初始化
        /// </summary>
        private void Init()
        {
            this.energy = 0f;
            this.exp = 0f;
            this.completerealm = 0f;
            this.powerflow = 0;
            this.OnPostSetLevel();
        }
        /// <summary>
        /// 每秒飞行耗能
        /// </summary>
        public int FlightConsumptionPerSecond
        {
            get
            {
                int result = 90;
                if (this.AvailableLevel < 50) result -= Mathf.FloorToInt(this.AvailableLevel / 10) * 7;
                else result = 0;
                return result;
            }
        }
        /// <summary>
        /// 可用等级
        /// </summary>
        public int AvailableLevel
        {
            get
            {
                if (this.pawn.IsLockedByEMPower() && !this.IsUltimate)
                {
                    return Math.Min(this.powerLimit, this.level);
                }
                else
                {
                    return this.level;
                }
            }
        }
        /// <summary>
        /// 能量
        /// </summary>
        public float Energy
        {
            get
            {
                return this.energy;
            }
        }
        /// <summary>
        /// 经验
        /// </summary>
        public float Exp
        {
            get
            {
                return this.exp;
            }
        }
        /// <summary>
        /// 最大经验值
        /// </summary>
        public int MaxExp
        {
            get
            {
                if (OnMaxLevel)
                {
                    return 9999;
                }
                if (this.level == 0)
                {
                    return 100000;
                }
                else
                {
                    return 10000;
                }
            }
        }
        /// <summary>
        /// 经验补正因子
        /// </summary>
        public float ExpCorrectionFactor
        {
            get
            {
                int x = this.level;
                float factor;
                if (x <= 10)
                {
                    factor = 18.75f - 0.0231f * x;
                }
                else if (x <= 30)
                {
                    factor = 24.017f - 0.5499f * x;
                }
                else if (x <= 47)
                {
                    factor = 19.6392f - 0.4039f * x;
                }
                else if (x == 48)
                {
                    factor = 0.4539f;
                }
                else if (x > 48 && x <= 50)
                {
                    factor = 2.7268f - 0.04735f * x;
                }
                else if (x <= 75)
                {
                    factor = 0.7432f - 0.007678f * x;
                }
                else if (x <= 90)
                {
                    factor = 0.5484f - 0.005081f * x;
                }
                else if (x <= 97)
                {
                    factor = 0.3621f - 0.003011f * x;
                }
                else if (x == 98)
                {
                    factor = 0.06202f;
                }
                else
                {
                    factor = 0.05406f;
                }
                return factor;
            }
        }
        /// <summary>
        /// 完全境界
        /// </summary>
        public float CompleteRealm
        {
            get
            {
                return this.completerealm;
            }
        }
        /// <summary>
        /// 力量流量
        /// </summary>
        public int PowerFlow
        {
            get
            {
                if (IsUltimate)
                {
                    return (int)this.powerflow;
                }
                return (int)(this.powerflow * Math.Max(this.pawn.GetHeartHealthPercent(), 0.2));
            }
        }
        /// <summary>
        /// 伤害免疫阈值
        /// </summary>
        public float DamageImmunityThreshold
        {
            get
            {
                float num = 12;
                int lf = this.AvailableLevel + this.FinalLevelOffset + 1;
                float uf = 0;
                if (this.IsUltimate)
                {
                    lf *= 2;
                    uf = this.PowerEnergy * 3;
                }
                num += lf + uf;
                return num;
            }
        }
        /// <summary>
        /// 脱战能量回复数值
        /// </summary>
        public int PCTEnergy
        {
            get
            {
                return (int)Math.Floor(this.MaxAvailableEnergy * 0.06f);
            }
        }
        /// <summary>
        /// 战斗中能量回复数值
        /// </summary>
        public int PCTEnergyFight
        {
            get
            {
                return (int)Math.Floor(this.MaxAvailableEnergy * 0.02f);
            }
        }

        public Pawn_EnergyTracker(Pawn pawn)
        {
            this.pawn = pawn;
            this.Init();
        }

        public Pawn_EnergyTracker()
        {
            this.Init();
        }
        /// <summary>
        /// 增减能量
        /// </summary>
        /// <param name="num">数值</param>
        public void SetEnergy(float num)
        {
            float num2 = this.energy + num;
            bool flag = num2 >= 0f;
            if (flag)
            {
                this.energy = ((num2 < this.MaxAvailableEnergy) ? num2 : this.MaxAvailableEnergy);
            }
            else
            {
                this.energy = 0f;
            }
        }
        public void ForceSetEnergy(float num)
        {
            this.energy = num;
        }
        /// <summary>
        /// 能量回复
        /// </summary>
        public void EnergyRecharge()
        {
            bool flag = this.MaxAvailableEnergy > 5000;
            if (this.pawn == null) return;
            if (WargodDeathUtility.HasDefianceHediff(this.pawn)) return;
            Hediff_RWrd_PowerRoot root = this.pawn.GetPowerRoot();
            if (root == null) return;
            bool attacking = root.meleeAttackCounter >= 3 || root.nonMeleeCounter <= 10 || root.hasBeatenBefore;
            bool NPC = this.pawn.Faction != Faction.OfPlayer;
            if (!NPC)
            {
                if (!flag)
                {
                    if (attacking)
                    {
                        this.SetEnergy(100);
                    }
                    else
                    {
                        this.SetEnergy(300);
                    }
                }
                else
                {
                    if (attacking)
                    {
                        this.SetEnergy(this.PCTEnergyFight);
                    }
                    else
                    {
                        this.SetEnergy(this.PCTEnergy);
                    }
                }
            }
            else
            {
                if (!flag)
                {
                    if (attacking)
                    {
                        this.SetEnergy(100);
                    }
                    else
                    {
                        this.SetEnergy(300);
                    }
                }
                else
                {
                    if (attacking)
                    {
                        this.SetEnergy(this.PCTEnergyFight);
                    }
                    else
                    {
                        this.SetEnergy(this.PCTEnergy);
                    }
                }

                float reserve = pawn.GetRWrdSelfHealEnergyCost() + 200;
                if (!attacking || energy <= reserve)
                {
                    RWrd_PsyCastToggle ab = pawn.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_ProtectiveForce) as RWrd_PsyCastToggle;
                    if (ab != null)
                    {
                        if (ab.isActive) ab.CompOfType<CompAbilityToggle_ProtectiveForce>()?.Apply();
                    }
                }
            }
        }
        /// <summary>
        /// 设置经验
        /// </summary>
        /// <param name="num">数值</param>
        public void SetExp(float num)
        {
            bool flag = num <= 0f;
            if (!flag && !this.pawn.IsLockedByEMPower())
            {
                if (this.FinalLevel > 0)
                {
                    num *= (float)Math.Pow(0.1f, this.FinalLevel);
                    num /= this.FinalLevel + 1;
                }
                float num2 = this.exp + num * RWrdSettings.XpFactor;
                this.exp = (num2 > this.MaxExp) ? this.MaxExp : num2;
                if (this.OnMaxLevel)
                {
                    this.pawn.UpdatePowerRootStageInfo();
                }
                if (this.IsUpdateLevelTiming() && this.level != RWrdSettings.GlobalLevelLimit)
                {
                    this.SetLevel();
                }
            }
        }
        /// <summary>
        /// 向经验池添加经验
        /// </summary>
        /// <param name="amount"></param>
        public void AddExpToPool(float amount)
        {
            if (amount <= 0f) return;
            this.pendingExp += amount * RWrdSettings.XpFactor;
        }
        /// <summary>
        /// 可以接收池经验
        /// </summary>
        public bool CanAcceptPoolExp
        {
            get
            {
                if (this.level < this.LevelMax) return true;
                if (this.exp >= this.MaxExp) return false;
                if (this.exp >= 9900f && !this.IsUltimate) return false;
                return true;
            }
        }
        /// <summary>
        /// 从池获取经验
        /// </summary>
        /// <param name="amount"></param>
        public void AddExpFromPool(float amount)
        {
            if (amount > 0f) this.pendingExp += this.SpendPool(amount);
        }

        private float SpendPool(float amount)
        {
            while (this.level < this.LevelMax)
            {
                if (this.level >= RWrdSettings.GlobalLevelLimit) return amount;
                float need = Mathf.Max(0f, this.MaxExp - this.exp);
                if (amount < need)
                {
                    this.exp += amount;
                    return 0f;
                }
                this.exp = this.MaxExp;
                amount -= need;
                int before = this.level;
                this.SetLevel();
                if (this.level == before) return amount;
            }

            while (amount > 0f && this.CanAcceptPoolExp)
            {
                float next = this.NextFinalExp();
                if (next <= this.exp) break;
                float cost = this.PoolCostPerExp();
                float needPool = (next - this.exp) * cost;
                if (amount < needPool)
                {
                    this.exp += amount / cost;
                    return 0f;
                }
                this.exp = next;
                amount -= needPool;
            }
            return amount;
        }

        private float NextFinalExp()
        {
            if (this.exp < 9000f) return 9000f;
            if (this.exp < 9900f) return 9900f;
            if (this.exp < 9990f) return 9990f;
            return 9999f;
        }

        private float PoolCostPerExp()
        {
            if (this.exp < 9000f) return 100000f / 9000f;
            if (this.exp < 9900f) return 100000f / 900f;
            if (this.exp < 9990f) return 100000f / 90f;
            return 100000f / 9f;
        }

        public int FinalStep()
        {
            if (this.level < this.LevelMax) return 100;
            if (this.exp < 9000f) return 100;
            if (this.exp < 9900f) return 1000;
            if (this.exp < 9990f) return 100;
            if (this.exp < 9999f) return 10;
            return 1;
        }

        public void DrainExpPool()
        {
            if (!this.CanAcceptPoolExp || this.pawn.GetPowerRoot().SDWeak) return;
            int step = this.FinalStep();
            if (step <= 0) return;
            float amount = Mathf.Floor(this.pendingExp / step) * step;
            if (amount <= 0f && !(this.level < this.LevelMax && this.exp >= this.MaxExp)) return;
            float left = this.SpendPool(amount);
            this.pendingExp = Mathf.Max(0f, this.pendingExp - (amount - left));
        }

        private static readonly int[] OldRateLevels =
        [
            0, 1, 5, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95, 98, 99
        ];

        private static readonly float[] OldRateValues =
        [
            500f, 50f, 80f, 100f, 140f, 125f, 85f,
            25f, 30f, 35f, 40f, 55f, 70f, 60f, 50f
        ];

        public float OldXpPerSecond()
        {
            int l = Mathf.Clamp(this.level, 0, 99);
            if (l <= OldRateLevels[0]) return OldRateValues[0];

            for (int i = 1; i < OldRateLevels.Length; i++)
            {
                if (l <= OldRateLevels[i])
                {
                    int loLevel = OldRateLevels[i - 1];
                    int hiLevel = OldRateLevels[i];
                    float lo = OldRateValues[i - 1];
                    float hi = OldRateValues[i];
                    float t = (l - loLevel) / (float)(hiLevel - loLevel);
                    return Mathf.Lerp(lo, hi, t);
                }
            }

            return OldRateValues[OldRateValues.Length - 1];
        }
        public void EmotionalBreakthrough(int addLevels)
        {
            if (this.level >= 97) return;
            if (this.pawn.GetPowerRoot().SDWeak) return;

            int add = Mathf.Clamp(addLevels, 2, 8);
            int target = Mathf.Min(97, this.level + add);
            if (target <= this.level) return;

            GenExplosion.DoExplosion(pawn.PositionHeld, pawn.MapHeld, 1f, DamageDefOf.Bomb, pawn, 0, 0, null, null, null, null, null, 0, 0, null, null, 0, false, null, 0, 0, 0, false, null, null, null, false);

            this.level = target;
            this.exp = 0f;


            if (this.level >= 50)
            {
                Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(RWrd_DefOf.RWrd_Flight);
                if (hediff != null)
                {
                    pawn.health.RemoveHediff(hediff);
                    Hediff newHediff = HediffMaker.MakeHediff(RWrd_DefOf.RWrd_Antigravity, this.pawn);
                    pawn.health.AddHediff(newHediff);
                }
            }


            this.pawn.UpdatePowerRootStageInfo();
            this.OnPostSetLevel();
        }
        /// <summary>
        /// 强制设置经验
        /// </summary>
        /// <param name="num">数值</param>
        public void ForceSetExp(float num)
        {
            bool flag = num < 0f;
            if (!flag)
            {
                this.exp = (num > this.MaxExp) ? this.MaxExp : num;
                if (this.level == LevelMax)
                {
                    this.pawn.UpdatePowerRootStageInfo();
                }
                if (this.IsUpdateLevelTiming() && this.level != RWrdSettings.GlobalLevelLimit)
                {
                    this.SetLevel();
                }
            }
        }
        /// <summary>
        /// 增加完全境界
        /// </summary>
        /// <param name="num">数值</param>
        public void SetCompleteRealm(float num)
        {
            bool flag = num <= 0f;
            if (!flag)
            {
                float num2 = this.completerealm + num;
                this.completerealm = (num2 > this.MaxCompleteRealm ? this.MaxCompleteRealm : num2);
                this.pawn.CheckEMAbilityLimiting();
                this.pawn.UpdatePowerRootStageInfo(true);
            }
        }
        /// <summary>
        /// 设置完全境界
        /// </summary>
        /// <param name="num">数值</param>
        public void ForceSetCompleteRealm(float num)
        {
            this.completerealm = num;
            this.pawn.CheckEMAbilityLimiting();
            this.pawn.UpdatePowerRootStageInfo(true);
        }
        /// <summary>
        /// 增加力量流量
        /// </summary>
        /// <param name="num">数值</param>
        public void SetPowerFlow(int num)
        {
            bool flag = num <= 0;
            if (!flag)
            {
                int num2 = this.powerflow + num;
                this.powerflow = (num2 > this.MaxPowerFlow ? this.MaxPowerFlow : num2);
            }
        }
        /// <summary>
        /// 设置力量流量
        /// </summary>
        /// <param name="num">数值</param>
        public void ForceSetPowerFlow(int num)
        {
            this.powerflow = num;
        }
        /// <summary>
        /// 升级检查
        /// </summary>
        /// <returns></returns>
        public bool IsUpdateLevelTiming()
        {
            bool flag = this.OnMaxLevel;
            bool result;
            if (flag)
            {
                result = false;
            }
            else
            {
                bool flag2 = this.exp >= this.MaxExp;
                if (flag2)
                {
                    result = true;
                }
                else
                {
                    result = false;
                }
            }
            return result;
        }
        /// <summary>
        /// 可用完全境界等级
        /// </summary>
        /// <returns></returns>
        public int AvailableCompleteRealm()
        {
            int acr = (int)Math.Floor(this.completerealm * 10);
            return acr;
        }
        /// <summary>
        /// 力量流量乘数
        /// </summary>
        /// <returns></returns>
        public int PowerFlowFactor(bool restricted = false)
        {
            float divisor = 100000;
            if (AvailableCompleteRealm() >= 100) divisor /= 10;
            if (AvailableCompleteRealm() >= 1000) divisor /= 10;
            if (AvailableCompleteRealm() >= 10000) divisor /= 10;
            float num = this.powerflow / divisor;
            if (restricted)
            {
                num = this.PowerFlow / divisor;
            }
            int pff = (int)Math.Ceiling(num);
            return pff;
        }
        /// <summary>
        /// 设置等级
        /// </summary>
        public void SetLevel()
        {
            if (this.level >= 97 && !RimpsycheBridge.CanPassHeartGate(this.pawn) && !this.pawn.GetPowerRoot().SDWeak)
            {
                return;
            }
            bool flag = this.IsUpdateLevelTiming();
            if (flag)
            {
                this.level += 1;
                this.exp = 0f;
                if (this.level == 50)
                {
                    Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(RWrd_DefOf.RWrd_Flight);
                    if (hediff != null)
                    {
                        pawn.health.RemoveHediff(hediff);
                        Hediff newHediff = HediffMaker.MakeHediff(RWrd_DefOf.RWrd_Antigravity, this.pawn);
                        pawn.health.AddHediff(newHediff);
                    }
                }
                this.pawn.UpdatePowerRootStageInfo();
                this.OnPostSetLevel();
            }
        }
        /// <summary>
        /// 强制设置等级
        /// </summary>
        /// <param name="level"></param>
        public void ForceSetLevel(int level)
        {
            this.level = level;
            if (this.level >= 50)
            {
                Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(RWrd_DefOf.RWrd_Flight);
                if (hediff != null)
                {
                    pawn.health.RemoveHediff(hediff);
                    Hediff newHediff = HediffMaker.MakeHediff(RWrd_DefOf.RWrd_Antigravity, this.pawn);
                    pawn.health.AddHediff(newHediff);
                }
            }
            this.pawn.UpdatePowerRootStageInfo();
            this.OnPostSetLevel();
        }
        /// <summary>
        /// 设置等级后方法
        /// </summary>
        private void OnPostSetLevel()
        {
            this.pawn.CheckEMAbilityLimiting();
        }

        public void ExposeData()
        {
            Scribe_Values.Look<float>(ref this.energy, "energy", 0f, false);
            Scribe_Values.Look<float>(ref this.exp, "exp", 0f, false);
            Scribe_Values.Look<float>(ref this.Oexp, "oexp", 0f, false);
            Scribe_Values.Look<float>(ref this.pendingExp, "pendingExp", 0f, false);
            Scribe_Values.Look<float>(ref this.completerealm, "completerealm", 0f, false);
            Scribe_Values.Look<float>(ref this.outputPower, "outputpower", 1f, false);
            Scribe_Values.Look<float>(ref this.wavePower, "wavePower", 1f, false);
            Scribe_Values.Look<float>(ref this.waveRange, "waveRange", 1f, false);
            Scribe_Values.Look<int>(ref this.powerflow, "powerflow", 0, false);
            Scribe_Values.Look<int>(ref this.trainDesireFactor, "traindesirefactor", 1, false);
            Scribe_Values.Look<int>(ref this.level, "level", 0, false);
            Scribe_Values.Look<int>(ref this.powerLimit, "powerLimit", 999, false);
            Scribe_Values.Look<bool>(ref this.personalEnergyWave, "personalEnergyWave", true, false);
            bool flag = Scribe.mode == LoadSaveMode.PostLoadInit;
            if (flag)
            {
                if (this.exp > this.MaxExp)
                {
                    exp = this.MaxExp;
                }
            }
        }

        public Pawn pawn;
        /// <summary>
        /// 完全境界
        /// </summary>
        public float completerealm = 0f;
        /// <summary>
        /// 完全境界上限
        /// </summary>
        public int MaxCompleteRealm = 10000;
        /// <summary>
        /// 力量流量
        /// </summary>
        public int powerflow = 0;
        /// <summary>
        /// 力量流量上限
        /// </summary>
        public int MaxPowerFlow = 100000000;
        /// <summary>
        /// 最大能量
        /// </summary>
        public float MaxEnergy
        {
            get
            {
                return this.powerflow / 100;
            }
        }
        /// <summary>
        /// 最大可用能量
        /// </summary>
        public float MaxAvailableEnergy
        {
            get
            {
                return Mathf.Max(this.PowerFlow / 100, 500);
            }
        }
        /// <summary>
        /// 能量值
        /// </summary>
        public float energy = 0f;
        /// <summary>
        /// 经验值
        /// </summary>
        public float exp = 0f;
        /// <summary>
        /// 原经验值
        /// </summary>
        public float Oexp = 0f;
        /// <summary>
        /// 经验池
        /// </summary>
        public float pendingExp = 0f;
        /// <summary>
        /// 伤害
        /// </summary>
        public float damage = 0f;
        /// <summary>
        /// 练功渴望度
        /// </summary>
        public int trainDesireFactor = 1;
        /// <summary>
        /// 等级
        /// </summary>
        public int level = 0;
        /// <summary>
        /// 等级上限
        /// </summary>
        public int LevelMax = 99;
        /// <summary>
        /// 等级下限
        /// </summary>
        public int LevelMin = 0;

        public bool canSelfDestruct = false;
        /// <summary>
        /// 出力上限
        /// </summary>
        public float outputPower = 1;
        /// <summary>
        /// 余波出力
        /// </summary>
        public float wavePower = 1;
        /// <summary>
        /// 余波范围
        /// </summary>
        public float waveRange = 1;
        /// <summary>
        /// 启用个人余波
        /// </summary>
        public bool personalEnergyWave = true;
        /// <summary>
        /// 力量上限
        /// </summary>
        public int powerLimit = 999;
    }
}
