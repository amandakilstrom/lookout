namespace Lookout.Desktop;

public sealed class LookoutOptions
{
    public string HealthUrl { get; set; } = "http://localhost:8080/";
    public int IntervalSeconds { get; set; } = 30;
    public int FailureThreshold { get; set; } = 3;
}