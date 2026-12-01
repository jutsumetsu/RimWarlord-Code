using Electromagnetic.Abilities;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.UI
{
    public class Command_AbilityMode : Command_Action
    {
        private readonly Ability ability;
        private readonly CompAbilityModeSelect comp;

        public Command_AbilityMode(Ability ability, CompAbilityModeSelect comp)
        {
            this.ability = ability;
            this.comp = comp;
            this.defaultLabel = ability.def.LabelCap + ": " + comp.Current.Label;
            this.defaultDesc = comp.Current.Description.NullOrEmpty()
                ? ability.def.description
                : comp.Current.Description;
            this.icon = this.ResolveIcon(comp.Current);
            this.action = this.OpenMenu;
            this.Order = 3f;
        }

        private Texture2D ResolveIcon(AbilityModeOption mode)
        {
            if (mode != null && !mode.iconPath.NullOrEmpty())
            {
                Texture2D texture = ContentFinder<Texture2D>.Get(mode.iconPath, false);
                if (texture != null) return texture;
            }
            return this.ability.def.uiIcon;
        }

        private void OpenMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int i = 0; i < this.comp.Modes.Count; i++)
            {
                AbilityModeOption mode = this.comp.Modes[i];
                options.Add(new FloatMenuOption(mode.Label, () => this.comp.SetMode(mode.id)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
