namespace BankCore.Api.Domain.Services;

public class OutboxWorkerOptions
{
    public bool Enabled { get; set; } = true;
    public int PollIntervalMs { get; set; } = 1500;
    public int BatchSize { get; set; } = 20;
    public int MaxAttempts { get; set; } = 10;
}
