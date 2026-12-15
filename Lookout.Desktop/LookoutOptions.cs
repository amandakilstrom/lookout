namespace Lookout.Desktop;

public sealed class LookoutOptions
{
    public string ServerUrl { get; set; } = "http://localhost:5099/";
    public int IntervalSeconds { get; set; } = 30;
    public int FailureThreshold { get; set; } = 3;
}