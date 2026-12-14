namespace ConnectHub.Web.Helpers;

public static class IndiaTimeExtensions
{
    private static readonly TimeSpan IndiaOffset = TimeSpan.FromMinutes(330);

    // All timestamps are stored as UTC. SQL Server DateTime values may come back
    // with Kind=Unspecified, so explicitly interpret them as UTC before conversion.
    public static DateTime ToIndiaTime(this DateTime value)
    {
        var utc = DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.Add(IndiaOffset);
    }

    public static DateTime? ToIndiaTime(this DateTime? value)
        => value.HasValue ? value.Value.ToIndiaTime() : null;
}
