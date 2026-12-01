using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using Electromagnetic.UI;

namespace Electromagnetic.Abilities
{
    public class RWrd_PsyCastMode : RWrd_PsyCastBase
    {
        public RWrd_PsyCastMode(Pawn pawn) : base(pawn) { }

        public RWrd_PsyCastMode(Pawn pawn, AbilityDef def) : base(pawn, def) { }

        public override IEnumerable<Command> GetGizmos()
        {
            CompAbilityModeSelect comp = this.CompOfType<CompAbilityModeSelect>();
            if (comp != null && comp.Modes.Count > 0)
            {
                yield return new Command_AbilityMode(this, comp);
                yield break;
            }

            foreach (Command command in base.GetGizmos())
            {
                yield return command;
            }
        }
    }
}
