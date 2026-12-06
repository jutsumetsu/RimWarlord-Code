using LudeonTK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using RimWorld;

namespace Electromagnetic.Core
{
    public static class DebugActions_Core
    {
        [DebugAction("Electromagnetic", "Wargod: force kill selected",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ForceKillSelected(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return;
            WargodDeathUtility.ForceKill(pawn, null);
        }

        [DebugAction("Electromagnetic", "Wargod: force destroy selected",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ForceDestroySelected(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed) return;
            WargodDeathUtility.ForceDestroy(pawn);
        }
        private static void GainHighEmotion(Pawn pawn, string thoughtDefName)
        {
            if (pawn == null || pawn.needs?.mood?.thoughts?.memories == null) return;


            ThoughtDef def = DefDatabase<ThoughtDef>.GetNamed(thoughtDefName, false);
            if (def == null)
            {
                Messages.Message("RWrd_DebugThoughtMissing".Translate(thoughtDefName),
                    MessageTypeDefOf.RejectInput);
                return;
            }


            pawn.needs.mood.thoughts.memories.TryGainMemory(def);
            Thought_Memory memory = pawn.needs.mood.thoughts.memories.Memories
                .LastOrDefault(m => m.def == def);
            if (memory != null)
            {
                RimpsycheBridge.ProcessThought(pawn, memory);
            }
        }


        [DebugAction("Electromagnetic", "Rimpsyche: high emotion - lover died",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void EmotionLoverDied(Pawn pawn)
        {
            GainHighEmotion(pawn, "MyLoverDied");
        }


        [DebugAction("Electromagnetic", "Rimpsyche: high emotion - kin died",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void EmotionKinDied(Pawn pawn)
        {
            GainHighEmotion(pawn, "MyKinDied");
        }


        [DebugAction("Electromagnetic", "Rimpsyche: high emotion - witnessed family death",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void EmotionWitnessedFamilyDeath(Pawn pawn)
        {
            GainHighEmotion(pawn, "WitnessedDeathFamily");
        }


        [DebugAction("Electromagnetic", "Rimpsyche: high emotion - bloodlust kill",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void EmotionBloodlustKill(Pawn pawn)
        {
            GainHighEmotion(pawn, "KilledHumanlikeBloodlust");
        }
    }
}
