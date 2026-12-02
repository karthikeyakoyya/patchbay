namespace PatchbayApi.Models;

public class Equipment
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public EquipmentCategory Category { get; set; }
    public bool IsFragile { get; set; }
    public string? ConditionNotes { get; set; }

    public ICollection<Checkout> Checkouts { get; set; } = new List<Checkout>();
}
