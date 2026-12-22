namespace OpdSimulator.Core.Queues;

/// <summary>Service ordering for a stage.</summary>
public enum QueueDiscipline
{
    /// <summary>First come, first served.</summary>
    Fifo,
    /// <summary>Higher priority waits first; service is uninterrupted.</summary>
    NonPreemptive,
    /// <summary>Higher priority may interrupt lower priority service and resume remaining work later.</summary>
    Preemptive
}
