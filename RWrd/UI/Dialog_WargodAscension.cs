using Electromagnetic.HighTitles;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.UI
{
    public class Dialog_WargodAscension : Window
    {
        private readonly Pawn pawn;
        private readonly List<Pawn> candidates;

        public override Vector2 InitialSize
        {
            get { return new Vector2(420f, 220f); }
        }

        public Dialog_WargodAscension(Pawn pawn)
        {
            this.pawn = pawn;
            this.candidates = GameComponent_WargodDuel.Candidates(pawn);
            this.doCloseX = true;
            this.absorbInputAroundWindow = true;
            this.closeOnCancel = true;
            this.forcePause = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "RWrd_Ascension_DialogTitle".Translate());
            Text.Font = GameFont.Small;

            float y = 40f;
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), "RWrd_Ascension_Rule".Translate());
            y += 28f;
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), "RWrd_Ascension_Kills".Translate(
                WargodAscensionUtility.Kills(pawn).ToString(),
                WargodAscensionUtility.RequiredKills.ToString()));
            y += 24f;
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), "RWrd_Ascension_Command".Translate(
                WargodAscensionUtility.Commanded(pawn).ToString(),
                WargodAscensionUtility.RequiredCommand.ToString()));
            y += 24f;
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), "RWrd_Ascension_Recognized".Translate(
                WargodAscensionUtility.Recognitions(pawn).ToString(),
                WargodAscensionUtility.RequiredRecognitions.ToString()));
            y += 34f;

            if (pawn.Faction == Faction.OfPlayer)
            {
                Rect buttonRect = new Rect(0f, y, inRect.width, 36f);
                if (Widgets.ButtonText(buttonRect, "RWrd_Duel_Start".Translate()))
                {
                    GameComponent_WargodDuel duel = GameComponent_WargodDuel.Instance;
                    if (candidates.Count == 0)
                    {
                        Messages.Message("RWrd_Duel_NoTarget".Translate(),
                            MessageTypeDefOf.RejectInput, false);
                    }
                    else if (duel.IsDuelist(pawn))
                    {
                        Messages.Message("RWrd_Duel_Ongoing".Translate(pawn.Name.ToStringShort),
                            MessageTypeDefOf.RejectInput, false);
                    }
                    else
                    {
                        Find.WindowStack.Add(new Dialog_WargodDuel(pawn));
                    }
                }
                if (Mouse.IsOver(buttonRect))
                {
                    TooltipHandler.TipRegion(buttonRect, "RWrd_Duel_StartTip".Translate());
                }
            }
        }
    }
}
