using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Verse;
using RimWorld;
using UnityEngine;

namespace Electromagnetic.Core
{
    internal sealed class CombatThreatRecord
    {
        public float PreToTarget;
        public float ActualToTarget;
        public float PreToCaster;
        public float ActualToCaster;
        public int LastTick;

        private sealed class Sample
        {
            public int Tick;
            public float OutPre, OutActual, InPre, InActual;
        }

        private readonly Queue<Sample> samples = new Queue<Sample>();
        private Sample last;
        public int LastOut = -1;
        public float OutPre, OutActual, InPre, InActual;

        public void Trim(int now)
        {
            while (samples.Count > 0 && now - samples.Peek().Tick >= 300)
            {
                Sample s = samples.Dequeue();
                OutPre -= s.OutPre;
                OutActual -= s.OutActual;
                InPre -= s.InPre;
                InActual -= s.InActual;
            }
            if (samples.Count == 0)
            {
                last = null;
                OutPre = OutActual = InPre = InActual = 0f;
                LastOut = -1;
            }
        }

        public void Push(int now, bool outgoing, float pre, float actual)
        {
            Trim(now);
            if (last == null || last.Tick != now)
            {
                last = new Sample { Tick = now };
                samples.Enqueue(last);
            }
            if (outgoing)
            {
                LastOut = now;
                last.OutPre += pre;
                last.OutActual += actual;
                OutPre += pre;
                OutActual += actual;
            }
            else
            {
                last.InPre += pre;
                last.InActual += actual;
                InPre += pre;
                InActual += actual;
            }
        }
    }
    internal static class CombatHitContext
    {
        public static Pawn Attacker;
        public static Pawn Defender;

        public static void Set(Pawn attacker, Pawn defender)
        {
            Attacker = attacker;
            Defender = defender;
        }

        public static void Clear()
        {
            Attacker = null;
            Defender = null;
        }
    }
    public static class CombatThreat
    {
        private const int WindowTicks = 300;
        private const float WindowSeconds = 5f;

        private static readonly ConditionalWeakTable<Pawn, Dictionary<Pawn, CombatThreatRecord>> Data =
            new ConditionalWeakTable<Pawn, Dictionary<Pawn, CombatThreatRecord>>();

        private static Dictionary<Pawn, CombatThreatRecord> MapFor(Pawn caster)
        {
            return Data.GetValue(caster, _ => new Dictionary<Pawn, CombatThreatRecord>());
        }

        public static void RecordPlayerHit(Pawn caster, Pawn target, float pre, float actual)
        {
            RecordPlayerHit(caster, target, pre, actual, pre);
        }

        public static void RecordPlayerHit(Pawn caster, Pawn target, float pre, float actual, float windowPre)
        {
            if (caster == null || target == null || caster == target) return;
            if (actual < 0f || (pre <= 0f && windowPre <= 0f)) return;

            Dictionary<Pawn, CombatThreatRecord> map = MapFor(caster);
            CombatThreatRecord rec;
            if (!map.TryGetValue(target, out rec))
            {
                rec = new CombatThreatRecord();
                map[target] = rec;
            }

            int now = Find.TickManager.TicksGame;
            if (pre > 0f)
            {
                if (now - rec.LastTick > WindowTicks)
                {
                    rec.PreToTarget = 0f;
                    rec.ActualToTarget = 0f;
                    rec.PreToCaster = 0f;
                    rec.ActualToCaster = 0f;
                }

                rec.PreToTarget += pre;
                rec.ActualToTarget += actual;
                rec.LastTick = now;
            }
            if (windowPre > 0f && target.HostileTo(caster)) rec.Push(now, true, windowPre, actual);
        }

        public static void RecordIncomingHit(Pawn caster, Pawn attacker, float pre, float actual)
        {
            RecordIncomingHit(caster, attacker, pre, actual, pre);
        }

        public static void RecordIncomingHit(Pawn caster, Pawn attacker, float pre, float actual, float windowPre)
        {
            if (caster == null || attacker == null || caster == attacker) return;
            if (actual < 0f || (pre <= 0f && windowPre <= 0f)) return;

            Dictionary<Pawn, CombatThreatRecord> map = MapFor(caster);
            CombatThreatRecord rec;
            if (!map.TryGetValue(attacker, out rec))
            {
                rec = new CombatThreatRecord();
                map[attacker] = rec;
            }

            int now = Find.TickManager.TicksGame;
            if (pre > 0f)
            {
                if (now - rec.LastTick > WindowTicks)
                {
                    rec.PreToTarget = 0f;
                    rec.ActualToTarget = 0f;
                    rec.PreToCaster = 0f;
                    rec.ActualToCaster = 0f;
                }

                rec.PreToCaster += pre;
                rec.ActualToCaster += actual;
                rec.LastTick = now;
            }
            if (windowPre > 0f && attacker.HostileTo(caster)) rec.Push(now, false, windowPre, actual);
        }
        public static bool HasRecentEnemy(Pawn pawn)
        {
            if (pawn == null || !Data.TryGetValue(pawn, out var map)) return false;
            int now = Find.TickManager.TicksGame;
            foreach (var pair in map)
            {
                int age = now - pair.Value.LastTick;
                if (age >= 0 && age < WindowTicks && LiveEnemy(pawn, pair.Key)
                    && !WargodDeathUtility.HasDyingHediff(pair.Key)) return true;
            }
            return false;
        }
        private static bool LiveEnemy(Pawn p, Pawn other)
        {
            return other != null && other != p && other.Spawned && !other.Dead
                && !other.Downed && other.Map == p.Map && other.HostileTo(p);
        }

