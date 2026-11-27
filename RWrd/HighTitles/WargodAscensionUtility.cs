using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using Electromagnetic.Core;
using static UnityEngine.GraphicsBuffer;

namespace Electromagnetic.HighTitles
{
    public static class WargodAscensionUtility
    {
        public const int RequiredKills = 100000;
        public const int RequiredCommand = 100000;
        public const int RequiredRecognitions = 10;
        public const int FriendlyOpinion = 20;

        /// <summary>
        /// 杀戮计数，直接取原版记录
        /// </summary>
        public static int Kills(Pawn pawn)
        {
            if (pawn == null || pawn.records == null)
            {
                return 0;
            }
            return pawn.records.GetAsInt(RecordDefOf.Kills);
        }

        /// <summary>
        /// 是否为派系领袖：玩家小人走文化领袖角色，其他派系比 faction.leader
        /// </summary>
        public static bool IsFactionLeader(Pawn pawn)
        {
            if (pawn == null || pawn.Faction == null)
            {
                return false;
            }
            if (pawn.Faction != Faction.OfPlayer)
            {
                return pawn.Faction.leader == pawn;
            }
            if (!ModsConfig.IdeologyActive || pawn.Ideo == null)
            {
                return false;
            }
            Precept_Role role = pawn.Ideo.GetRole(pawn);
            return role != null && role.def == PreceptDefOf.IdeoRole_Leader;
        }

        /// <summary>
        /// 统领计数：只有派系领袖才计入，统计同派系、同地图、活着的人类
        /// </summary>
        public static int Commanded(Pawn pawn)
        {
            if (!IsFactionLeader(pawn))
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                List<Pawn> pawns = Find.Maps[i].mapPawns.AllPawnsSpawned.ToList();
                for (int j = 0; j < pawns.Count; j++)
                {
                    Pawn other = pawns[j];
                    if (other != null && other != pawn && !other.Dead
                        && other.Faction == pawn.Faction
                        && other.RaceProps != null && other.RaceProps.Humanlike)
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        /// <summary>
        /// 武神认可数：关系态度大于 Friend 阈值（原版社交页 Friend 为 OpinionOf > 20）
        /// </summary>
        public static int Recognitions(Pawn pawn)
        {
            HighTitleSystem system = HighTitleSystem.Instance;
            if (pawn == null || pawn.relations == null || system == null || system.titles == null)
            {
                return 0;
            }
            int count = 0;
            List<HighTitle> titles = system.titles;
            for (int i = 0; i < titles.Count; i++)
            {
                HighTitle title = titles[i];
                if (title == null || title.category != HighTitleCategory.Wargod
                    || title.holder == null || title.holder == pawn || title.holder.Dead)
                {
                    continue;
                }
                if (pawn.relations.OpinionOf(title.holder) > FriendlyOpinion)
                {
                    count++;
                }
            }
            return count;
        }

        public static bool IsCandidate(Pawn pawn)
        {
            return pawn != null && !pawn.Dead
                && pawn.RaceProps != null && pawn.RaceProps.Humanlike
                && !HighTitleUtility.IsWargod(pawn)
                && pawn.GetPowerRoot() != null;
        }

        /// <summary>
        /// 周期扫描：四条途径任一满足即成神
        /// </summary>
        public static void CheckAll()
        {
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                List<Pawn> pawns = Find.Maps[i].mapPawns.AllPawnsSpawned.ToList();
                for (int j = 0; j < pawns.Count; j++)
                {
                    Pawn pawn = pawns[j];
                    if (!IsCandidate(pawn))
                    {
                        continue;
                    }
                    if (Kills(pawn) >= RequiredKills
                        || Commanded(pawn) >= RequiredCommand
                        || Recognitions(pawn) >= RequiredRecognitions)
                    {
                        Grant(pawn, "RWrd_Ascension_Text");
                    }
                }
            }
        }

        public static void Grant(Pawn pawn, string textKey)
        {
            HighTitleSystem system = HighTitleSystem.Instance;
            if (system == null || pawn == null || HighTitleUtility.IsWargod(pawn))
            {
                return;
            }
            HighTitle title = system.TryGrantWargod(pawn);
            if (title == null)
            {
                return;
            }
            if (pawn.Faction == Faction.OfPlayer)
            {
                Find.LetterStack.ReceiveLetter(
                    "RWrd_Ascension_LetterLabel".Translate(),
                    textKey.Translate(pawn.Named("PAWN")),
                    LetterDefOf.PositiveEvent,
                    pawn);
            }
        }

        /// <summary>
        /// 决斗胜出：挑战者亲手杀死武神，不要求力量达到武神级数
        /// </summary>
        public static void GrantByDuel(Pawn challenger, Pawn killed)
        {
            if (challenger == null || challenger.Dead)
            {
                return;
            }
            if (HighTitleUtility.IsWargod(challenger))
            {
                return;
            }
            HighTitle title = HighTitleSystem.Instance != null
                ? HighTitleSystem.Instance.TryGrantWargod(challenger)
                : null;
            if (title == null)
            {
                return;
            }
            if (challenger.Faction == Faction.OfPlayer)
            {
                Find.LetterStack.ReceiveLetter(
                    "RWrd_Ascension_LetterLabel".Translate(),
                    "RWrd_Ascension_DuelText".Translate(
                    challenger.Named("PAWN"),
                    HighTitleUtility.GetDisplayLabel(HighTitleUtility.GetWargodTitle(killed)).Named("TARGET")),
                    LetterDefOf.PositiveEvent,
                    challenger);
            }
        }
    }
}
