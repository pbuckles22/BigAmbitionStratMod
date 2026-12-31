using Buildings;

namespace ChaoticCEO
{
    public static class JewelryFlagshipBridge
    {
        public static decimal CompetitivePrice()
        {
            return RetailFlagshipBridge.CompetitivePrice(JewelryFlagship.Type);
        }

        public static decimal FinishPrice()
        {
            return RetailFlagshipBridge.FinishPrice(JewelryFlagship.Type);
        }

        public static bool Live(
            BuildingRegistration store,
            decimal cash,
            decimal reserve,
            out int storage,
            out int interior,
            out string reason)
        {
            return RetailFlagshipBridge.Live(store, cash, reserve, out storage, out interior, out reason);
        }

        public static string RecordRent(
            string? localAppData,
            int day,
            string street,
            int number,
            string size,
            string neighborhood)
        {
            return RetailFlagship.RecordRent(localAppData, day, street, number, size, neighborhood, JewelryFlagship.Type);
        }
    }
}
