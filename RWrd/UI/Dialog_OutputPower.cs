using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;
using RimWorld;
using Electromagnetic.Abilities;
using Electromagnetic.Core;
using Electromagnetic.Setting;

namespace Electromagnetic.UI
{
    public class Dialog_OutputPower : Window
    {
        private Vector2 scrollPosition;
        private readonly ITab_Pawn_RWrd parent;
        public Dialog_OutputPower(ITab_Pawn_RWrd parent)
        {
            doCloseButton = false;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            forcePause = true;
            this.parent = parent;
        }
        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;

            Text.Anchor = TextAnchor.MiddleLeft;
            Pawn pawn = parent.pawn;
            if (parent.GetSelectedPawn() == null)
            {
                Close();
            }
            List<RWrd_PsyCastBase> abilities = new List<RWrd_PsyCastBase>();
            foreach (Ability ability in pawn.abilities.abilities)
            {
                if (ability is RWrd_PsyCastBase && ability.CompOfType<CompAbilityEffect_ReduceEnergy>() is CompAbilityEffect_ReduceEnergy compAbilityEffect_ReduceEnergy)
                {
                    if (compAbilityEffect_ReduceEnergy.Props.isAttack)
                    {
                        abilities.Add(ability as RWrd_PsyCastBase);
                    }
                }
            }
            var dialogTitleLabel = new Rect(inRect.x, inRect.y, 300, 24);
            Widgets.Label(dialogTitleLabel, "RWrd_OutputPower".Translate() + "(" + pawn.Name.ToStringShort + ")");
            Rect outRect = new Rect(inRect);
            outRect.y += 30;
            outRect.yMax -= 70f;
            outRect.width -= 16f;
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, abilities.Count() * 35f);
            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
            float num = 0f;
            // 近战出力
            DrawPercentRow(new Rect(0f, num, viewRect.width, 32f), TexCommand.Draft,
               "RWrd_CombatAttack".Translate(),
               ref pawn.GetPowerRoot().energy.outputPower, 1f, 100f, Tools.ExpectedMeleeDamage(pawn));
            num += 35f;
            // 余波设置
            if (RWrdSettings.PowerfulEnergyWave)
            {
                //绘制图标
                Text.Font = GameFont.Small;
                Rect iconRect = new Rect(0f, num, 32, 32);
                GUI.DrawTexture(iconRect, ContentFinder<Texture2D>.Get("UI/Gizmos/EMPower", true));
                 //名称显示
                Rect rect = new Rect(iconRect.xMax + 5, num, 105f, 32f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.CheckboxLabeled(rect, "RWrd_EnergyWave".Translate(), ref pawn.GetPowerRoot().energy.personalEnergyWave);
                Text.Anchor = TextAnchor.UpperLeft;
                rect.x = rect.xMax + 10;
                rect.width = 100;
                if (pawn.GetPowerRoot().energy.personalEnergyWave)
                {
                    //滑条绘制
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Rect sliderRect = new Rect(iconRect.xMax + 110f, num, 180f, 32f);
                    Rect textFieldNumeric = new Rect(sliderRect.xMax + 30f, num, 60f, 32f);
                    float textFieldNumber = pawn.GetPowerRoot().energy.wavePower * 100;
                    string text = textFieldNumber.ToString("000.00");
                    Widgets.TextFieldNumeric<float>(textFieldNumeric, ref textFieldNumber, ref text, 0f, 100f);
                    pawn.GetPowerRoot().energy.wavePower = textFieldNumber / 100;
                    string waveLabel = "RWrd_ExpectedDamage".Translate(Tools.ExpectedWaveDamage(pawn).ToString());
                    pawn.GetPowerRoot().energy.wavePower = Widgets.HorizontalSlider(sliderRect, pawn.GetPowerRoot().energy.wavePower, 0f, 1f, false, waveLabel);
                    Text.Font = GameFont.Medium;
                    Widgets.Label(new Rect(textFieldNumeric.xMax, textFieldNumeric.y, 20f, 32f), "%");
                    num += 35f;
                    // 余波范围
                    DrawPercentRowRange(new Rect(0f, num, viewRect.width, 32f), ContentFinder<Texture2D>.Get("UI/Gizmos/PowerWave", true),
                       "RWrd_WaveRange".Translate(),
                       ref pawn.GetPowerRoot().energy.waveRange, 2f, 200f, () => Tools.ExpectedWaveRange(pawn));
                }
                num += 35f;
            }
            // 技能列表
            foreach (RWrd_PsyCastBase ability1 in abilities)
            {
                DrawPercentRow(new Rect(0f, num, viewRect.width, 32f), ContentFinder<Texture2D>.Get(ability1.def.iconPath, true),
                   ability1.def.LabelCap,
                   ref ability1.outputPower, 2f, 200f, Tools.ExpectedAbilityDamage(pawn, ability1));
                Widgets.Checkbox(new Vector2(118f, num + 4f), ref ability1.autoCast, 24f);
                num += 35f;
            }
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.EndScrollView();
        }
        private static void DrawPercentRow(Rect row, Texture2D icon, string label, ref float value,
            float sliderMax, float fieldMax, float damagePreview)
        {
            Text.Font = GameFont.Small;
            GUI.DrawTexture(new Rect(row.x, row.y, 32f, 32f), icon);

            Rect labelRect = new Rect(row.x + 37f, row.y, row.width * 0.7f, 32f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.LabelFit(labelRect, label);
            Text.Anchor = TextAnchor.UpperLeft;

            Rect sliderRect = new Rect(row.x + 142f, row.y, 180f, 32f);
            Rect fieldRect = new Rect(sliderRect.xMax + 30f, row.y, 60f, 32f);

            float shown = value * 100f;
            string text = shown.ToString("000.00");
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.TextFieldNumeric<float>(fieldRect, ref shown, ref text, 0f, fieldMax);
            string sliderLabel = damagePreview < 1000000 ? "RWrd_ExpectedDamage".Translate(damagePreview.ToString()) : "RWrd_ExpectedDamage".Translate(damagePreview.ToString("E"));
            value = Widgets.HorizontalSlider(sliderRect, shown / 100f, 0f, sliderMax, false, sliderLabel);

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(fieldRect.xMax, fieldRect.y, 20f, 32f), "%");
        }
        private static void DrawPercentRowRange(Rect row, Texture2D icon, string label, ref float value,
            float sliderMax, float fieldMax, Func<float> rangePreview)
        {
            Text.Font = GameFont.Small;
            GUI.DrawTexture(new Rect(row.x, row.y, 32f, 32f), icon);

            Rect labelRect = new Rect(row.x + 37f, row.y, row.width * 0.7f, 32f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.LabelFit(labelRect, label);
            Text.Anchor = TextAnchor.UpperLeft;

            Rect sliderRect = new Rect(row.x + 142f, row.y, 180f, 32f);
            Rect fieldRect = new Rect(sliderRect.xMax + 30f, row.y, 60f, 32f);

            float shown = value * 100f;
            string text = shown.ToString("000.00");
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.TextFieldNumeric<float>(fieldRect, ref shown, ref text, 0f, fieldMax);
            string sliderLabel = rangePreview != null
                ? "RWrd_ExpectedRadius".Translate(rangePreview().ToString("0"))
                : null;
            value = Widgets.HorizontalSlider(sliderRect, shown / 100f, 0f, sliderMax, false, sliderLabel);

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(fieldRect.xMax, fieldRect.y, 20f, 32f), "%");
        }
    }
}
