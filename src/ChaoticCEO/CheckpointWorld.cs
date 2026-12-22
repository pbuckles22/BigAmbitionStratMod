using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class CheckpointWorld
    {
        public CheckpointWorld(
            bool gym1Ready,
            int gym1ReadyOpenDays,
            int gymCount,
            bool allGymsReady,
            int bareLots,
            bool hqStaffed,
            bool lawFirmReady,
            bool warehouseReady,
            bool importerBound,
            bool retailFlagshipReady,
            bool factoriesRunning,
            bool goldInsurance,
            bool warChestReady,
            int rivalsDefeated,
            int midtownStores,
            string currentSaveGameName,
            string characterId,
            int runStartDay,
            decimal cash,
            IReadOnlyList<string>? existingCheckpoints = null)
        {
            Gym1Ready = gym1Ready;
            Gym1ReadyOpenDays = gym1ReadyOpenDays < 0 ? 0 : gym1ReadyOpenDays;
            GymCount = gymCount < 0 ? 0 : gymCount;
            AllGymsReady = allGymsReady;
            BareLots = bareLots < 0 ? 0 : bareLots;
            HqStaffed = hqStaffed;
            LawFirmReady = lawFirmReady;
            WarehouseReady = warehouseReady;
            ImporterBound = importerBound;
            RetailFlagshipReady = retailFlagshipReady;
            FactoriesRunning = factoriesRunning;
            GoldInsurance = goldInsurance;
            WarChestReady = warChestReady;
            RivalsDefeated = rivalsDefeated < 0 ? 0 : rivalsDefeated;
            MidtownStores = midtownStores < 0 ? 0 : midtownStores;
            CurrentSaveGameName = currentSaveGameName ?? "";
            CharacterId = characterId ?? "";
            RunStartDay = runStartDay;
            Cash = cash;
            ExistingCheckpoints = existingCheckpoints ?? Array.Empty<string>();
        }

        public bool Gym1Ready { get; }

        public int Gym1ReadyOpenDays { get; }

        public int GymCount { get; }

        public bool AllGymsReady { get; }

        public int BareLots { get; }

        public bool HqStaffed { get; }

        public bool LawFirmReady { get; }

        public bool WarehouseReady { get; }

        public bool ImporterBound { get; }

        public bool RetailFlagshipReady { get; }

        public bool FactoriesRunning { get; }

        public bool GoldInsurance { get; }

        public bool WarChestReady { get; }

        public int RivalsDefeated { get; }

        public int MidtownStores { get; }

        public string CurrentSaveGameName { get; }

        public string CharacterId { get; }

        public int RunStartDay { get; }

        public decimal Cash { get; }

        public IReadOnlyList<string> ExistingCheckpoints { get; }
    }
}
