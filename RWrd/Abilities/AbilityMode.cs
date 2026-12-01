using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public class AbilityModeOption
    {
        public string id;
        public string labelKey;
        public string descriptionKey;
        public string iconPath;

        public string Label
        {
            get { return this.labelKey.Translate(); }
        }

        public string Description
        {
            get
            {
                return this.descriptionKey.NullOrEmpty() ? string.Empty : this.descriptionKey.TranslateSimple();
            }
        }
    }

    public interface IAbilityModeListener
    {
        void OnAbilityModeChanged(int oldMode, int newMode);
    }
}
