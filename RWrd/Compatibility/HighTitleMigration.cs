using Electromagnetic.HighTitles;
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Compatibility
{
    public static class HighTitleMigration
    {
        public static void RunOnce()
        {
            if (Current.Game == null)
            {
                return;
            }
            RoyalTitleDef legacy = DefDatabase<RoyalTitleDef>.GetNamedSilentFail("RWrd_Title_E");
            if (legacy == null)
            {
                return;
            }

            HashSet<Pawn> pawns = new HashSet<Pawn>();
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                pawns.UnionWith(Find.Maps[i].mapPawns.AllPawns);
            }
            pawns.UnionWith(Find.WorldPawns.AllPawnsAlive);

            foreach (Pawn pawn in pawns)
            {
                MigratePawn(pawn, legacy);
            }
        }
        /// <summary>
        /// 迁移小人
        /// </summary>
        /// <param name="pawn"></param>
        /// <param name="legacy"></param>
        private static void MigratePawn(Pawn pawn, RoyalTitleDef legacy)
        {
            if (pawn == null || pawn.royalty == null)
            {
                return;
            }
            RoyalTitle eTitle = pawn.royalty.AllTitlesForReading
                .FirstOrDefault(t => t != null && t.def == legacy);
            if (eTitle == null)
            {
                return;
            }

            HighTitleSystem system = HighTitleSystem.Instance;
            if (system == null)
            {
                return;
            }

            Faction faction = eTitle.faction;
            Pawn oldHeir = faction != null ? pawn.royalty.GetHeir(faction) : null;
            bool isBaak = faction != null && (
                faction.def.defName == "RWrd_Faction_Empire_Baak" ||
                faction.def.defName == "RWrd_Faction_PlayerBaak");
            bool isLocal = faction != null && (
                faction.def.defName == "RWrd_TribeCivil" ||
                faction.def.defName == "RWrd_TribeRough");
            bool isLocalLeader = (pawn.kindDef != null &&
                pawn.kindDef.defName == "RWrd_Pawn_LocalTribe_Wargod") ||
                faction.leader == pawn;

            List<RoyalTitlePermitDef> permits = new List<RoyalTitlePermitDef>();
            if (isBaak && faction != null)
            {
                List<FactionPermit> oldPermits = pawn.royalty.PermitsFromFaction(faction);
                for (int i = 0; i < oldPermits.Count; i++)
                {
                    permits.Add(oldPermits[i].Permit);
                }
            }

            HighTitle granted;
            if (isLocal && isLocalLeader)
            {
                granted = system.TryGrantTribeLeader(pawn, faction);
                if (granted != null && oldHeir != null && !oldHeir.Dead)
                {
                    granted.heir = oldHeir;
                }
            }
            else
            {
                granted = system.TryGrantWargod(pawn);
            }
            if (granted != null)
            {
                if (eTitle.receivedTick >= 0)
                {
                    granted.receivedTick = eTitle.receivedTick;
                }
                granted.inherited = eTitle.wasInherited;
            }

            if (faction != null)
            {
                pawn.royalty.SetHeir(null, faction);
                pawn.royalty.SetTitle(faction, null, false, false, false);
            }
            else
            {
                List<RoyalTitle> rawTitles = Traverse.Create(pawn.royalty)
                    .Field("titles")
                    .GetValue<List<RoyalTitle>>();
                if (rawTitles != null)
                {
                    rawTitles.RemoveAll(t => t != null && t.def == legacy);
                }
            }
            if (isLocal && isLocalLeader && faction != null)
            {
                HighTitleSystem.EnsureTribeLeaderRoyalTitle(pawn, faction);
            }
            if (isBaak && faction != null)
            {
                string targetName = "RWrd_Baak_Title_F";
                if (pawn.kindDef != null && pawn.kindDef.defName == "Empire_Baak_Boss")
                {
                    targetName = "RWrd_Baak_Title_G";
                }
                RoyalTitleDef target = DefDatabase<RoyalTitleDef>.GetNamedSilentFail(targetName);
                if (target != null)
                {
                    pawn.royalty.SetTitle(faction, target, false, false, false);
                }

                List<FactionPermit> rawPermits = Traverse.Create(pawn.royalty)
                    .Field("factionPermits")
                    .GetValue<List<FactionPermit>>();
                if (rawPermits != null)
                {
                    rawPermits.RemoveAll(p => p != null && p.Faction == faction);
                }
                for (int i = 0; i < permits.Count; i++)
                {
                    pawn.royalty.AddPermit(permits[i], faction);
                }
            }
        }
    }
}
