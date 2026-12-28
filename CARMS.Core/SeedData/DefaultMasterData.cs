namespace CARMS.Core.SeedData;

/// <summary>
/// Reference values seeded on first boot. Master data stays editable through the UI afterwards;
/// age brackets are locked (IsLocked = true) because the quarterly report format depends on them.
/// Barangays and LGUs are generic placeholders — configure real ones through the admin UI.
/// </summary>
public static class DefaultMasterData
{
    public static readonly string[] Roles =
        ["Admin", "Social Worker", "Encoder", "Viewer"];

    public static readonly string[] Barangays =
    [
        "Barangay 1", "Barangay 2", "Barangay 3", "Barangay 4", "Barangay 5",
        "Barangay 6", "Barangay 7", "Barangay 8", "Barangay 9", "Barangay 10",
        "Barangay 11", "Barangay 12", "Barangay 13"
    ];

    public static readonly (string Name, bool IsLocal)[] ResidenceLgus =
    [
        ("Home City/Municipality", true),
        ("Neighboring City 1", false),
        ("Neighboring City 2", false),
        ("Neighboring City 3", false),
        ("Other", false)
    ];

    public static readonly (string Label, int SortOrder)[] AgeBrackets =
    [
        ("5 and below", 1),
        ("6 - 8 years old", 2),
        ("9 - 11 years old", 3),
        ("12 - 15 years old", 4),
        ("above 15 but below 18", 5),
        ("18 and above", 6)
    ];

    public static readonly string[] Dispositions =
    [
        "Released to parent/guardian",
        "Referred to social welfare office",
        "Counseling (on-site)",
        "Turned over to PNP",
        "Other"
    ];

    public static readonly string[] ServiceTypes =
    [
        "Counseling",
        "Family counseling session",
        "School coordination/referral",
        "Medical referral",
        "DSWD referral"
    ];

    public static readonly string[] ApprehendingUnits =
        ["Barangay Tanod", "PNP", "Social welfare staff"];

    /// <summary>Allowed Sex values — matches the quarterly report columns.</summary>
    public static readonly string[] Sexes = ["Male", "Female"];

    public const string DefaultAdminEmail = "admin@carms.demo";
    public const string DefaultAdminPassword = "ChangeMe123!";
}
