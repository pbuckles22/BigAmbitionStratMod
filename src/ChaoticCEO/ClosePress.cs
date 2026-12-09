using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class CloseButton
    {
        public CloseButton(string street, int number, string call)
        {
            Street = street ?? "";
            Number = number;
            Call = call ?? "";
        }

        public string Label
        {
            get { return "Close"; }
        }

        public string Street { get; }

        public int Number { get; }

        public string Call { get; }
    }

    public static class ClosePress
    {
        public static IReadOnlyList<string> Controls(bool armed)
        {
            if (armed)
            {
                return new[] { "Confirm", "Cancel" };
            }

            return new[] { "Close" };
        }

        public static IReadOnlyList<CloseButton> Buttons(ApiNote? api, CityBoard? board)
        {
            var buttons = new List<CloseButton>();
            if (api == null || api.Close.Length == 0 || board == null)
            {
                return buttons;
            }

            foreach (var step in board.Steps)
            {
                if (step == null || step.Kind != "close" || step.Street.Length == 0 || step.Number <= 0)
                {
                    continue;
                }

                buttons.Add(new CloseButton(step.Street, step.Number, api.Close));
            }

            return buttons;
        }

        public static StoreShutdown Press(
            string localAppData,
            ApiNote? api,
            CityBoard? board,
            string? street,
            int number,
            bool confirmed,
            Action<string, string, int>? bridge = null)
        {
            var shut = Shutdown.Confirm(
                api,
                board == null ? null : board.Steps,
                street,
                number,
                confirmed);
            if (!shut.Closed)
            {
                return shut;
            }

            if (bridge != null)
            {
                bridge(shut.Call, shut.Street, shut.Number);
                Shutdown.Record(localAppData ?? "", shut);
                return shut;
            }

            if (CloseBridge.Live(shut) || !CloseBridge.HasSave())
            {
                Shutdown.Record(localAppData ?? "", shut);
                return shut;
            }

            CloseBridge.NoteMiss(localAppData ?? "", shut);
            return shut;
        }
    }
}
