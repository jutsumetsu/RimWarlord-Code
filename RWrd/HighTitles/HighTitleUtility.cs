using Electromagnetic.HarmonyPatchs;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public static class HighTitleUtility
    {
        private static HighTitleSystem SystemOrNull()
        {
            if (HighTitleSystem.Instance != null)
            {
                return HighTitleSystem.Instance;
            }
            return Current.Game?.GetComponent<HighTitleSystem>();
        }
        /// <summary>
        /// 是武神吗
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public static bool IsWargod(Pawn pawn)
        {
            HighTitleSystem system = SystemOrNull();
            return system != null && system.IsWargod(pawn);
        }
        /// <summary>
        /// 获取武神头衔
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public static HighTitle GetWargodTitle(Pawn pawn)
        {
            HighTitleSystem system = SystemOrNull();
            return system != null ? system.GetWargodTitle(pawn) : null;
        }
        /// <summary>
        /// 获取部族领袖头衔
        /// </summary>
        /// <param name="faction"></param>
        /// <returns></returns>
        public static HighTitle GetTribeLeaderTitle(Faction faction)
        {
            HighTitleSystem system = SystemOrNull();
            return system != null ? system.GetTribeLeaderTitle(faction) : null;
        }
        /// <summary>
        /// 获取标签
        /// </summary>
        /// <param name="title"></param>
        /// <returns></returns>
        public static string GetLabel(HighTitle title)
        {
            if (title == null)
            {
                return string.Empty;
            }
            if (title.isTribeLeader)
            {
                return "RWrd_HighTitle_TribeLeader".Translate().ToString();
            }
            if (title.category == HighTitleCategory.Wargod)
            {
                return "RWrd_HighTitle_Wargod".Translate().ToString();
            }
            return "RWrd_HighTitle_HeavenlyKing".Translate(title.heavenlyKingGrade.ToString()).ToString();
        }
        /// <summary>
        /// 获取完整显示名：名号 + 头衔，族主附加派系
        /// </summary>
        /// <param name="title"></param>
        /// <returns></returns>
        public static string GetDisplayLabel(HighTitle title)
        {
            if (title == null)
            {
                return string.Empty;
            }
            HighTitleSystem.CaptureTitleName(title);
            string result;
            if (title.category == HighTitleCategory.Wargod)
            {
                if (title.titleName.NullOrEmpty())
                {
                    result = "RWrd_HighTitle_Wargod".Translate().ToString();
                }
                else
                {
                    result = "RWrd_HighTitle_WargodFull".Translate(title.titleName).ToString();
                }
            }
            else
            {
                if (title.titleName.NullOrEmpty())
                {
                    result = "RWrd_HighTitle_HeavenlyKing".Translate(title.heavenlyKingGrade.ToString()).ToString();
                }
                else
                {
                    result = title.titleName + "RWrd_HighTitle_HeavenlyKing".Translate(title.heavenlyKingGrade.ToString()).ToString();
                }
            }
            if (title.isTribeLeader && title.faction != null)
            {
                string place = Pawn_Patch.LeaderNickFromFaction(title.faction.Name);
                if (place.NullOrEmpty())
                {
                    place = title.faction.Name;
                }
                result += "RWrd_HighTitle_TribeLeaderSuffix".Translate(place).ToString();
            }
            return result;
        }
    }
}
