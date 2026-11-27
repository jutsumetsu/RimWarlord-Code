using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public class DuelRecord : IExposable
    {
        public Pawn challenger;
        public Pawn target;
        public Pawn lastBlowBy;
        public string interferedBy;
        public int startTick;
        public bool resolved;

        public Pawn OpponentOf(Pawn pawn)
        {
            if (pawn == challenger)
            {
                return target;
            }
            if (pawn == target)
            {
                return challenger;
            }
            return null;
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref challenger, "challenger");
            Scribe_References.Look(ref target, "target");
            Scribe_References.Look(ref lastBlowBy, "lastBlowBy");
            Scribe_Values.Look(ref interferedBy, "interferedBy", null);
            Scribe_Values.Look(ref startTick, "startTick", 0);
            Scribe_Values.Look(ref resolved, "resolved", false);
        }
    }

    public class GameComponent_WargodDuel : GameComponent
    {
        public const int TimeoutTicks = 60000;

        public List<DuelRecord> duels = new List<DuelRecord>();

        public static GameComponent_WargodDuel Instance { get; private set; }

        public GameComponent_WargodDuel(Game game) : base()
        {
            Instance = this;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref duels, "rwrdWargodDuels", LookMode.Deep);
            if (duels == null)
            {
                duels = new List<DuelRecord>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                duels.RemoveAll(d => d == null || d.challenger == null || d.target == null);
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            Instance = this;
        }

        public DuelRecord GetRecord(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            for (int i = 0; i < duels.Count; i++)
            {
                DuelRecord record = duels[i];
                if (record != null && !record.resolved
                    && (record.challenger == pawn || record.target == pawn))
                {
                    return record;
                }
            }
            return null;
        }

        public bool IsDuelist(Pawn pawn)
        {
            return GetRecord(pawn) != null;
        }

        /// <summary>
        /// 可挑战对象：同图、敌对、且已是武神
        /// </summary>
        public static List<Pawn> Candidates(Pawn challenger)
        {
            List<Pawn> list = new List<Pawn>();
            if (challenger == null || !challenger.Spawned || challenger.Map == null
                || challenger.Faction == null)
            {
                return list;
            }
            List<Pawn> pawns = challenger.Map.mapPawns.AllPawnsSpawned.ToList();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                bool factionHostile = pawn.Faction != null && pawn.Faction.HostileTo(challenger.Faction);
                bool hostile = factionHostile || pawn.HostileTo(challenger);
                if (pawn == null || pawn == challenger || pawn.Dead || !hostile || !HighTitleUtility.IsWargod(pawn))
                {
                    continue;
                }
                list.Add(pawn);
            }
            return list;
        }

        public void Begin(Pawn challenger, Pawn target)
        {
            if (challenger == null || target == null || challenger == target)
            {
                return;
            }
            if (challenger.Dead || target.Dead || !challenger.Spawned || !target.Spawned)
            {
                return;
            }
            if (challenger.Map != target.Map)
            {
                return;
            }
            if (GetRecord(challenger) != null || GetRecord(target) != null)
            {
                return;
            }
            DuelRecord record = new DuelRecord();
            record.challenger = challenger;
            record.target = target;
            record.startTick = Find.TickManager.TicksGame;
            duels.Add(record);
            Messages.Message(
                "RWrd_Duel_Started".Translate(challenger.Named("CHALLENGER"), HighTitleUtility.GetDisplayLabel(HighTitleUtility.GetWargodTitle(target)).Named("TARGET")),
                new LookTargets(challenger, target),
                MessageTypeDefOf.NeutralEvent,
                false);
        }

        /// <summary>
        /// 受击与死亡归属判定
        /// </summary>
        public void NotifyDamage(Pawn victim, DamageInfo dinfo, bool killing)
        {
            DuelRecord record = GetRecord(victim);
            if (record == null || record.resolved)
            {
                return;
            }
            Pawn opponent = record.OpponentOf(victim);
            Pawn attacker = dinfo.Instigator as Pawn;
            if (attacker == null)
            {
                if (killing)
                {
                    Abort(record, "RWrd_Duel_EnvKill");
                }
                return;
            }
            if (attacker == victim)
            {
                return;
            }
            if (attacker == opponent)
            {
                record.lastBlowBy = attacker;
                if (killing)
                {
                    Resolve(record, victim, attacker);
                }
                return;
            }
            if (record.interferedBy.NullOrEmpty())
            {
                record.interferedBy = attacker.LabelShortCap;
            }
            if (killing)
            {
                Resolve(record, victim, attacker);
            }
        }

        /// <summary>
        /// 决斗期间除对手外都不可把决斗者当目标
        /// </summary>
        public bool OffLimitsTo(Pawn duelist, Thing searcher)
        {
            DuelRecord record = GetRecord(duelist);
            if (record == null)
            {
                return false;
            }
            return searcher == null || searcher != record.OpponentOf(duelist);
        }

        private void Resolve(DuelRecord record, Pawn dead, Pawn killer)
        {
            if (record.resolved)
            {
                return;
            }
            record.resolved = true;
            bool clean = record.interferedBy.NullOrEmpty();
            bool challengerWon = clean && dead == record.target && killer == record.challenger;
            Pawn challenger = record.challenger;
            Pawn target = record.target;
            string interferedBy = record.interferedBy;
            duels.Remove(record);
            if (!clean)
            {
                Messages.Message("RWrd_Duel_Interfered".Translate(interferedBy),
                    MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            if (challengerWon)
            {
                WargodAscensionUtility.GrantByDuel(challenger, target);
                return;
            }
            Messages.Message("RWrd_Duel_Lost".Translate(dead.Named("PAWN")),
                MessageTypeDefOf.NegativeEvent, false);
        }

        private void Abort(DuelRecord record, string reasonKey)
        {
            if (record == null || record.resolved)
            {
                return;
            }
            record.resolved = true;
            duels.Remove(record);
            Messages.Message(reasonKey.Translate(), MessageTypeDefOf.NeutralEvent, false);
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 != 0)
            {
                return;
            }
            for (int i = duels.Count - 1; i >= 0; i--)
            {
                DuelRecord record = duels[i];
                if (record == null || record.resolved)
                {
                    duels.RemoveAt(i);
                    continue;
                }
                if (record.challenger == null || record.target == null
                    || record.challenger.Dead || record.target.Dead
                    || !record.challenger.Spawned || !record.target.Spawned)
                {
                    Abort(record, "RWrd_Duel_Aborted");
                    continue;
                }
                if (Find.TickManager.TicksGame - record.startTick > TimeoutTicks)
                {
                    Abort(record, "RWrd_Duel_Aborted");
                }
            }
        }
    }
}
