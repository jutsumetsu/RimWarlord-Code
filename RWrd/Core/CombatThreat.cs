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
            if (caster == null || target == null || caster == target) return;
            if (pre <= 0f || actual < 0f) return;

            Dictionary<Pawn, CombatThreatRecord> map = MapFor(caster);
            CombatThreatRecord rec;
            if (!map.TryGetValue(target, out rec))
            {
                rec = new CombatThreatRecord();
                map[target] = rec;
            }

            int now = Find.TickManager.TicksGame;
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

        public static void RecordIncomingHit(Pawn caster, Pawn attacker, float pre, float actual)
        {
            if (caster == null || attacker == null || caster == attacker) return;
            if (pre <= 0f || actual < 0f) return;

            Dictionary<Pawn, CombatThreatRecord> map = MapFor(caster);
            CombatThreatRecord rec;
            if (!map.TryGetValue(attacker, out rec))
            {
                rec = new CombatThreatRecord();
                map[attacker] = rec;
            }

            int now = Find.TickManager.TicksGame;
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

        public static float CurrentChallenge(Pawn caster)
        {
            if (caster == null || caster.Dead) return 0f;

            int now = Find.TickManager.TicksGame;
            Dictionary<Pawn, CombatThreatRecord> map = MapFor(caster);
            float best = 0f;

            foreach (KeyValuePair<Pawn, CombatThreatRecord> pair in map)
            {
                Pawn target = pair.Key;
                CombatThreatRecord rec = pair.Value;

                if (now - rec.LastTick > WindowTicks) continue;
                if (target == null || target.Dead || target.Downed) continue;
                if (!target.HostileTo(caster)) continue;

                float challenge = ChallengeFor(caster, target, rec, map, now);
                if (challenge > best) best = challenge;
            }

            return best;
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
