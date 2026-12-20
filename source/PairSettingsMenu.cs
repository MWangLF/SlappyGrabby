using Dalamud.Interface;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal static string PermissionLabel(string name) => name switch {
        "Hands" => "牵手",
        "Leash" => "牵引绳",
        "Carry" => "抱起",
        "Kiss" => "亲吻",
        "Undress" => "脱衣",
        "DPS" => "DPS",
        "Touch" => "触碰",
        _ => name,
    };

    private static FontAwesomeIcon PermissionIcon(string name) => name switch {
        "Hands" => FontAwesomeIcon.HandHoldingHeart,
        "Leash" => FontAwesomeIcon.Link,
        "Carry" => FontAwesomeIcon.PeopleCarry,
        "Kiss" => FontAwesomeIcon.Kiss,
        "Undress" => FontAwesomeIcon.Tshirt,
        "DPS" => FontAwesomeIcon.Fire,
        "Touch" => FontAwesomeIcon.HandPointer,
        _ => FontAwesomeIcon.UserShield,
    };
}
