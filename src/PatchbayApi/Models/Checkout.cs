namespace PatchbayApi.Models;

public class Checkout
{
    public int Id { get; set; }

    public int EquipmentId { get; set; }
    public Equipment? Equipment { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public DateTime CheckedOutAtUtc { get; set; }
    public DateTime DueAtUtc { get; set; }
    public DateTime? ReturnedAtUtc { get; set; }

    /// <summary>
    /// Live-computed, never persisted: "Overdue" is a projection of
    /// (ReturnedAtUtc is null) &amp;&amp; (now &gt; DueAtUtc), not a stored flag,
    /// so a checkout can't drift out of sync waiting on a background job.
    /// </summary>
    public CheckoutStatus Status
    {
        get
        {
            if (ReturnedAtUtc.HasValue) return CheckoutStatus.Returned;
            return DateTime.UtcNow > DueAtUtc ? CheckoutStatus.Overdue : CheckoutStatus.Active;
        }
    }
}