        private static float Reduction(float pre, float actual)
        {
            return actual > 0.01f ? pre / actual : 1f;
        }

        private static float Pressure(Pawn p, Pawn only)
        {
            if (p == null || !p.Spawned || p.Dead || p.Downed) return 0f;
            int now = Find.TickManager.TicksGame;
            var map = MapFor(p);
            float outgoing = 0f, incoming = 0f, actual = 0f, weighted = 0f;
            bool active = false;
            foreach (var pair in map)
            {
                Pawn enemy = pair.Key;
                CombatThreatRecord r = pair.Value;
                r.Trim(now);
                bool live = LiveEnemy(p, enemy);
                /*if (Prefs.DevMode && only == null && (r.LastOut >= 0 || r.InPre > 0f || now - r.LastTick < 300))
                    Log.Message($"[RWrdXP] PAIR t={now} {p.ThingID}->{enemy.ThingID} live={live} lastOut={r.LastOut} selfHP={p.MaxHitPoints} enemyHP={enemy.MaxHitPoints} age={(r.LastOut < 0 ? -1 : now - r.LastOut)} out={r.OutPre}/{r.OutActual} in={r.InPre}/{r.InActual}");*/
                if (!live) continue;
                outgoing += Mathf.Max(0f, r.OutPre);
                incoming += Mathf.Max(0f, r.InPre);
                actual += Mathf.Max(0f, r.InActual);
                if (only != null && enemy != only) continue;
                if (r.LastOut >= 0 && now - r.LastOut < 180) active = true;
                weighted += Mathf.Max(0f, r.InPre) * enemy.MaxHitPoints
                    * Reduction(r.OutPre, r.OutActual);
            }
            /*if (Prefs.DevMode && only == null)
                Log.Message($"[RWrdXP] WINDOW t={now} {p.ThingID} count={map.Count} active={active} out={outgoing} in={incoming} actual={actual} weighted={weighted}");*/
            if (!active) return 0f;
            float denominator = Mathf.Max(WindowSeconds, outgoing)
                * Mathf.Max(1f, p.MaxHitPoints * Reduction(incoming, actual));
            return Mathf.Max(0.01f, Mathf.Sqrt(weighted / denominator));
        }

        public static bool HighChallengeHuman(Pawn attacker, Pawn victim)
        {
            return victim != null && victim.def == ThingDefOf.Human
                && !victim.IsHavePowerRoot() && Pressure(attacker, victim) >= 1f;
        }

        public static float CurrentChallenge(Pawn caster)
        {
            float q = Pressure(caster, null);
            if (q <= 1f) return q;
            if (q <= 1.5f) return 1f + (q - 1f) * 0.4f;
            return Mathf.Min(4f, 1.2f + (q - 1.5f) * 1.4f);
        }
        public static float GetChallenge(Pawn caster, Pawn target)
        {
            if (caster == null || target == null || caster.Dead || target.Dead) return 1f;
            if (!target.HostileTo(caster)) return 1f;

            int now = Find.TickManager.TicksGame;
            Dictionary<Pawn, CombatThreatRecord> map = MapFor(caster);
            CombatThreatRecord rec;
            if (!map.TryGetValue(target, out rec)) return 1f;
            if (now - rec.LastTick > WindowTicks) return 1f;

            return ChallengeFor(caster, target, rec, map, now);
        }
        private static float ChallengeFor(
            Pawn caster,
            Pawn target,
            CombatThreatRecord targetRec,
            Dictionary<Pawn, CombatThreatRecord> map,
            int now)
        {
            float casterPre = 0f;
            float casterInPre = 0f;
            float casterInActual = 0f;

            foreach (CombatThreatRecord rec in map.Values)
            {
                if (now - rec.LastTick > WindowTicks) continue;
                casterPre += rec.PreToTarget;
                casterInPre += rec.PreToCaster;
                casterInActual += rec.ActualToCaster;
            }

            float casterReduction = casterInActual > 0.01f
                ? casterInPre / casterInActual
                : 1f;
            float targetReduction = targetRec.ActualToTarget > 0.01f
                ? targetRec.PreToTarget / targetRec.ActualToTarget
                : 1f;

            float casterDps = casterPre / WindowSeconds;
            float targetDps = targetRec.PreToCaster / WindowSeconds;

            float casterEffectiveHp = caster.MaxHitPoints * casterReduction;
            float targetEffectiveHp = target.MaxHitPoints * targetReduction;

            float offenseRatio = targetDps / Mathf.Max(casterDps, 1f);
            float durabilityRatio = targetEffectiveHp / Mathf.Max(casterEffectiveHp, 1f);

            float tier = Mathf.Sqrt(Mathf.Max(0.0001f, offenseRatio * durabilityRatio));
            return Mathf.Clamp(tier, 0.01f, 1.5f);
        }
    }
}
