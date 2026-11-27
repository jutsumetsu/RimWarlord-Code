using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public class CompAbilityEffect_Electromagnetic : CompAbilityEffect
    {
        /// <summary>
        /// pawn接口
        /// </summary>
        public Pawn Caster
        {
            get
            {
                return this.parent.pawn;
            }
        }
        /// <summary>
        /// 技能接口
        /// </summary>
        public RWrd_AbilityBase Ability
        {
            get
            {
                return (RWrd_AbilityBase)this.parent;
            }
        }
        public virtual float baseDamage
        {
            get { return 0f; }
        }
        public virtual int masteryOffset
        {
            get { return (int)Math.Floor(this.Ability.mastery / masteryDivisor); }
        }
        public virtual float masteryDivisor
        {
            get { return 10f; }
        }
    }
}
