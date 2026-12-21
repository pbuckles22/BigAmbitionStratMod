using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class HappinessCarePlan
    {
        public HappinessCarePlan(IReadOnlyList<string> add, float happiness, string updateCall)
        {
            Add = add ?? Array.Empty<string>();
            Happiness = happiness;
            UpdateCall = updateCall ?? "";
        }

        public IReadOnlyList<string> Add { get; }

        public float Happiness { get; }

        public string UpdateCall { get; }
    }

    public static class HappinessCare
    {
        public const string UpdateCall = "Helpers.HappinessHelper.UpdateHappiness";

        public const string NoHome = "ba:happinessmodifier_no_home";

        public const string Park = "ba:happinessmodifier_walked_in_the_park";

        public const string Tv = "ba:happinessmodifier_watched_tv";

        public const string VideoGames = "ba:happinessmodifier_played_videogames";

        public const string Read = "ba:happinessmodifier_read";

        public const string Hygiene = "ba:happinessmodifier_hygiene";

        public const string Exercised = "ba:happinessmodifier_exercised";

        public const string Swim = "ba:happinessmodifier_went_swimming";

        public const string FirstApartment = "ba:happinessmodifier_first_apartment";

        public const string Cheat = "ba:happinessmodifier_cheat";

        // Build 3682 HappinessModifiers assets. UpdateHappiness sums these amounts and clamps 0–100.
        private static readonly Dictionary<string, int> Amounts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["ba:happinessmodifier_gambled"] = 40,
            ["ba:happinessmodifier_riding_pier_rides"] = 25,
            ["ba:happinessmodifier_went_to_nightclub"] = 20,
            ["ba:happinessmodifier_a_fresh_start"] = 100,
            ["ba:happinessmodifier_rode_pier_rides"] = 25,
            ["ba:happinessmodifier_slept_in_the_car"] = -5,
            ["ba:happinessmodifier_djing"] = 25,
            ["ba:happinessmodifier_golf"] = 30,
            ["ba:happinessmodifier_walking_in_the_cemetery"] = 15,
            ["ba:happinessmodifier_slept_in_luxury_car"] = 25,
            ["ba:happinessmodifier_in_the_skate_park"] = 30,
            ["ba:happinessmodifier_went_to_the_skate_park"] = 15,
            ["ba:happinessmodifier_firstjob"] = 25,
            ["ba:happinessmodifier_watching_tv"] = 25,
            ["ba:happinessmodifier_started_a_headquarters"] = 50,
            ["ba:happinessmodifier_wet"] = -10,
            ["ba:happinessmodifier_in_a_nightclub"] = 30,
            ["ba:happinessmodifier_partied_at_the_pier"] = 30,
            ["ba:happinessmodifier_first_employee"] = 25,
            ["ba:happinessmodifier_first_day_on_ny"] = 100,
            ["ba:happinessmodifier_djed"] = 25,
            ["ba:happinessmodifier_watching_show"] = 25,
            [FirstApartment] = 60,
            ["ba:happinessmodifier_went_to_hospital"] = -40,
            [Exercised] = 25,
            ["ba:happinessmodifier_played_golf"] = 30,
            ["ba:happinessmodifier_dancing_in_own_nightclub"] = 30,
            ["ba:happinessmodifier_walked_in_the_cemetery"] = 15,
            [Hygiene] = 25,
            ["ba:happinessmodifier_personalized_workout_plan"] = 10,
            ["ba:happinessmodifier_watched_show"] = 25,
            ["ba:happinessmodifier_played_tennis"] = 30,
            ["ba:happinessmodifier_completed_personal_goal"] = 15,
            ["ba:happinessmodifier_privatedriver"] = 10,
            ["ba:happinessmodifier_reading"] = 25,
            ["ba:happinessmodifier_slept_on_bench"] = -10,
            ["ba:happinessmodifier_limo"] = 5,
            ["ba:happinessmodifier_tennis"] = 30,
            [NoHome] = -50,
            ["ba:happinessmodifier_walked_in_the_beach"] = 15,
            ["ba:happinessmodifier_taxi"] = 5,
            [Swim] = 25,
            ["ba:happinessmodifier_subway"] = -5,
            ["ba:happinessmodifier_walking_in_the_park"] = 15,
            [Cheat] = 100,
            [Read] = 25,
            ["ba:happinessmodifier_exercising"] = 25,
            [Park] = 15,
            ["ba:happinessmodifier_playing_videogames"] = 25,
            ["ba:happinessmodifier_walking_in_the_beach"] = 15,
            ["ba:happinessmodifier_donated"] = 25,
            ["ba:happinessmodifier_positive_revenue"] = 10,
            ["ba:happinessmodifier_swimming"] = 25,
            [VideoGames] = 25,
            ["ba:happinessmodifier_rested_on_a_boat"] = 25,
            ["ba:happinessmodifier_partying_at_the_pier"] = 30,
            ["ba:happinessmodifier_danced_in_own_nightclub"] = 20,
            ["ba:happinessmodifier_rested_on_a_luxury_yacht"] = 75,
            [Tv] = 25,
        };

        // Build 3682 hoursDuration. 2h TV/games/exercise and present-tense activities die overnight.
        private static readonly Dictionary<string, int> Hours = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [Tv] = 2,
            [VideoGames] = 2,
            [Exercised] = 2,
            ["ba:happinessmodifier_watching_tv"] = 0,
            ["ba:happinessmodifier_playing_videogames"] = 0,
            ["ba:happinessmodifier_exercising"] = 0,
            ["ba:happinessmodifier_reading"] = 0,
            ["ba:happinessmodifier_walking_in_the_park"] = 0,
            ["ba:happinessmodifier_swimming"] = 0,
            [Read] = 48,
            [Hygiene] = 24,
            [Park] = 24,
            [Swim] = 24,
            [FirstApartment] = 120,
            [NoHome] = 24,
            ["ba:happinessmodifier_positive_revenue"] = 24,
            ["ba:happinessmodifier_completed_personal_goal"] = 24,
        };

        // Long modifiers that still count the next morning. Refresh these every KeepHappy.
        public static readonly string[] OvernightKeep =
        {
            Read,
            Hygiene,
            Swim,
            Park,
        };

        // Paid care uses the same AddModifier path as 14.10. Overnight stack first, then 2h boosts.
        private static readonly string[] DayBoost =
        {
            Tv,
            VideoGames,
            Exercised,
        };

        public static int Amount(string? type)
        {
            if (string.IsNullOrEmpty(type))
            {
                return 0;
            }

            return Amounts.TryGetValue(type, out var amount) ? amount : 0;
        }

        public static float Score(IEnumerable<string>? active)
        {
            var sum = 0;
            if (active != null)
            {
                foreach (var type in active)
                {
                    sum += Amount(type);
                }
            }

            if (sum < 0)
            {
                return 0f;
            }

            if (sum > 100)
            {
                return 100f;
            }

            return sum;
        }

        public static int OvernightHours(string? type)
        {
            if (string.IsNullOrEmpty(type))
            {
                return 0;
            }

            if (!Hours.TryGetValue(type, out var hours) || hours < 24)
            {
                return 0;
            }

            return hours;
        }

        public static float OvernightScore(IEnumerable<string>? active)
        {
            var kept = new List<string>();
            if (active != null)
            {
                foreach (var type in active)
                {
                    if (OvernightHours(type) >= 24)
                    {
                        kept.Add(type);
                    }
                }
            }

            return Score(kept);
        }

        public static float Apply(IEnumerable<string>? active, IEnumerable<string>? add)
        {
            var next = new List<string>();
            if (active != null)
            {
                foreach (var type in active)
                {
                    if (!string.IsNullOrEmpty(type) && !next.Contains(type))
                    {
                        next.Add(type);
                    }
                }
            }

            if (add != null)
            {
                foreach (var type in add)
                {
                    if (!string.IsNullOrEmpty(type) && !next.Contains(type))
                    {
                        next.Add(type);
                    }
                }
            }

            return Score(next);
        }

        public static HappinessCarePlan Plan(IEnumerable<string>? active)
        {
            var current = new List<string>();
            if (active != null)
            {
                foreach (var type in active)
                {
                    if (!string.IsNullOrEmpty(type) && !current.Contains(type))
                    {
                        current.Add(type);
                    }
                }
            }

            var add = new List<string>();
            var score = Score(current);
            var overnight = OvernightScore(current);
            // Judge the next morning, not the 2h TV/games score. first_apartment lasts 120h.
            if (overnight >= PaidSurvival.HappinessFloor
                && score >= PaidSurvival.HappinessFloor
                && current.Contains(Read))
            {
                return new HappinessCarePlan(add, score, UpdateCall);
            }

            foreach (var type in OvernightKeep)
            {
                if (current.Contains(type) || type == Cheat)
                {
                    continue;
                }

                add.Add(type);
                current.Add(type);
                score = Score(current);
                overnight = OvernightScore(current);
                if (overnight >= PaidSurvival.HappinessFloor
                    && score >= PaidSurvival.HappinessFloor
                    && current.Contains(Read))
                {
                    break;
                }
            }

            if (overnight < PaidSurvival.HappinessFloor || score < PaidSurvival.HappinessFloor)
            {
                foreach (var type in DayBoost)
                {
                    if (current.Contains(type) || type == Cheat)
                    {
                        continue;
                    }

                    add.Add(type);
                    current.Add(type);
                    score = Score(current);
                    overnight = OvernightScore(current);
                    if (score >= PaidSurvival.HappinessFloor
                        && overnight >= PaidSurvival.HappinessFloor
                        && current.Contains(Read))
                    {
                        break;
                    }
                }
            }

            return new HappinessCarePlan(add, score, UpdateCall);
        }
    }
}
