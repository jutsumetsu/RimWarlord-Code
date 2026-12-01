using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public class CompProperties_AbilityModeSelect : AbilityCompProperties
    {
        public string defaultMode;
        public List<AbilityModeOption> modes = new List<AbilityModeOption>();

        public CompProperties_AbilityModeSelect()
        {
            this.compClass = typeof(CompAbilityModeSelect);
        }
    }
}
