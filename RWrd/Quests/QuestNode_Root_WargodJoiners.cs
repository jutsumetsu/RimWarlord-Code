using Electromagnetic.Incidents;
using RimWorld.QuestGen;
using RimWorld.Planet;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Quests
{
    public abstract class QuestNode_Root_WargodJoinerBase : QuestNode_Root_WandererJoin_WalkIn
    {
        private string signalAccept;
        private string signalReject;

        protected abstract string LetterLabelKey { get; }

        protected abstract string LetterTextKey { get; }

        protected override bool TestRunInt(Slate slate)
        {
            if (!base.TestRunInt(slate))
            {
                return false;
            }
            Map map;
            if (!slate.TryGet<Map>("map", out map))
            {
                map = Find.AnyPlayerHomeMap;
            }
            return WargodIncidentUtility.ColonyHasWargod(map);
        }

        protected override void AddSpawnPawnQuestParts(Quest quest, Map map, Pawn pawn)
        {
            signalAccept = QuestGenUtility.HardcodedSignalWithQuestID("Accept");
            signalReject = QuestGenUtility.HardcodedSignalWithQuestID("Reject");
            quest.Signal(signalAccept, delegate
            {
                quest.SetFaction(Gen.YieldSingle(pawn), Faction.OfPlayer);
                quest.PawnsArrive(Gen.YieldSingle(pawn), null, map.Parent);
                QuestGen_End.End(quest, QuestEndOutcome.Success);
            });
            quest.Signal(signalReject, delegate
            {
                quest.GiveDiedOrDownedThoughts(pawn, PawnDiedOrDownedThoughtsKind.DeniedJoining);
                QuestGen_End.End(quest, QuestEndOutcome.Fail);
            });
        }

        public override void SendLetter_NewTemp(Quest quest, Pawn pawn, Map map)
        {
            TaggedString title = LetterLabelKey.Translate(pawn.Named("PAWN")).AdjustedFor(pawn);
            TaggedString letterText = LetterTextKey.Translate(pawn.Named("PAWN")).AdjustedFor(pawn);
            AppendExtraLetterInfo(ref letterText, pawn);
            PawnRelationUtility.TryAppendRelationsWithColonistsInfo(ref letterText, ref title, pawn);
            ChoiceLetter_AcceptJoiner letter = (ChoiceLetter_AcceptJoiner)LetterMaker.MakeLetter(
                title, letterText, LetterDefOf.AcceptJoiner);
            letter.signalAccept = signalAccept;
            letter.signalReject = signalReject;
            letter.quest = quest;
            letter.overrideMap = map;
            letter.StartTimeout(60000);
            Find.LetterStack.ReceiveLetter(letter);
        }

        protected virtual void AppendExtraLetterInfo(ref TaggedString letterText, Pawn pawn)
        {
        }
    }

    public class QuestNode_Root_WargodSeeker : QuestNode_Root_WargodJoinerBase
    {
        protected override string LetterLabelKey
        {
            get { return "RWrd_LetterLabel_WargodSeeker"; }
        }

        protected override string LetterTextKey
        {
            get { return "RWrd_LetterText_WargodSeeker"; }
        }

        public override Pawn GeneratePawn_NewTemp(Map map)
        {
            Pawn pawn = base.GeneratePawn_NewTemp(map);
            WargodIncidentUtility.GiveSignatureSkill(pawn);
            return pawn;
        }

        protected override void AppendExtraLetterInfo(ref TaggedString letterText, Pawn pawn)
        {
            ApplyBestSkillInfoToLetter(ref letterText, pawn);
        }
    }

    public class QuestNode_Root_WargodConvert : QuestNode_Root_WargodJoinerBase
    {
        protected override string LetterLabelKey
        {
            get { return "RWrd_LetterLabel_WargodConvert"; }
        }

        protected override string LetterTextKey
        {
            get { return "RWrd_LetterText_WargodConvert"; }
        }

        public override Pawn GeneratePawn_NewTemp(Map map)
        {
            PawnKindDef kind = WargodIncidentUtility.RandomConvertKind();
            if (kind == null)
            {
                return base.GeneratePawn_NewTemp(map);
            }
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, FactionUtility.DefaultFactionFrom(kind.defaultFactionDef), PawnGenerationContext.NonPlayer, map?.Tile, forceGenerateNewPawn: true, allowDead: false, allowDowned: false, canGeneratePawnRelations: true, mustBeCapableOfViolence: true, 20f, forceAddFreeWarmLayerIfNeeded: false, allowGay: true, allowPregnant: true, allowFood: true, allowAddictions: true, inhabitant: false, certainlyBeenInCryptosleep: false, forceRedressWorldPawnIfFormerColonist: false, worldPawnFactionDoesntMatter: false, 0f, 0f, null, 1f, null, null, null, null, null, null, null, null, null, null, null, null, forceNoIdeo: false, forceNoBackstory: false, forbidAnyTitle: false, forceDead: false, null, null, null, null, null, 0f, DevelopmentalStage.Adult, null, null, null, forceRecruitable: true));
            if (!pawn.IsWorldPawn())
            {
                Find.WorldPawns.PassToWorld(pawn);
            }
            return pawn;
        }
    }
}
