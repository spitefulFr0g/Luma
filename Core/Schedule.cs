namespace Luma;

public sealed class Schedule
{
    public string Mode { get; set; } = "hourly";
    public TimeOnly LocalTime { get; set; } = new(8, 0);
    public DateTimeOffset? LastSuccess { get; set; }

    public bool Due(DateTimeOffset now)
    {
        if (Mode == "time")
        {
            var scheduled = new DateTimeOffset(now.Date + LocalTime.ToTimeSpan(), now.Offset);
            return now >= scheduled && (LastSuccess == null || LastSuccess < scheduled);
        }
        return LastSuccess == null || now - LastSuccess >= TimeSpan.FromHours(Mode == "six" ? 6 : 1);
    }
}
