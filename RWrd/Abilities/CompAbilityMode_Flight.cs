using Electromagnetic.Abilities;
using Electromagnetic.Core;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public class CompAbilityMode_Flight : CompAbilityMode, IAbilityModeListener
    {
        public const string ModeAlways = "Always";
        public const string ModeOnlyForMove = "OnlyForMove";
        public const string ModeNever = "Never";

        private static readonly System.Reflection.FieldInfo LerpTickField =
            HarmonyLib.AccessTools.Field(typeof(Pawn_FlightTracker), "lerpTick");
        private bool ownsFlight;
        private int lastMovingTick;

        public bool OwnsFlight
        {
            get { return this.ownsFlight; }
        }

        public bool TryStartFlight()
        {
            if (this.Caster == null || this.Caster.flight == null) return false;
            if (this.Caster.Flying) return this.ownsFlight;
            if (!this.Caster.flight.CanFlyNow) return false;

            this.Caster.flight.StartFlying();
            this.ownsFlight = this.Caster.Flying;
            return this.ownsFlight;
        }

        public string ModeId
        {
            get { return this.ModeSelect == null ? ModeNever : this.ModeSelect.CurrentId; }
        }

        public bool ShouldFlyNow
        {
            get
            {
                if (this.ModeId == ModeAlways) return true;
                return this.ModeId == ModeOnlyForMove && this.Caster.pather != null && this.Caster.pather.Moving;
            }
        }

        public void OnAbilityModeChanged(int oldMode, int newMode)
        {
            this.ApplyCurrentMode();
        }

        private void ApplyCurrentMode()
        {
            if (this.Caster == null || this.Caster.flight == null) return;

            if (this.ModeId == ModeNever)
            {
                if (this.ownsFlight && this.Caster.Flying) this.StartLandingSmooth();
                this.ownsFlight = false;
                RemoveFlightHediffs();
                return;
            }

            EnsureFlightHediff();
            if (this.ShouldFlyNow)
            {
                this.TryStartFlight();
            }
            else if (!this.ShouldFlyNow && this.ownsFlight && this.Caster.Flying)
            {
                this.StartLandingSmooth();
                this.ownsFlight = false;
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (this.Caster == null || this.Caster.flight == null) return;

            bool moving = this.Caster.pather != null && this.Caster.pather.Moving;
            if (moving) this.lastMovingTick = Find.TickManager.TicksGame;

            if (Find.TickManager.TicksGame % 30 == 0) this.UpdateNPCMode();

            if (this.ModeId == ModeNever)
            {
                if (this.ownsFlight && this.Caster.Flying) this.StartLandingSmooth();
                this.ownsFlight = false;
                return;
            }

            EnsureFlightHediff();
            if (this.ModeId == ModeOnlyForMove)
            {
                if (moving)
                {
                    this.TryStartFlight();
                }
                else if (this.ownsFlight && this.Caster.Flying &&
                         Find.TickManager.TicksGame - this.lastMovingTick > 10)
                {
                    this.StartLandingSmooth();
                    this.ownsFlight = false;
                }
            }
            else if (!this.Caster.Flying)
            {
                this.TryStartFlight();
            }

            if (!this.ownsFlight) return;
            Hediff_RWrd_PowerRoot root = this.Caster.GetPowerRoot();
            if (root == null || root.energy == null || root.energy.AvailableLevel >= 50) return;
            if (!this.Caster.Flying || Find.TickManager.TicksGame % 60 != 0) return;

            if (root.energy.energy >= root.energy.FlightConsumptionPerSecond)
            {
                root.energy.SetEnergy(-root.energy.FlightConsumptionPerSecond);
            }
            else
            {
                this.ModeSelect.SetMode(ModeNever);
            }
        }

        public void StartLandingSmooth()
        {
            if (this.Caster == null || this.Caster.flight == null) return;
            this.Caster.flight.ForceLand();
            LerpTickField.SetValue(this.Caster.flight, 0);
            this.Caster.flight.FlightTick();
        }

        public void ShutdownFlight()
        {
            if (this.Caster == null || this.Caster.flight == null) return;

            if (this.Caster.Flying)
            {
                this.StartLandingSmooth();
            }
            this.ownsFlight = false;
            this.RemoveFlightHediffs();
        }
        private void UpdateNPCMode()
        {
            if (this.Caster.Faction != null && this.Caster.Faction.IsPlayer) return;
            if (this.Caster.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_Flight) == null) return;
            Hediff_RWrd_PowerRoot root = this.Caster.GetPowerRoot();
            if (root == null || root.energy == null || this.Caster.flight == null || this.ModeSelect == null) return;

            string desired;
            if (root.energy.AvailableLevel >= 50)
            {
                desired = ModeOnlyForMove;
            }
            else
            {
                desired = root.energy.energy > root.energy.MaxAvailableEnergy * 0.5f
                    ? ModeOnlyForMove
                    : ModeNever;
            }
            if (this.ModeId != desired) this.ModeSelect.SetMode(desired);
        }

        private void EnsureFlightHediff()
        {
            Hediff_RWrd_PowerRoot root = this.Caster.GetPowerRoot();
            if (root == null || root.energy == null) return;
            HediffDef wanted = root.energy.AvailableLevel >= 50 ? RWrd_DefOf.RWrd_Antigravity : RWrd_DefOf.RWrd_Flight;
            HediffDef other = wanted == RWrd_DefOf.RWrd_Antigravity ? RWrd_DefOf.RWrd_Flight : RWrd_DefOf.RWrd_Antigravity;

            Tools.RemoveHediffIfExists(this.Caster, other);
            if (!this.Caster.health.hediffSet.HasHediff(wanted))
            {
                this.Caster.health.AddHediff(HediffMaker.MakeHediff(wanted, this.Caster));
            }
        }

        private void RemoveFlightHediffs()
        {
            Tools.RemoveHediffIfExists(this.Caster, RWrd_DefOf.RWrd_Flight);
            Tools.RemoveHediffIfExists(this.Caster, RWrd_DefOf.RWrd_Antigravity);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref this.ownsFlight, "rwrd_ownsFlight", false);
        }
    }
}
