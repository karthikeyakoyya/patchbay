namespace PatchbayApi.Services;

/// <summary>
/// Thrown when a checkout request violates the conflict guard, the
/// role-based concurrency cap, or basic time-window sanity. Caught in
/// the controller and translated into a 409 Conflict with the reason.
/// </summary>
public class CheckoutConflictException : Exception
{
    public string Reason { get; }

    public CheckoutConflictException(string reason) : base(reason)
    {
        Reason = reason;
    }
}
