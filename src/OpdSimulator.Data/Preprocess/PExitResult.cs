namespace OpdSimulator.Data.Preprocess;

/// <summary>
/// Estimate of the post-Screening exit probability <c>p_exit</c> and the counts behind it.
/// </summary>
/// <param name="ExitProbability">p_exit = Screening exits / screened patients (D-179).</param>
/// <param name="ScreenedPatients">Rows whose departure stage is Screening or Doctor.</param>
/// <param name="ScreeningExits">Rows whose departure stage is Screening.</param>
/// <param name="DoctorExits">Rows whose departure stage is Doctor.</param>
/// <param name="ReceptionExited">
/// Rows with <c>departure_stage = Reception</c>, excluded from p_exit (reneging,
/// out of scope; D-008).
/// </param>
public sealed record PExitResult(
    double ExitProbability,
    int ScreenedPatients,
    int ScreeningExits,
    int DoctorExits,
    int ReceptionExited);