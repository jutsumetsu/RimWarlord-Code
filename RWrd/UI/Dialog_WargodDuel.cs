using Electromagnetic.HighTitles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.UI
{
    public class Dialog_WargodDuel : Window
    {
        private readonly Pawn challenger;
        private readonly List<Pawn> candidates;
        private Vector2 scrollPosition;

        public override Vector2 InitialSize
        {
            get { return new Vector2(420f, 520f); }
        }

        public Dialog_WargodDuel(Pawn challenger)
        {
            this.challenger = challenger;
            this.candidates = GameComponent_WargodDuel.Candidates(challenger);
            this.doCloseX = true;
            this.absorbInputAroundWindow = true;
            this.closeOnCancel = true;
            this.forcePause = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "RWrd_Duel_ChooseTarget".Translate());
            Text.Font = GameFont.Small;
            Rect outRect = new Rect(0f, 40f, inRect.width, inRect.height - 40f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 20f, candidates.Count * 30f);
            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
            for (int i = 0; i < candidates.Count; i++)
            {
                Pawn pawn = candidates[i];
                Rect row = new Rect(0f, i * 30f, viewRect.width, 28f);
                string label = pawn.LabelShortCap;
                if (Widgets.ButtonText(row, label))
                {
                    GameComponent_WargodDuel.Instance.Begin(challenger, pawn);
                    Close();
                    break;
                }
            }
            Widgets.EndScrollView();
        }
    }
}
