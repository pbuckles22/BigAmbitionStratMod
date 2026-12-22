using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    // Day-end milestone gates from checkpoint_autosave_spec.md section 4.
    public static class CheckpointGate
    {
        public const int Gym1ReadyOpenDays = 3;

        public const int PreHuangRivals = 3;

        public const int PreHuangMidtownCap = 2;

        public static bool Open(string? name, CheckpointWorld? world)
        {
            if (world == null || string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (string.Equals(name, CheckpointPolicy.Cp01, StringComparison.Ordinal))
            {
                return world.Gym1Ready && world.Gym1ReadyOpenDays >= Gym1ReadyOpenDays;
            }

            if (string.Equals(name, CheckpointPolicy.Cp02, StringComparison.Ordinal))
            {
                return world.GymCount >= Where.Stage1GymCap
                    && world.AllGymsReady
                    && world.BareLots == 0;
            }

            if (string.Equals(name, CheckpointPolicy.Cp03, StringComparison.Ordinal))
            {
                return world.HqStaffed && world.LawFirmReady;
            }

            if (string.Equals(name, CheckpointPolicy.Cp04, StringComparison.Ordinal))
            {
                return world.WarehouseReady && world.ImporterBound && world.RetailFlagshipReady;
            }

            if (string.Equals(name, CheckpointPolicy.Cp05, StringComparison.Ordinal))
            {
                return world.FactoriesRunning && world.GoldInsurance && world.WarChestReady;
            }

            if (string.Equals(name, CheckpointPolicy.Cp06, StringComparison.Ordinal))
            {
                return world.RivalsDefeated >= PreHuangRivals
                    && world.MidtownStores <= PreHuangMidtownCap;
            }

            return false;
        }

        public static IReadOnlyList<string> Due(CheckpointWorld? world)
        {
            var due = new List<string>();
            if (world == null)
            {
                return due;
            }

            for (var i = 0; i < CheckpointPolicy.Names.Length; i++)
            {
                var name = CheckpointPolicy.Names[i];
                if (Open(name, world))
                {
                    due.Add(name);
                }
            }

            return due;
        }
    }
}
