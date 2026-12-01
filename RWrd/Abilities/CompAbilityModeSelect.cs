using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.Abilities
{
    public class CompAbilityModeSelect : AbilityComp
    {
        public int modeIndex;

        public CompProperties_AbilityModeSelect Props
        {
            get { return (CompProperties_AbilityModeSelect)this.props; }
        }

        public List<AbilityModeOption> Modes
        {
            get { return this.Props.modes ?? new List<AbilityModeOption>(); }
        }

        public AbilityModeOption Current
        {
            get
            {
                if (this.Modes.Count == 0) return null;
                int index = Mathf.Clamp(this.modeIndex, 0, this.Modes.Count - 1);
                return this.Modes[index];
            }
        }

        public string CurrentId
        {
            get { return this.Current == null ? string.Empty : this.Current.id; }
        }

        public int IndexOf(string id)
        {
            for (int i = 0; i < this.Modes.Count; i++)
            {
                if (string.Equals(this.Modes[i].id, id, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public void SetMode(string id)
        {
            int index = this.IndexOf(id);
            if (index >= 0) this.SetMode(index);
        }

        public void SetMode(int index)
        {
            if (this.Modes.Count == 0) return;
            index = Mathf.Clamp(index, 0, this.Modes.Count - 1);
            if (this.modeIndex == index) return;

            int oldIndex = this.modeIndex;
            this.modeIndex = index;
            this.NotifyListeners(oldIndex, index);
        }

        private void NotifyListeners(int oldIndex, int newIndex)
        {
            if (this.parent == null || this.parent.EffectComps == null) return;
            foreach (CompAbilityEffect effect in this.parent.EffectComps)
            {
                IAbilityModeListener listener = effect as IAbilityModeListener;
                if (listener != null) listener.OnAbilityModeChanged(oldIndex, newIndex);
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            int index = this.modeIndex;
            Scribe_Values.Look(ref index, "rwrd_modeIndex", -1, false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                this.modeIndex = index >= 0 ? index : this.IndexOf(this.Props.defaultMode);
                if (this.Modes.Count > 0) this.modeIndex = Mathf.Clamp(this.modeIndex, 0, this.Modes.Count - 1);
            }
        }
    }
}
