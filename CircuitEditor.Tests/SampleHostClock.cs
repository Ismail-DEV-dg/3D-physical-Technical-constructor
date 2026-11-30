namespace CircuitEditor.Tests;

internal sealed class SampleHostClock : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 11, 30, 20, 59, 59, TimeSpan.Zero);
    public override TimeZoneInfo LocalTimeZone { get; } =
        TimeZoneInfo.CreateCustomTimeZone("Sample +03", TimeSpan.FromHours(3), "Sample +03", "Sample +03");
    public override DateTimeOffset GetUtcNow() => UtcNow;
}
