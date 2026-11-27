using Electromagnetic.Core;
using Electromagnetic.HighTitles;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse.AI;
using Verse.AI.Group;
using Verse;

namespace Electromagnetic.Incidents
{
    public class IncidentWorker_WargodChallenge : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (!base.CanFireNowSub(parms))
            {
                return false;
            }
            Map map = parms.target as Map;
            if (map == null || WargodIncidentUtility.RandomColonyWargod(map) == null)
            {
                return false;
            }
            return WargodIncidentUtility.RandomHostileHumanFaction() != null;
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = parms.target as Map;
            if (map == null)
            {
                return false;
            }
            Pawn wargod = WargodIncidentUtility.RandomColonyWargod(map);
            Faction hostile = WargodIncidentUtility.RandomHostileHumanFaction();
            PawnKindDef kind = WargodIncidentUtility.ChallengeKindFor(hostile);
            if (wargod == null || hostile == null || kind == null)
            {
                return false;
            }
            IntVec3 cell;
            if (!CellFinder.TryFindRandomEdgeCellWith(
                (IntVec3 c) => map.reachability.CanReachColony(c) && !c.Fogged(map),
                map, CellFinder.EdgeRoadChance_Hostile, out cell))
            {
                return false;
            }
            Pawn challenger = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, hostile, PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true, allowDead: false, allowDowned: false, canGeneratePawnRelations: true, mustBeCapableOfViolence: true, 20f, forceAddFreeWarmLayerIfNeeded: false, allowGay: true, allowPregnant: false, allowFood: true, allowAddictions: true, inhabitant: false, certainlyBeenInCryptosleep: false, forceRedressWorldPawnIfFormerColonist: false, worldPawnFactionDoesntMatter: false, 0f, 0f, null, 1f, null, null, null, null, null, null, null, null, null, null, null, null));
            if (!challenger.IsHavePowerRoot())
            {
                Hediff_RWrd_PowerRoot root = Tools.MakePowerRoot(RWrd_DefOf.Hediff_RWrd_PowerRoot, challenger);
                if (root == null)
                {
                    challenger.Destroy();
                    return false;
                }
                challenger.health.AddHediff(root);
                root.energy.ForceSetLevel(WargodThresholdUtility.WargodThreshold);
            }
            GenSpawn.Spawn(challenger, cell, map);
            GameComponent_WargodDuel duel = GameComponent_WargodDuel.Instance;
            if (duel == null)
            {
                challenger.Destroy();
                return false;
            }
            Lord lord = LordMaker.MakeNewLord(hostile,
                new LordJob_AssaultColony(hostile, canKidnap: false, canTimeoutOrFlee: false,
                sappers: false, useAvoidGridSmart: false, canSteal: false, breachers: false,
                canPickUpOpportunisticWeapons: false),
                map, Gen.YieldSingle(challenger));
            if (lord == null)
            {
                challenger.Destroy();
                return false;
            }
            duel.Begin(challenger, wargod);
            challenger.jobs.StartJob(JobMaker.MakeJob(JobDefOf.AttackMelee, wargod), JobCondition.InterruptForced);
            SendStandardLetter(def.letterLabel, def.letterText, def.letterDef, parms,
            new LookTargets(challenger, wargod),
                challenger.Named("CHALLENGER"), HighTitleUtility.GetDisplayLabel(HighTitleUtility.GetWargodTitle(wargod)).Named("WARGOD"));
            return true;
        }
    }
}
