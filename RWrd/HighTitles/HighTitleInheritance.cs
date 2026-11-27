using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public static class HighTitleInheritance
    {
        /// <summary>
        /// 获取合格继承人
        /// </summary>
        /// <param name="title"></param>
        /// <returns></returns>
        public static Pawn GetEligibleHeir(HighTitle title)
        {
            if (title == null || title.holder == null)
            {
                return null;
            }
            if (title.heir != null && !title.heir.Dead && title.heir != title.holder)
            {
                return title.heir;
            }

            List<Pawn> children = title.holder.relations.Children
                .Where(c => c != null && !c.Dead)
                .ToList();
            if (children.Count == 0)
            {
                return null;
            }

            List<Pawn> wargodLevelChildren = children
                .Where(WargodThresholdUtility.Meets)
                .ToList();

            Pawn heir = SelectEldestLegitimate(wargodLevelChildren, title.holder);
            if (heir != null)
            {
                return heir;
            }
            heir = SelectEldestLegitimate(children, title.holder);
            if (heir != null)
            {
                return heir;
            }
            return SelectEldest(children);
        }
        /// <summary>
        /// 选择嫡长子
        /// </summary>
        /// <param name="children"></param>
        /// <param name="holder"></param>
        /// <returns></returns>
        private static Pawn SelectEldestLegitimate(List<Pawn> children, Pawn holder)
        {
            return children
                .Where(c => IsLegitimateChildOf(c, holder))
                .OrderByDescending(c => c.ageTracker.AgeBiologicalTicks)
                .FirstOrDefault();
        }
        /// <summary>
        /// 选择长子
        /// </summary>
        /// <param name="children"></param>
        /// <returns></returns>
        private static Pawn SelectEldest(List<Pawn> children)
        {
            return children
                .OrderByDescending(c => c.ageTracker.AgeBiologicalTicks)
                .FirstOrDefault();
        }
        /// <summary>
        /// 是嫡子吗
        /// </summary>
        /// <param name="child"></param>
        /// <param name="holder"></param>
        /// <returns></returns>
        private static bool IsLegitimateChildOf(Pawn child, Pawn holder)
        {
            if (child == null || holder == null)
            {
                return false;
            }
            Pawn otherParent = child.relations.GetFirstDirectRelationPawn(
                PawnRelationDefOf.Parent, p => p != holder);
            if (otherParent == null)
            {
                return false;
            }
            return holder.GetSpouses(false).Contains(otherParent);
        }
    }
}
