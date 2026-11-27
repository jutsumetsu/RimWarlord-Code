using Electromagnetic.Core;
using HarmonyLib;
using RimWorld.Planet;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse.AI.Group;
using Verse;

namespace Electromagnetic.GameComponents
{
    public class GameComponent_BaakCapital : GameComponent
    {
        public static GameComponent_BaakCapital Instance;

        private Settlement capital;

        private bool created;

        private int nextCheckTick;

        public GameComponent_BaakCapital(Game game)
        {
            Instance = this;
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            Instance = this;
            if (capital != null)
            {
                created = true;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref capital, "rwrdBaakCapital");
            Scribe_Values.Look(ref created, "rwrdBaakCapitalCreated", false);
        }

        public override void GameComponentTick()
        {
            if (created || !ModDetector.BaakIsLoaded)
            {
                return;
            }
            if (Find.TickManager.TicksGame < nextCheckTick)
            {
                return;
            }
            nextCheckTick = Find.TickManager.TicksGame + 2500;
            TryCreateCapital();
        }

        private void TryCreateCapital()
        {
            Faction baak = Find.FactionManager.FirstFactionOfDef(RWrd_DefOf.RWrd_Faction_Empire_Baak);
            if (baak == null || baak.defeated)
            {
                return;
            }
            Map home = Find.AnyPlayerHomeMap;
            if (home == null || !(home.Parent is Settlement))
            {
                return;
            }
            if (!TileFinder.TryFindNewSiteTile(out PlanetTile tile, home.Tile, 6, 15, allowCaravans: false))
            {
                return;
            }
            Settlement settlement = (Settlement)WorldObjectMaker.MakeWorldObject(home.Tile.LayerDef.SettlementWorldObjectDef);
            settlement.Tile = tile;
            settlement.SetFaction(baak);
            settlement.Name = "RWrd_BaakCapitalName".Translate();
            Find.WorldObjects.Add(settlement);
            capital = settlement;
            created = true;
        }

        public void OnSettlementMapGenerated(Settlement settlement)
        {
            if (settlement == null || settlement != capital)
            {
                return;
            }
            Map map = settlement.Map;
            Faction baak = settlement.Faction;
            Pawn leader = baak?.leader;
            if (map == null || leader == null || leader.Dead || leader.Spawned || !leader.IsWorldPawn())
            {
                return;
            }
            IntVec3 cell = CellFinder.RandomClosewalkCellNear(map.Center, map, 10);
            Find.WorldPawns.RemovePawn(leader);
            GenSpawn.Spawn(leader, cell, map);
            LordMaker.MakeNewLord(baak, new LordJob_DefendBase(baak, map.Center, 0), map, Gen.YieldSingle(leader));
        }
    }

    [HarmonyPatch(typeof(Settlement), nameof(Settlement.PostMapGenerate))]
    internal static class Settlement_PostMapGenerate_BaakCapital
    {
        [HarmonyPostfix]
        private static void Postfix(Settlement __instance)
        {
            GameComponent_BaakCapital.Instance?.OnSettlementMapGenerated(__instance);
        }
    }
}
