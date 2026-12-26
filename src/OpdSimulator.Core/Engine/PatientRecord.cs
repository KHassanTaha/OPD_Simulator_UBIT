namespace OpdSimulator.Core.Engine;

/// <summary>Patient outcome recorded by the actual simulation.</summary>
/// <param name="PatientId">External arrival identifier.</param>
/// <param name="Priority">Priority class (1 highest).</param>
/// <param name="Arrival">External arrival timestamp in minutes.</param>
/// <param name="Exit">Completion timestamp, or null if unfinished or blocked.</param>
/// <param name="Blocked">Whether the admission gate refused the patient.</param>
/// <param name="Wait">Accumulated waiting minutes.</param>
/// <param name="Interruptions">Number of preemptions.</param>
public sealed record PatientRecord(int PatientId, int Priority, double Arrival, double? Exit, bool Blocked, double Wait, int Interruptions);

/// <summary>Aggregated results for one priority class; time averages are for completed patients.</summary>
/// <param name="Priority">Priority class (1 highest).</param>
/// <param name="Arrivals">Generated external arrivals.</param>
/// <param name="Completed">Patients leaving the network after service.</param>
/// <param name="Blocked">External arrivals refused by the admission gate.</param>
/// <param name="AverageWait">Mean accumulated queue wait among completed patients.</param>
/// <param name="AverageSystemTime">Mean external arrival-to-exit duration among completed patients.</param>
/// <param name="Interruptions">Total interruptions of admitted patients.</param>
/// <param name="MaximumWait">Maximum accumulated wait among completed patients.</param>
public sealed record PriorityMetrics(int Priority, int Arrivals, int Completed, int Blocked, double AverageWait, double AverageSystemTime, int Interruptions, double MaximumWait);

/// <summary>One recorded enqueue/dequeue operation on the Future Event List.</summary>
/// <param name="Time">Scheduled event time in simulation minutes.</param>
/// <param name="Action">Whether the event was enqueued or dequeued.</param>
/// <param name="EventType">The event type.</param>
/// <param name="PatientId">The patient the event concerns.</param>
/// <param name="PendingCount">Number of events waiting on the FEL after the operation.</param>
public readonly record struct FelTraceEntry(
    double Time,
    string Action,
    OpdSimulator.Core.Events.EventType EventType,
    int PatientId,
    int PendingCount);

/// <summary>One queue entry and its service segment in simulation minutes. Null server means still waiting.</summary>
public readonly record struct ServiceInterval(int Patient, int Stage, int? Server, double Entered, double Start, double End);
