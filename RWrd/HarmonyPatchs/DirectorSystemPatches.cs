using Electromagnetic.GameComponents;
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Verse.AI;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    internal static class DirectorIncidentContextPatch
    {
        [HarmonyPrefix]
        private static void Prefix(IncidentWorker __instance, IncidentParms parms)
        {
            DirectorEventContextStack.Push(
                DirectorEventClassifier.FromIncident(__instance, parms));
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            DirectorEventResponseUtility.TryPlayOverlay(
                DirectorEventContextStack.Current);
            DirectorEventContextStack.Pop();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class DirectorDeathContextPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Pawn __instance)
        {
            DirectorEventContext context = null;
            if (__instance != null && __instance.IsFreeColonist)
            {
                context = new DirectorEventContext("Death")
                {
                    pawn = __instance,
                    faction = Faction.OfPlayer,
                    letterDef = LetterDefOf.Death
                };
            }
            DirectorEventContextStack.Push(context);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            DirectorEventResponseUtility.TryPlayOverlay(
                DirectorEventContextStack.Current);
            DirectorEventContextStack.Pop();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(MentalStateHandler), nameof(MentalStateHandler.TryStartMentalState))]
    internal static class DirectorMentalBreakContextPatch
    {
        private static readonly FieldInfo PawnField =
            AccessTools.Field(typeof(MentalStateHandler), "pawn");

        [HarmonyPrefix]
        private static void Prefix(MentalStateHandler __instance, MentalStateDef stateDef)
        {
            Pawn pawn = PawnField.GetValue(__instance) as Pawn;
            DirectorEventContext context = null;
            if (pawn != null && pawn.IsFreeColonist)
            {
                context = new DirectorEventContext(
                    stateDef != null && stateDef.IsExtreme
                        ? "MentalBreakExtreme"
                        : "MentalBreak")
                {
                    pawn = pawn,
                    faction = Faction.OfPlayer
                };
            }
            DirectorEventContextStack.Push(context);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            DirectorEventResponseUtility.TryPlayOverlay(
                DirectorEventContextStack.Current);
            DirectorEventContextStack.Pop();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
    internal static class DirectorResearchContextPatch
    {
        [HarmonyPrefix]
        private static void Prefix(ResearchProjectDef proj, bool doCompletionLetter)
        {
            DirectorEventContext context = null;
            if (doCompletionLetter && proj != null)
            {
                context = new DirectorEventContext("ResearchCompleted")
                {
                    faction = Faction.OfPlayer
                };
            }
            DirectorEventContextStack.Push(context);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            DirectorEventResponseUtility.TryPlayOverlay(
                DirectorEventContextStack.Current);
            DirectorEventContextStack.Pop();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(Quest), nameof(Quest.End))]
    internal static class DirectorQuestContextPatch
    {
        [HarmonyPrefix]
        private static void Prefix(QuestEndOutcome outcome, bool sendLetter)
        {
            DirectorEventContext context = null;
            if (sendLetter)
            {
                context = new DirectorEventContext(
                    outcome == QuestEndOutcome.Success
                        ? "QuestCompleted"
                        : "QuestFailed");
            }
            DirectorEventContextStack.Push(context);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            DirectorEventResponseUtility.TryPlayOverlay(
                DirectorEventContextStack.Current);
            DirectorEventContextStack.Pop();
            return __exception;
        }
    }
    [HarmonyPatch(typeof(LetterStack), nameof(LetterStack.ReceiveLetter),
        new[] { typeof(Letter), typeof(string), typeof(int), typeof(bool) })]
    internal static class DirectorLetterPatch
    {
        public static void Prefix(Letter __0, int __2)
        {
            if (__2 > 0)
            {
                DirectorLetterFlavor.RememberDelayed(__0);
                return;
            }

            DirectorLetterFlavor.TryApply(
                __0,
                DirectorLetterFlavor.TakeDelayed(__0)
                    ?? DirectorEventContextStack.Current);
        }
    }
}
