namespace PatchbayApi.Models;

public class Member
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public MemberRole Role { get; set; }

    /// <summary>
    /// How many pieces of equipment this member may have checked out at once.
    /// Tied to real RadioNitroz structure: a general Member borrows for one show
    /// at a time, while an EditorInChief coordinating multiple shows needs more
    /// headroom. Enforced in <see cref="Services.CheckoutService"/>.
    /// </summary>
    public int MaxConcurrentCheckouts => Role switch
    {
        MemberRole.Member => 2,
        MemberRole.ShowHost => 4,
        MemberRole.SeniorCoordinator => 6,
        MemberRole.EditorInChief => 10,
        _ => 2
    };

    public ICollection<Checkout> Checkouts { get; set; } = new List<Checkout>();
}
