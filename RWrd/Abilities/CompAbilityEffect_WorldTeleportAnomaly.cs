using RimWorld.Planet;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using Verse.Sound;
using Electromagnetic.Core;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;
using System.Numerics;

namespace Electromagnetic.Abilities
{
    public class CompAbilityEffect_WorldTeleportAnomaly : CompAbilityEffect_Electromagnetic
    {

        private IEnumerable<Pawn> PawnsToTeleport(Pawn caster)
        {
            Caravan caravan = caster.GetCaravan();
            if (caravan != null)
            {
                foreach (Pawn p in caravan.pawns)
                    yield return p;
                yield break;
            }

            bool homeMap = caster.Map.IsPlayerHome;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(caster.Position, caster.Map, GetRadius(), true))
            {
                if (t is Pawn p && !p.Dead)
                {
                    if (!p.IsColonist && !p.IsPrisonerOfColony)
                    {
                        if (homeMap || !p.RaceProps.Animal)
                            continue;
                        if (p.Faction == null || !p.Faction.IsPlayer)
                            continue;
                    }
                    yield return p;
                }
            }
        }

        //能量消耗
        public float EnergyReduce(GlobalTargetInfo target)
        {
            if (this.Caster.GetPowerRoot().energy.AvailableLevel >= 50)
            {
                return 0;
            }
            else
            {
                float mastery = (float)this.Ability.mastery;

                int num = GetTraversalDistance(target);
                if (num == int.MaxValue) return 0f;

                float rEnergy = num * -50;
                rEnergy *= (float)Math.Floor((100 - mastery / 2) * 0.001f);

                return rEnergy;
            }
        }
        private float GetRadius()
        {
            return parent.def.verbProperties.range;
        }
        private int GetTraversalDistance(GlobalTargetInfo target)
        {
            PlanetTile start = this.Caster.GetCaravan() != null
                ? this.Caster.GetCaravan().Tile
                : this.Caster.Map.Tile;

            int dist = Find.WorldGrid.TraversalDistanceBetween(
                start, target.Tile,
                passImpassable: true,
                int.MaxValue,
                canTraverseLayers: true);

            if (dist == int.MaxValue) return int.MaxValue;

            if (start.Layer != target.Tile.Layer)
            {
                int factor = Mathf.Max(1, Mathf.CeilToInt(target.Tile.LayerDef.rangeDistanceFactor));
                dist = (dist == 0) ? factor : dist * factor;
            }

            return dist;
        }
        public override bool Valid(GlobalTargetInfo target, bool throwMessages = false)
        {
            if (!target.IsValid || this.Caster == null) return false;

            int num = GetTraversalDistance(target);
            if (num == int.MaxValue) return false;

            if (num > GetRangeForPawn(this.Caster)) return false;

            return EnergyReduce(target) <= this.Caster.GetPowerRoot().energy.energy;
        }
        private int GetRangeForPawn(Pawn caster)
        {
            return caster.GetPowerRoot().energy.AvailableLevel; //大地图格子射程
        }

