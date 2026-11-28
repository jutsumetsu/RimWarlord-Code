using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.UI
{
    public class Dialog_MealIngredients : Window
    {
        private readonly ThingDef meal;
        private readonly List<ThingDef[]> slots;
        private readonly List<string> slotLabels;
        private readonly Action<ThingDef[]> onConfirm;
        private readonly List<int> selected = new List<int>();
        private Vector2 scrollPosition;

        public override Vector2 InitialSize
        {
            get { return new Vector2(560f, 420f); }
        }

        public Dialog_MealIngredients(ThingDef meal, List<ThingDef[]> slots, List<string> slotLabels, Action<ThingDef[]> onConfirm)
        {
            this.meal = meal;
            this.slots = slots;
            this.slotLabels = slotLabels;
            this.onConfirm = onConfirm;
            doCloseButton = false;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            forcePause = true;
            for (int i = 0; i < slots.Count; i++)
            {
                selected.Add(0);
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;
            Rect titleRect = new Rect(inRect.x, inRect.y, inRect.width, 30f);
            Widgets.Label(titleRect, "RWrd_AtomSplitMealTitle".Translate(meal.LabelCap));
            float listTop = titleRect.yMax + 5f;
            Rect listRect = new Rect(inRect.x, listTop, inRect.width, inRect.yMax - listTop - 40f);
            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, slots.Count * 34f);
            Widgets.BeginScrollView(listRect, ref scrollPosition, viewRect);
            for (int i = 0; i < slots.Count; i++)
            {
                Rect row = new Rect(0f, i * 34f, viewRect.width, 30f);
                Rect labelRect = new Rect(row.x, row.y, row.width * 0.4f, 30f);
                Widgets.Label(labelRect, i < slotLabels.Count ? slotLabels[i] : "");
                Rect buttonRect = new Rect(labelRect.xMax + 5f, row.y, row.width - labelRect.width - 5f, 30f);
                if (Widgets.ButtonText(buttonRect, slots[i][selected[i]].LabelCap))
                {
                    OpenIngredientMenu(i);
                }
            }
            Widgets.EndScrollView();
            Rect cancelRect = new Rect(inRect.xMax - 110f, inRect.yMax - 30f, 100f, 30f);
            Rect confirmRect = new Rect(cancelRect.x - 110f, inRect.yMax - 30f, 100f, 30f);
            if (Widgets.ButtonText(confirmRect, "Confirm".Translate()))
            {
                Confirm();
            }
            if (Widgets.ButtonText(cancelRect, "Cancel".Translate()))
            {
                Close();
            }
        }

        private void OpenIngredientMenu(int slotIndex)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            ThingDef[] defs = slots[slotIndex];
            for (int i = 0; i < defs.Length; i++)
            {
                int index = i;
                options.Add(new FloatMenuOption(defs[i].LabelCap, delegate
                {
                    selected[slotIndex] = index;
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void Confirm()
        {
            ThingDef[] result = new ThingDef[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                result[i] = slots[i][selected[i]];
            }
            onConfirm(result.Distinct().ToArray());
            Close();
        }
    }
}
