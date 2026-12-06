using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.GameComponents
{
    internal static class DirectorLetterFlavor
    {
        private static readonly ConditionalWeakTable<Letter, object> Applied =
            new ConditionalWeakTable<Letter, object>();

        private static readonly ConditionalWeakTable<Letter, DirectorEventContext>
            DelayedContexts = new ConditionalWeakTable<Letter, DirectorEventContext>();

        internal static StorytellerDef PendingSpeaker;

        internal static void RememberDelayed(Letter letter)
        {
            if (letter == null) return;
            DirectorEventContext context = DirectorEventContextStack.Current;
            if (context != null)
            {
                DelayedContexts.Add(letter, context);
            }
        }

        internal static DirectorEventContext TakeDelayed(Letter letter)
        {
            if (letter == null) return null;
            DirectorEventContext context;
            if (DelayedContexts.TryGetValue(letter, out context))
            {
                return context;
            }
            return null;
        }

        public static DirectorLetterFlavorDef Pick(
            DirectorEventContext context, bool requireOverlay)
        {
            GameComponent_RWrdDirector comp = GameComponent_RWrdDirector.Instance;
            if (comp == null || !GameComponent_RWrdDirector.IsDirectorActive) return null;

            StorytellerDef speaker = PendingSpeaker;
            if (speaker == null && comp.PrimaryPersona != null)
            {
                speaker = comp.PrimaryPersona.def;
            }

            if (context == null)
            {
                context = new DirectorEventContext("Letter");
            }

            List<DirectorLetterFlavorDef> candidates = new List<DirectorLetterFlavorDef>();
            int bestPriority = int.MinValue;

            foreach (DirectorLetterFlavorDef def in DefDatabase<DirectorLetterFlavorDef>.AllDefs)
            {
                if (comp.stage < def.minStage || comp.stage > def.maxStage) continue;
                if (def.speaker != null && def.speaker != speaker) continue;
                if (!string.IsNullOrEmpty(def.eventKind) &&
                    def.eventKind != context.kind) continue;
                if (def.letterDef != null && def.letterDef != context.letterDef) continue;
                if (def.incidentDefs != null && def.incidentDefs.Count > 0 &&
                    (context.incident == null ||
                     !def.incidentDefs.Contains(context.incident))) continue;
                if (def.incidentCategories != null && def.incidentCategories.Count > 0 &&
                    (context.incidentCategory == null ||
                     !def.incidentCategories.Contains(context.incidentCategory))) continue;
                if (!FactionMatches(def.factionFilter, context.faction)) continue;
                if (def.minPoints >= 0 && context.points < def.minPoints) continue;
                if (def.maxPoints >= 0 && context.points > def.maxPoints) continue;

                if (requireOverlay)
                {
                    if (def.overlayScene == null) continue;
                }
                else
                {
                    if (def.textKeys == null || def.textKeys.Count == 0) continue;
                }

                if (def.priority > bestPriority)
                {
                    bestPriority = def.priority;
                    candidates.Clear();
                }
                if (def.priority == bestPriority)
                {
                    candidates.Add(def);
                }
            }

            if (candidates.Count == 0) return null;
            return candidates.RandomElementByWeight(
                d => Mathf.Max(0.01f, d.weight));
        }

        public static void TryApply(Letter letter, DirectorEventContext context)
        {
            if (letter == null || letter.def == null) return;
            if (Applied.TryGetValue(letter, out _)) return;

            ChoiceLetter choice = letter as ChoiceLetter;
            if (choice == null) return;

            GameComponent_RWrdDirector comp = GameComponent_RWrdDirector.Instance;
            if (comp == null || !GameComponent_RWrdDirector.IsDirectorActive) return;
            if (comp.stage != DirectorStage.Signs) return;

            if (context == null)
            {
                context = new DirectorEventContext("Letter");
            }
            context.letterDef = letter.def;

            DirectorLetterFlavorDef picked =
                Pick(context, requireOverlay: false);
            if (picked == null) return;
            if (!Rand.Chance(picked.letterChance)) return;

            StorytellerDef speaker = PendingSpeaker;
            if (speaker == null && comp.PrimaryPersona != null)
            {
                speaker = comp.PrimaryPersona.def;
            }

            string key = picked.textKeys.RandomElement();
            TaggedString flavor = key.Translate(
                speaker == null ? "" : speaker.label,
                context.faction == null ? "" : context.faction.Name,
                context.pawn == null ? "" : context.pawn.LabelShort,
                context.points);

            choice.Text = choice.Text + "\n\n" + flavor;
            Applied.Add(letter, null);
        }

        private static bool FactionMatches(
            DirectorFactionFilter filter, Faction faction)
        {
            switch (filter)
            {
                case DirectorFactionFilter.Hostile:
                    return faction != null && faction.HostileTo(Faction.OfPlayer);
                case DirectorFactionFilter.NonHostile:
                    return faction == null || !faction.HostileTo(Faction.OfPlayer);
                case DirectorFactionFilter.Player:
                    return faction == Faction.OfPlayer;
                case DirectorFactionFilter.Other:
                    return faction != null && faction != Faction.OfPlayer;
                default:
                    return true;
            }
        }
    }
    internal static class DirectorEventContextStack
    {
        private static readonly List<DirectorEventContext> stack =
            new List<DirectorEventContext>();

        public static DirectorEventContext Current =>
            stack.Count > 0 ? stack[stack.Count - 1] : null;

        public static void Push(DirectorEventContext context)
        {
            // 必须无条件压栈，Prefix/Finalizer 才能配对。
            stack.Add(context);
        }

        public static void Pop()
        {
            if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
        }
    }

    internal static class DirectorEventClassifier
    {
        public static DirectorEventContext FromIncident(
            IncidentWorker worker, IncidentParms parms)
        {
            IncidentDef def = worker?.def;
            if (def == null) return null;

            string kind;
            if (worker is IncidentWorker_RaidEnemy)
                kind = "Raid";
            else if (worker is IncidentWorker_WandererJoin)
                kind = "WandererJoin";
            else if (worker is IncidentWorker_TraderCaravanArrival)
                kind = "TradeCaravan";
            else if (worker is IncidentWorker_GiveQuest ||
                     def.category == IncidentCategoryDefOf.GiveQuest)
                kind = "QuestOffer";
            else if (def.category == IncidentCategoryDefOf.ThreatBig)
                kind = "ThreatBig";
            else if (def.category == IncidentCategoryDefOf.ThreatSmall)
                kind = "ThreatSmall";
            else if (def.letterDef == LetterDefOf.PositiveEvent)
                kind = "PositiveEvent";
            else if (def.letterDef == LetterDefOf.NegativeEvent)
                kind = "NegativeEvent";
            else if (def.letterDef == LetterDefOf.NeutralEvent)
                kind = "NeutralEvent";
            else
                kind = "Incident";

            return new DirectorEventContext(kind)
            {
                incident = def,
                incidentCategory = def.category,
                letterDef = def.letterDef,
                faction = parms?.faction,
                points = Mathf.RoundToInt(parms?.points ?? 0f)
            };
        }
    }
    internal static class DirectorEventResponseUtility
    {
        public static void TryPlayOverlay(DirectorEventContext context)
        {
            GameComponent_RWrdDirector comp = GameComponent_RWrdDirector.Instance;
            if (comp == null || !GameComponent_RWrdDirector.IsDirectorActive) return;
            if (comp.stage != DirectorStage.Active) return;
            if (comp.session != null) return;

            DirectorLetterFlavorDef picked =
                DirectorLetterFlavor.Pick(context, requireOverlay: true);
            if (picked == null || picked.overlayScene == null) return;
            if (!Rand.Chance(picked.overlayChance)) return;
            if (!comp.CanStart(picked.overlayScene)) return;

            comp.ForcePlay(picked.overlayScene);
        }
    }
}
