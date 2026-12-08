namespace DailyWorkReport.Domain;

public static class StandardWorkTimeConverter
{
    public static decimal? ToStandardCycleSeconds(decimal? pcsPerHour)
        => pcsPerHour is > 0
            ? Math.Round(3600m / pcsPerHour.Value, 2, MidpointRounding.AwayFromZero)
            : null;

    public static decimal? ToPcsPerHour(decimal? standardCycleSeconds)
        => standardCycleSeconds is > 0
            ? 3600m / standardCycleSeconds.Value 
            : null;
}