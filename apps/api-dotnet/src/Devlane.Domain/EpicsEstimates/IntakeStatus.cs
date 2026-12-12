namespace Devlane.Domain.EpicsEstimates;

/// <summary>Triage states of an intake issue.</summary>
public static class IntakeStatus
{
    public const int Pending = -2, Declined = -1, Snoozed = 0, Accepted = 1, Duplicate = 2;
}
