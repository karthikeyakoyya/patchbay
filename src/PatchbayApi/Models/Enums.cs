namespace PatchbayApi.Models;

public enum MemberRole
{
    Member,
    ShowHost,
    SeniorCoordinator,
    EditorInChief
}

public enum CheckoutStatus
{
    Active,
    Returned,
    Overdue
}

public enum EquipmentCategory
{
    Microphone,
    Mixer,
    Cable,
    Headphones,
    TransmitterAccessory,
    Other
}
