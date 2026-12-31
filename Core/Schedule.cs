namespace Luma;

public sealed class Schedule
{
    public string Mode { get; set; } = "hourly";
    public TimeOnly LocalTime { get; set; } = new(8, 0);
    // Session-only so even a same-day restart performs one check.
    DateTimeOffset? lastSuccess;

    public void Checked(DateTimeOffset now) => lastSuccess = now;

    public bool Due(DateTimeOffset now)
    {
        if (lastSuccess is not { } last || now.Date != last.Date) return true;

        if (Mode == "time")
        {
            var scheduled = new DateTimeOffset(now.Date + LocalTime.ToTimeSpan(), now.Offset);
            return now >= scheduled && last < scheduled;
        }
        return now - last >= TimeSpan.FromHours(Mode == "six" ? 6 : 1);
    }
}