        public override void Apply(GlobalTargetInfo target)
        {
            Pawn casterPawn = this.Caster;
            Hediff_RWrd_PowerRoot root = this.Caster.GetPowerRoot();
            MapParent targetParent = target.WorldObject as MapParent;
            Map targetMap = targetParent?.Map;

            if (targetMap == null && targetParent != null &&
                target.Tile.Valid && target.Tile.LayerDef.isSpace)
            {
                targetMap = GetOrGenerateMapUtility.GetOrGenerateMap(
                    target.Tile, targetParent.def);
            }
            Caravan casterCaravan = casterPawn.GetCaravan();
            List<Pawn> pawns = PawnsToTeleport(casterPawn).ToList();
            if (!pawns.Contains(casterPawn))
            {
                pawns.Add(casterPawn);
            }
            if (pawns.Count == 0)
            {
                Messages.Message("RWrd_WorldFlyInvalid".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            Log.Message($"[DEBUG] Teleporting {pawns.Count} pawns: {string.Join(", ", pawns.Select(x => x.LabelShort))}");

            if (casterPawn.Spawned)
                SoundDefOf.Psycast_Skip_Pulse.PlayOneShot(new TargetInfo(target.Cell, casterPawn.Map));

            if (targetMap != null)
            {
                Pawn allied = targetMap.mapPawns.AllPawnsSpawned.FirstOrDefault(p =>
                    p.IsColonist && p.HomeFaction == RimWorld.Faction.OfPlayer);
                IntVec3 targetCell = allied?.Position ?? target.Cell;
                if(allied==null)
                {
                    if (!CellFinderLoose.TryFindRandomNotEdgeCellWith(12, c =>
                                c.Standable(targetMap),
                                targetMap, out IntVec3 spawn))
                    {
                        spawn = CellFinder.RandomClosewalkCellNear(targetMap.Center, targetMap, 10);
                    }
                    foreach (Pawn p in pawns)
                    {
                        if (p.Spawned)
                        {
                            p.teleporting = true;
                            p.ExitMap(false, Rot4.Invalid);
                            p.teleporting = false;
                        }
                        
                        GenSpawn.Spawn(p, spawn, targetMap);
                        if (p.drafter != null && p.IsColonistPlayerControlled)
                            p.drafter.Drafted = true;
                        p.Notify_Teleported();
                        FleckMaker.ThrowSmoke(p.DrawPos, p.Map, 1f);
                    }
                }
                else
                {
                    foreach (Pawn p in pawns)
                    {
                        if (p.Spawned)
                        {
                            p.teleporting = true;
                            p.ExitMap(false, Rot4.Invalid);
                            p.teleporting = false;
                        }

                        if (CellFinder.TryFindRandomSpawnCellForPawnNear(targetCell, targetMap, out IntVec3 spawn, 4))
                        {
                            GenSpawn.Spawn(p, spawn, targetMap);
                            if (p.drafter != null && p.IsColonistPlayerControlled)
                                p.drafter.Drafted = true;
                            p.Notify_Teleported();
                            FleckMaker.ThrowSmoke(p.DrawPos, p.Map, 1f);
                        }
                    }
                }

                

                if (casterCaravan != null)
                    casterCaravan.Destroy();

                CameraJumper.TryJump(targetCell, targetMap);
                root.energy.SetEnergy((int)Math.Floor(this.EnergyReduce(target)));
            }
            else if (target.WorldObject is Caravan caravan && caravan.Faction == casterPawn.Faction)
            {
                if (casterCaravan != null)
                {
                    casterCaravan.pawns.TryTransferAllToContainer(caravan.pawns);
                    caravan.Destroy();
                }
                else
                {
                    foreach (Pawn p in pawns)
                    {
                        if (p.Spawned)
                        {
                            p.teleporting = true;
                            p.ExitMap(false, Rot4.Invalid);
                            p.teleporting = false;
                        }
                        caravan.AddPawn(p, true);
                    }
                }
                root.energy.SetEnergy((int)Math.Floor(this.EnergyReduce(target)));
            }
            else if (casterPawn.GetCaravan() is Caravan caravan2)
            {
                caravan2.Tile = target.Tile;
                caravan2.pather.StopDead();
                root.energy.SetEnergy((int)Math.Floor(this.EnergyReduce(target)));
            }
            //没有就创建远行队
            else
            {
                foreach (Pawn p in pawns)
                {
                    if (p.Spawned)
                    {
                        p.teleporting = true;
                        p.ExitMap(false, Rot4.Invalid);
                        p.teleporting = false;
                    }
                }

                Caravan caravanNew = CaravanMaker.MakeCaravan(
                    pawns, casterPawn.Faction, target.Tile, true);

                foreach (Pawn p in pawns)
                {
                    if (!caravanNew.PawnsListForReading.Contains(p))
                    {
                        caravanNew.AddPawn(p, true);
                    }
                }

                root.energy.SetEnergy((int)Math.Floor(this.EnergyReduce(target)));
            }
            if (!Valid(target))
            {
                Messages.Message("RWrd_WorldFlyInvalid".Translate(), MessageTypeDefOf.RejectInput);
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if ((Find.World != null && Find.CurrentMap == null && Caster != null) || (WorldRendererUtility.WorldSelected))
            {
                // 世界地图下
                int tile = Caster.Tile;
                int range = GetRangeForPawn(Caster);
                GenDraw.DrawWorldRadiusRing(tile, range);
            }
            else if (Caster.Spawned)
            {
                // 小地图
                GenDraw.DrawRadiusRing(Caster.Position, GetRadius());
            }
        }


    }
}