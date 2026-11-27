using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public class ThoughtWorker_WargodApparelMinQualityNotMet : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!HighTitleUtility.IsWargod(p) || p.apparel == null)
            {
                return ThoughtState.Inactive;
            }
            for (int i = 0; i < p.apparel.WornApparel.Count; i++)
            {
                QualityCategory quality;
                if (p.apparel.WornApparel[i].TryGetQuality(out quality) &&
                    (int)quality < (int)QualityCategory.Normal)
                {
                    return ThoughtState.ActiveAtStage(0);
                }
            }
            return ThoughtState.Inactive;
        }
    }
}
