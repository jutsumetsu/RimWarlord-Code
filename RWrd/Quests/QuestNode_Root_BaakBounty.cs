using Electromagnetic.Core;
using RimWorld.Planet;
using RimWorld;
using RimWorld.QuestGen;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;
using Electromagnetic.HighTitles;
using Electromagnetic.ModExtension;

namespace Electromagnetic.Quests
{
    public class QuestNode_Root_BaakBounty : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            Map map = slate.Get<Map>("map") ?? Find.CurrentMap;
            return map != null && map.IsPlayerHome && TryFindTarget(out _, out _);
        }

        protected override void RunInt()
        {
            Slate slate = QuestGen.slate;
            Quest quest = QuestGen.quest;
            Map map = slate.Get<Map>("map") ?? Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            slate.Set("map", map);
            float points = slate.Get("points", 0f);
            RimWorld.Faction baak = Find.FactionManager.FirstFactionOfDef(RWrd_DefOf.RWrd_Faction_Empire_Baak);
            if (baak == null || baak.defeated)
            {
                return;
            }

            if (!TryFindTarget(out RimWorld.Faction faction, out PawnKindDef kind) || baak.leader == null)
            {
                return;
            }

            Pawn target = GenerateTarget(faction, kind, map);
            if (target == null)
            {
                return;
            }

            slate.Set("target", target);
            if (HighTitleUtility.IsWargod(target))
            {
                slate.Set("target_wargodTitle", HighTitleUtility.GetDisplayLabel(HighTitleUtility.GetWargodTitle(target)));
            }
            slate.Set("targetFaction", faction);
            slate.Set("asker", baak.leader);
            if (baak.leader != null && HighTitleUtility.IsWargod(baak.leader))
            {
                slate.Set("asker_wargodTitle", HighTitleUtility.GetDisplayLabel(HighTitleUtility.GetWargodTitle(baak.leader)));
            }
            slate.Set("askerFaction", baak);

            if (!TileFinder.TryFindNewSiteTile(out PlanetTile siteTile, map.Tile, 12, 40))
            {
                return;
            }

            Site site = QuestGen_Sites.GenerateSite(
                new[] { new SitePartDefWithParams(SitePartDefOf.BanditCamp, new SitePartParams
                {
                    threatPoints = Mathf.Max(points, 300f)
                }) },
                siteTile,
                faction);

            slate.Set("site", site);
            quest.SpawnWorldObject(site);

            string siteMapGenerated = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
            string targetDestroyed = QuestGenUtility.HardcodedSignalWithQuestID("target.Destroyed");
            string siteMapRemoved = QuestGenUtility.HardcodedSignalWithQuestID("site.MapRemoved");

            quest.AddPart(new QuestPart_BaakSpawnTarget(target, site, siteMapGenerated));

            quest.GiveRewards(new RewardsGeneratorParams
            {
                allowGoodwill = true,
                allowRoyalFavor = true,
                giverFaction = baak,
                rewardValue = points * 1.5f
            }, targetDestroyed, null, null, null, null, asker: baak.leader, overridePopulationIntent: 0f);
            quest.End(QuestEndOutcome.Success, 0, null, targetDestroyed);
            quest.End(QuestEndOutcome.Fail, 0, null, siteMapRemoved);
        }

        protected virtual bool TryFindTarget(out RimWorld.Faction faction, out PawnKindDef kind)
        {
            faction = null;
            kind = null;
            RimWorld.Faction baak = Find.FactionManager.FirstFactionOfDef(RWrd_DefOf.RWrd_Faction_Empire_Baak);
            if (baak == null || baak.defeated)
            {
                return false;
            }
            faction = Find.FactionManager.AllFactions
                .Where(f => f != null && !f.IsPlayer && !f.Hidden && !f.temporary
                    && f.def.humanlikeFaction && !f.defeated
                    && f != baak && f.HostileTo(baak)
                    && f.RandomPawnKind() != null)
                .RandomElementWithFallback();
            if (faction == null)
            {
                return false;
            }
            kind = PickTargetKind(faction);
            return kind != null;
        }

        protected virtual PawnKindDef PickTargetKind(RimWorld.Faction faction)
        {
            return faction.RandomPawnKind();
        }

        protected virtual Pawn GenerateTarget(RimWorld.Faction faction, PawnKindDef kind, Map map)
        {
            Pawn leader = faction?.leader;
            if (IsLeaderWargodKind(kind) && leader != null && !leader.Dead && !leader.Spawned
                && leader.IsWorldPawn() && leader.kindDef == kind)
            {
                return leader;
            }
            return PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kind, faction, PawnGenerationContext.NonPlayer, map.Tile,
                forceGenerateNewPawn: true, allowDead: false, allowDowned: false,
                canGeneratePawnRelations: true, mustBeCapableOfViolence: true));
        }

        private static readonly string[] LeaderWargodKindDefNames =
        {
            "RWrd_Pawn_LocalTribe_Wargod"
        };

        protected static bool IsLeaderWargodKind(PawnKindDef kind)
        {
            if (kind == null)
            {
                return false;
            }
            for (int i = 0; i < LeaderWargodKindDefNames.Length; i++)
            {
                if (LeaderWargodKindDefNames[i] == kind.defName)
                {
                    return true;
                }
            }
            return false;
        }
    }
    public class QuestNode_Root_BaakBountyWargod : QuestNode_Root_BaakBounty
    {
        protected override bool TryFindTarget(out RimWorld.Faction faction, out PawnKindDef kind)
        {
            faction = null;
            kind = null;
            RimWorld.Faction baak = Find.FactionManager.FirstFactionOfDef(RWrd_DefOf.RWrd_Faction_Empire_Baak);
            if (baak == null || baak.defeated)
            {
                return false;
            }
            List<KeyValuePair<RimWorld.Faction, PawnKindDef>> pairs = new List<KeyValuePair<RimWorld.Faction, PawnKindDef>>();
            foreach (RimWorld.Faction candidate in Find.FactionManager.AllFactions)
            {
                if (candidate == null || candidate.IsPlayer || candidate.Hidden || candidate.temporary
                    || candidate == baak || candidate.defeated || !candidate.def.humanlikeFaction
                    || !candidate.HostileTo(baak))
                {
                    continue;
                }
                foreach (PawnKindDef wargodKind in WargodKindsOf(candidate))
                {
                    if (IsLeaderWargodKind(wargodKind))
                    {
                        Pawn leader = candidate.leader;
                        if (leader == null || leader.Dead || leader.Spawned || !leader.IsWorldPawn()
                            || leader.kindDef != wargodKind)
                        {
                            continue;
                        }
                    }
                    pairs.Add(new KeyValuePair<RimWorld.Faction, PawnKindDef>(candidate, wargodKind));
                }
            }
            if (pairs.Count == 0)
            {
                return false;
            }
            KeyValuePair<RimWorld.Faction, PawnKindDef> pick = pairs.RandomElement();
            faction = pick.Key;
            kind = pick.Value;
            return true;
        }

        private static IEnumerable<PawnKindDef> WargodKindsOf(RimWorld.Faction faction)
        {
            HashSet<PawnKindDef> kinds = new HashSet<PawnKindDef>();
            FactionDef def = faction.def;
            if (def.pawnGroupMakers != null)
            {
                foreach (PawnGroupMaker maker in def.pawnGroupMakers)
                {
                    if (maker == null || maker.options == null)
                    {
                        continue;
                    }
                    foreach (PawnGenOption option in maker.options)
                    {
                        if (option != null && option.kind != null)
                        {
                            kinds.Add(option.kind);
                        }
                    }
                }
            }
            if (def.fixedLeaderKinds != null)
            {
                foreach (PawnKindDef fixedKind in def.fixedLeaderKinds)
                {
                    if (fixedKind != null)
                    {
                        kinds.Add(fixedKind);
                    }
                }
            }
            foreach (PawnKindDef wargodKind in kinds)
            {
                WargodKindCustom ext = wargodKind.GetModExtension<WargodKindCustom>();
                if (ext != null && ext.isWargod)
                {
                    yield return wargodKind;
                }
            }
        }
    }
}
