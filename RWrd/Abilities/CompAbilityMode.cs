using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public abstract class CompAbilityMode : CompAbilityEffect
    {
        public Pawn Caster
        {
            get { return this.parent?.pawn; }
        }

        public RWrd_PsyCastMode Ability
        {
            get { return this.parent as RWrd_PsyCastMode; }
        }

        public CompAbilityModeSelect ModeSelect
        {
            get { return this.Ability == null ? null : this.Ability.CompOfType<CompAbilityModeSelect>(); }
        }

        public string CurrentModeId
        {
            get { return this.ModeSelect == null ? string.Empty : this.ModeSelect.CurrentId; }
        }
    }
}
