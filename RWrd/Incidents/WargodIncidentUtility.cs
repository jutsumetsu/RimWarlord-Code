using Electromagnetic.HighTitles;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Incidents
{
    public static class WargodIncidentUtility
    {
        /// <summary>
        /// 殖民地有武神
        /// </summary>
        /// <param name="map"></param>
        /// <returns></returns>
        public static bool ColonyHasWargod(Map map)
        {
            return RandomColonyWargod(map) != null;
        }
        /// <summary>
        /// 随机殖民地武神
        /// </summary>
        /// <param name="map"></param>
        /// <returns></returns>
        public static Pawn RandomColonyWargod(Map map)
        {
            if (map == null)
            {
                return null;
            }
            List<Pawn> list = new List<Pawn>();
            List<Pawn> pawns = map.mapPawns.AllPawnsSpawned.ToList();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn != null && !pawn.Dead && pawn.Faction == Faction.OfPlayer
                    && HighTitleUtility.IsWargod(pawn))
                {
                    list.Add(pawn);
                }
            }
            if (list.Count == 0)
            {
                return null;
            }
            return list.RandomElement();
        }

        /// <summary>
        /// 没有合格技能时，挑一项未致残技能补到 10 级并给 Minor 热情
        /// </summary>
        public static void GiveSignatureSkill(Pawn pawn)
        {
            if (pawn == null || pawn.skills == null)
            {
                return;
            }
            List<SkillRecord> skills = pawn.skills.skills;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i].Level >= 10 && skills[i].passion != Passion.None)
                {
                    return;
                }
            }
            List<SkillRecord> candidates = new List<SkillRecord>();
            for (int i = 0; i < skills.Count; i++)
            {
                if (!skills[i].TotallyDisabled)
                {
                    candidates.Add(skills[i]);
                }
            }
            if (candidates.Count == 0)
            {
                return;
            }
            SkillRecord pick = candidates.RandomElement();
            if (pick.Level < 10)
            {
                pick.Level = 10;
            }
            if (pick.passion == Passion.None)
            {
                pick.passion = Passion.Minor;
            }
        }
        /// <summary>
        /// 随机投效Kind
        /// </summary>
        /// <returns></returns>
        public static PawnKindDef RandomConvertKind()
        {
            List<PawnKindDef> kinds = new List<PawnKindDef>();
            AddKind(kinds, "RWrd_Pawn_WanderingWarlord");
            AddKind(kinds, "RWrd_Pawn_LocalTribe_Commander");
            AddKind(kinds, "RWrd_Pawn_LocalTribe_Leader");
            AddKind(kinds, "RWrd_Pawn_LocalTribe_Warrior");
            if (kinds.Count == 0)
            {
                return null;
            }
            return kinds.RandomElement();
        }
        /// <summary>
        /// 挑战Kind
        /// </summary>
        /// <returns></returns>
        public static PawnKindDef ChallengeKindFor(Faction faction)
        {
            if (faction == null)
            {
                return null;
            }
            PawnKindDef kind = faction.RandomPawnKind();
            if (kind != null)
            {
                return kind;
            }
            if (faction.def.basicMemberKind != null)
            {
                return faction.def.basicMemberKind;
            }
            return PawnKindDefOf.Villager;
        }
        /// <summary>
        /// 随机敌对人类派系
        /// </summary>
        /// <returns></returns>
        public static Faction RandomHostileHumanFaction()
        {
            List<Faction> list = new List<Faction>();
            List<Faction> all = Find.FactionManager.AllFactions.ToList();
            for (int i = 0; i < all.Count; i++)
            {
                Faction faction = all[i];
                if (faction == null || faction.IsPlayer || faction.defeated || faction.Hidden)
                {
                    continue;
                }
                if (!faction.def.humanlikeFaction || !faction.HostileTo(Faction.OfPlayer))
                {
                    continue;
                }
                list.Add(faction);
            }
            if (list.Count == 0)
            {
                return null;
            }
            return list.RandomElement();
        }

        private static void AddKind(List<PawnKindDef> list, string defName)
        {
            PawnKindDef def = DefDatabase<PawnKindDef>.GetNamedSilentFail(defName);
            if (def != null)
            {
                list.Add(def);
            }
        }
    }
}
